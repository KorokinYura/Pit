using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Effects
{
    /// <summary>
    /// The stun (Plan 06 M8): who has it does nothing until it runs out, the swing in progress is lost, and it lands without a
    /// roll. One landed in tick T holds its unit in the ticks T + 1 … T + its time. The hero stands in the middle of the arena,
    /// bodies are 0.3 in radius, and nobody decides but where a test says so.
    /// </summary>
    public sealed class StunTests : ControlFixture
    {
        private const string Whirlwind = "whirlwind";
        private const string Bite = "bite";
        private const string Poison = "poison";

        /// <summary>Beside its enemy it would strike, far from it walk up: a character on autobattle and an enemy alike.</summary>
        [Test]
        public void Stunned_StandsAndUsesNothing([Values] bool isEnemy, [Values(0.9f, 4f)] float distance)
        {
            using var sim = new SimTestWorld(StunningContent(), ticks: 1);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, distance)).Single();
            var (stunned, other) = isEnemy ? (rat, hero) : (hero, rat);
            sim.Tick(2);

            Land(sim, stunned, Stun);
            Assert.That(IsStunned(sim, stunned), Is.True);
            var place = sim.LocalPosition(stunned);

            Assert.That(sim.SkillsSwung(stunned, StunTicks), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(stunned), place), Is.LessThan(0.01f), "it stands");
            Assert.That(IsStunned(sim, stunned), Is.False, "it ran out");
            Assert.That(sim.SkillsSwung(stunned, 20), Is.Not.Empty, "free again");
            Assert.That(IsStunned(sim, other), Is.False, "nobody else");
        }

        [Test]
        public void SwingInProgress_Lost_CooldownAndManaSpent()
        {
            var content = StunningContent();
            (Skill(content, Whirlwind).ImpactTicks, Skill(content, Whirlwind).ManaCost) = (4, 8);
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            int mana = sim.EntityManager.GetComponentData<Mana>(hero).Current;
            Use(sim, hero, Whirlwind, rat);
            Assert.That(IsSwinging(sim, hero), Is.True, "precondition");

            Land(sim, hero, Stun);

            Assert.That(IsSwinging(sim, hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(mana - 8));
            sim.Tick(StunTicks + 5);
            Assert.That(Lost(sim, rat), Is.Zero, "it never lands");
            Assert.That(IsCoolingDown(sim, hero, Whirlwind), Is.True);
            sim.OrderSkill(hero, Whirlwind, rat);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OnCooldown), "the use counts");
        }

        /// <summary>In the last tick before the impact it still breaks a cast off; in the impact's own tick the shot is already away.</summary>
        [Test]
        public void EndOfCast_ShotLostOnlyBeforeTheImpact([Values] bool isAtImpact)
        {
            const int cast = 5;
            var content = new ShootContent().Add(StunningContent());
            Skill(content, ShootContent.Shoot).ImpactTicks = cast;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 3f)).Single();
            Use(sim, hero, ShootContent.Shoot, rat);
            sim.Tick(isAtImpact ? cast - 1 : cast - 2);
            Assert.That((IsSwinging(sim, hero), sim.Projectiles().Length), Is.EqualTo((true, 0)), "precondition: casting");

            Land(sim, hero, Stun);

            Assert.That((IsStunned(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((true, false)));
            Assert.That(sim.Projectiles().Length, Is.EqualTo(isAtImpact ? 1 : 0));
            sim.Tick(StunTicks + 5);
            Assert.That(Lost(sim, rat), Is.EqualTo(isAtImpact ? Damage : 0));
        }

        [Test]
        public void SeveralHits_RestLost()
        {
            var content = StunningContent();
            (Skill(content, Whirlwind).DamagePercent, Skill(content, Whirlwind).HitCount, Skill(content, Whirlwind).HitIntervalTicks) = (100, 3, 3);
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, hero, Whirlwind, rat);
            Assert.That((Lost(sim, rat), IsSwinging(sim, hero)), Is.EqualTo((Damage, true)), "precondition: two more to come");

            Land(sim, hero, Stun);
            sim.Tick(StunTicks + 10);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>Whatever the target's DebuffResist, and it takes no roll from the hits that do.</summary>
        [Test]
        public void NoRoll_DebuffResistIgnored()
        {
            var content = StunningContent();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.DebuffResist = 1_000_000;
            using var sim = NewSim(content);
            sim.Tick();
            var rat = Rats(sim, Center).Single();
            sim.Tick();
            uint random = RandomState(sim);

            Land(sim, rat, Stun);

            Assert.That(IsStunned(sim, rat), Is.True);
            Assert.That(RandomState(sim), Is.EqualTo(random));
        }

        /// <summary>Neither more than its own time nor what the first had left added to it.</summary>
        [Test]
        public void SecondStun_StartsAnew()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 3f), At(90f, 3f));
            Land(sim, hero, Stun, rats[0]);
            sim.Tick(StunTicks - 5);
            Assert.That(EffectOn(sim, hero, Stun).RemainingTicks, Is.EqualTo(5), "precondition");

            Land(sim, hero, Stun, rats[1]);

            Assert.That(EffectsOn(sim, hero), Has.Length.EqualTo(1));
            var stun = EffectOn(sim, hero, Stun);
            Assert.That((stun.RemainingTicks, stun.Source, stun.AppliedTick), Is.EqualTo((StunTicks, rats[1], sim.CurrentTick)));
            sim.Tick(StunTicks - 1);
            Assert.That(IsStunned(sim, hero), Is.True);
            sim.Tick();
            Assert.That(IsStunned(sim, hero), Is.False);
        }

        /// <summary>A stun shortened by a resistance gained meanwhile takes nothing from the longer one held.</summary>
        [Test]
        public void ShorterSecondStun_KeepsLonger()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Land(sim, hero, Stun);
            Resist(sim, hero, 50);

            Land(sim, hero, Stun);

            Assert.That(EffectOn(sim, hero, Stun).RemainingTicks, Is.EqualTo(StunTicks - 2), "not the 7 of the new one");
        }

        [Test]
        public void LowerLevelStun_StartsAnew()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Land(sim, hero, Stun, level: 3);
            sim.Tick(5);

            Land(sim, hero, Stun, level: 1);

            Assert.That(EffectOn(sim, hero, Stun).RemainingTicks, Is.EqualTo(StunTicks));
        }

        [Test]
        public void TwoStunsInOneTick_LongerStays()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Request(sim, hero, Daze);
            Request(sim, hero, Stun);
            sim.Tick();

            sim.Tick(DazeTicks - 1);
            Assert.That(IsStunned(sim, hero), Is.True);
            sim.Tick();
            Assert.That(IsStunned(sim, hero), Is.False);
        }

        /// <summary>
        /// The same stun from two rats in one tick, whichever asked first: one effect, of the rat with the larger PersistentId,
        /// handled last. Its time is one of the two, which are equal within a tick, or what an unshortened one held has left.
        /// </summary>
        [Test]
        public void SameStunTwiceInOneTick_OneEffect_LongerTime([Values] bool isLaterRatFirst, [Values] bool isLongerHeld)
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 3f), At(90f, 3f));
            if (isLongerHeld)
            {
                Land(sim, hero, Stun);
            }

            Resist(sim, hero, 50);
            Request(sim, hero, Stun, rats[isLaterRatFirst ? 1 : 0]);
            Request(sim, hero, Stun, rats[isLaterRatFirst ? 0 : 1]);
            sim.Tick();

            Assert.That(EffectsOn(sim, hero), Has.Length.EqualTo(1));
            var stun = EffectOn(sim, hero, Stun);
            Assert.That((stun.RemainingTicks, stun.Source), Is.EqualTo((isLongerHeld ? StunTicks - 2 : StunTicks / 2, rats[1])));
        }

        [Test]
        public void TwoDifferentStuns_FreeAfterTheLast()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Land(sim, hero, Stun);
            sim.Tick(5);
            Land(sim, hero, Daze);
            Assert.That(EffectsOn(sim, hero), Has.Length.EqualTo(2), "precondition: each counts its own time");

            sim.Tick(StunTicks);
            Assert.That(EffectsOn(sim, hero), Has.Length.EqualTo(1), "precondition: the first ran out");
            Assert.That(IsStunned(sim, hero), Is.True);
            sim.Tick(DazeTicks - StunTicks);

            Assert.That(IsStunned(sim, hero), Is.False);
        }

        /// <summary>Another effect that runs out frees nobody.</summary>
        [Test]
        public void OtherEffectRunsOut_StunnedOn()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Land(sim, hero, Poison);
            sim.Tick(40);
            Land(sim, hero, Stun);

            sim.Tick(10);

            Assert.That(EffectsOn(sim, hero).Select(effect => effect.EffectId), Is.EqualTo(new[] { new ContentId(Stun) }), "precondition: the poison is over");
            Assert.That(IsStunned(sim, hero), Is.True);
        }

        [Test]
        public void Damage_DoesNotWake()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Land(sim, hero, Stun);

            sim.RequestDamage(hero, 50);
            sim.Tick();

            Assert.That(Lost(sim, hero), Is.EqualTo(50));
            Assert.That((IsStunned(sim, hero), EffectOn(sim, hero, Stun).RemainingTicks), Is.EqualTo((true, StunTicks - 1)));
        }

        [Test]
        public void Heal_Works()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            sim.RequestDamage(hero, 50);
            Land(sim, hero, Stun);

            sim.RequestHeal(hero, 30);
            sim.Tick();

            Assert.That((Lost(sim, hero), IsStunned(sim, hero)), Is.EqualTo((20, true)));
        }

        [Test]
        public void StunEnds_WalksOnAlongItsPath()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            var target = new float2(8.5f, 8.5f);
            sim.OrderMove(hero, target);
            sim.Tick(4);
            Land(sim, hero, Stun);
            var place = sim.LocalPosition(hero);
            var path = sim.EntityManager.GetBuffer<PathWaypoint>(hero).AsNativeArray().ToArray();
            Assert.That(path, Is.Not.Empty, "precondition: on its way");

            sim.Tick(StunTicks);

            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True);
            Assert.That(sim.EntityManager.GetBuffer<PathWaypoint>(hero).AsNativeArray().ToArray(), Is.EqualTo(path));
            sim.Tick(25);
            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(0.15f), "it arrived");
        }

        /// <summary>
        /// A move order ends when its character stands still with its body over the point, stuck there; a stunned one stands still
        /// too, but isn't stuck, and goes on to the point.
        /// </summary>
        [Test]
        public void StunnedOverItsPoint_MoveOrderCarriedOutAfter()
        {
            var content = StunningContent();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MoveSpeed = 20;
            using var sim = new SimTestWorld(content, ticks: 1);
            var hero = Hero(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            var point = Center + new float2(1f, 0f);
            sim.OrderManualMove(hero, point);
            for (int tick = 0; tick < 100 && math.distance(sim.LocalPosition(hero), point) > 0.25f; tick++)
            {
                sim.Tick();
            }

            Land(sim, hero, Stun);
            Assert.That(math.distance(sim.LocalPosition(hero), point), Is.InRange(0.12f, 0.29f), "precondition: its body is over the point, its center not there");

            sim.Tick(StunTicks);
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.Move), "remembered");
            sim.Tick(15);

            Assert.That(math.distance(sim.LocalPosition(hero), point), Is.LessThan(0.101f), "carried out");
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void NoPickupWhileStunned()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Land(sim, hero, Stun);
            sim.DropItem("rat_tail", 1, Arena, Center);

            sim.Tick(StunTicks - 1);
            Assert.That(sim.CountOf(hero, "rat_tail"), Is.Zero);
            sim.Tick(2);

            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
        }

        [Test]
        public void Stance_DrainsAndStays()
        {
            using var sim = NewSim(new StunContent().Add(new ToggleContent().Create()));
            var hero = Hero(sim);
            sim.SetKnownLevel(hero, ToggleContent.Berserker, 1);
            sim.PutOnBar(hero, 0, ToggleContent.Berserker);
            sim.SwitchToggle(hero, ToggleContent.Berserker, isOn: true);
            Land(sim, hero, Stun);
            sim.SetMana(hero, 100);

            sim.Tick(10);

            Assert.That(IsStunned(sim, hero), Is.True, "precondition");
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero), Is.EqualTo(new Mana { Current = 99, Fraction = 50 }), "one second of it");
            Assert.That(EffectOn(sim, hero, ToggleContent.BerserkerEffect).RemainingTicks, Is.EqualTo(ActiveEffect.Endless));
            Assert.That(sim.EntityManager.GetBuffer<ActiveToggle>(hero).AsNativeArray().ToArray().Single().IsAsleep, Is.False);
        }

        [Test]
        public void DiesStunned_RisesFree()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Land(sim, hero, Daze);
            sim.RequestDamage(hero, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");

            sim.Queue(new ReviveRequest { Character = hero, Percent = 30 });
            sim.Tick(12);

            AssertFreeToWalk(sim, hero);
        }

        [Test]
        public void RecalledStunned_ReturnsFree()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            Land(sim, hero, Daze);

            sim.Recall(group);
            sim.SendGroup(group, Arena);

            AssertFreeToWalk(sim, hero);
        }

        [Test]
        public void LoadedGame_NobodyStunned()
        {
            SaveGame save;
            using (var original = NewSim(StunningContent()))
            {
                var stunned = Hero(original);
                Land(original, stunned, Daze);
                Assert.That(IsStunned(original, stunned), Is.True, "precondition");
                save = new SaveWriter().Write(original.World);
            }

            using var sim = NewSim(StunningContent());
            sim.Tick();
            var report = new SaveLoader().Load(sim.World, save);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            var hero = sim.FindCharacter("hero");
            if (!sim.EntityManager.HasComponent<Team>(hero))
            {
                sim.SendGroup(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Arena);
            }

            AssertFreeToWalk(sim, hero);
        }

        /// <summary>A boss is safe from the stun alone, its swing included: a poison lands on it as ever.</summary>
        [Test]
        public void ControlImmune_SwingGoesOn()
        {
            var content = StunningContent();
            content.Enemies.Find(enemy => enemy.Key == "rat").IsControlImmune = true;
            Skill(content, Bite).ImpactTicks = 4;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, rat, Bite, hero);

            Request(sim, rat, Poison);
            Land(sim, rat, Stun);

            Assert.That(EffectsOn(sim, rat).Select(effect => effect.EffectId), Is.EqualTo(new[] { new ContentId(Poison) }));
            Assert.That((IsStunned(sim, rat), IsSwinging(sim, rat)), Is.EqualTo((false, true)));
            sim.Tick(4);
            Assert.That(Lost(sim, hero), Is.GreaterThan(0), "it bit");
        }

        /// <summary>The shipped rat king starts with its tail: a sure stun of 1.5 seconds. No stun holds the king itself.</summary>
        [Test]
        public void RatKing_StunsWithTail()
        {
            var content = new ShippedContent().CreateOnTestMaps(ratHealth: 100_000);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 100_000;
            using var sim = new SimTestWorld(content, ticks: 1);
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Hero(sim);
            var king = sim.SpawnEnemy("rat_king", Arena, At(0f, 1.2f));
            sim.Tick();

            // The attack also starts the fight: the king is passive.
            Land(sim, king, "stunned", hero);
            Assert.That(IsStunned(sim, king), Is.False);
            for (int i = 0; i < 20 && !IsStunned(sim, hero); i++)
            {
                sim.Tick();
            }

            Assert.That(IsStunned(sim, hero), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(king).SkillId, Is.EqualTo(new ContentId("tail_strike")), "its first blow");
            var stun = EffectOn(sim, hero, "stunned");
            Assert.That((stun.RemainingTicks, stun.Source), Is.EqualTo((15, king)), "at 10 ticks a second");
        }

        [Test]
        public void SameSeed_SameResult()
        {
            ulong first = Brawl(seed: 7);

            Assert.That(Brawl(seed: 7), Is.EqualTo(first));
            Assert.That(Brawl(seed: 8), Is.Not.EqualTo(first), "the seed matters: a crit");
        }

        /// <summary>Two warriors that loop bash among rats that crit and bash too; the state after 20 seconds.</summary>
        private ulong Brawl(uint seed)
        {
            var content = StunningContent();
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.BasicCritChance, rat.Stats.BasicCritPower, rat.Stats.Resistance) = (500, 200, 25);
            rat.Skills.Add(StunContent.Bash);
            using var sim = new SimTestWorld(content, seed, ticks: 1);
            var heroes = new[] { "first", "second" }.Select(name => sim.Hire(name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Arena);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], Center - new float2(2f * i, 0f));
                sim.SetKnownLevel(heroes[i], StunContent.Bash, 1);
                sim.PutOnBar(heroes[i], 0, StunContent.Bash, isLooped: true);
            }

            var rats = Rats(sim, At(0f, 3f), At(90f, 3f), At(270f, 3f));
            int stuns = 0;
            for (int tick = 0; tick < 200; tick++)
            {
                sim.Tick();
                stuns += heroes.Concat(rats).Count(unit => IsStunned(sim, unit));
            }

            Assert.That(stuns, Is.GreaterThan(100), "precondition: both sides stun");
            return new SimStateHasher().Hash(sim);
        }

        private void AssertFreeToWalk(SimTestWorld sim, Entity hero)
        {
            Assert.That(sim.EntityManager.HasComponent<Team>(hero), Is.True, "precondition: a unit again");
            Assert.That((IsStunned(sim, hero), EffectsOn(sim, hero).Length), Is.EqualTo((false, 0)));
            var place = sim.LocalPosition(hero);
            sim.OrderMove(hero, new float2(8.5f, 8.5f));
            sim.Tick(4);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.GreaterThan(0.5f));
        }
    }
}
