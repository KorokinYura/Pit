using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Effects;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// The knockback (Plan 06 M8): a hit that pushes takes its target away from the user by the skill's distance, less the
    /// target's resistance, and ends its swing; whoever is pushed starts nothing. One landed in tick T moves its unit in the
    /// ticks T + 1 … T + its time. The hero stands in the middle of the arena, bodies are 0.3 in radius, and nobody decides
    /// but where a test says so.
    /// </summary>
    public sealed class PushTests : ControlFixture
    {
        private const string Wave = PushContent.Wave;
        private const string Bite = "bite";
        private const string Slash = "slash";
        private const string BattleCry = "battle_cry";
        /// <summary>Physics keeps a body out of a wall but for this much.</summary>
        private const float Slop = 0.03f;
        private const float BodySize = 0.3f;
        private const float ArenaSize = 10f;
        private readonly float2 _right = new float2(1f, 0f);
        private readonly float2 _up = new float2(0f, 1f);

        [Test]
        public void Wave_PushesEveryoneAround_ByItsDistance()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            var angles = new[] { 0f, 90f, 180f, 270f };
            var rats = Rats(sim, angles.Select(angle => At(angle, 1.2f)).ToArray());

            Use(sim, hero, Wave, rats[0]);
            Assert.That(rats.Select(rat => IsPushed(sim, rat)), Is.All.True);
            sim.Tick(PushContent.WaveTicks);

            for (int i = 0; i < rats.Length; i++)
            {
                Assert.That(math.distance(sim.LocalPosition(rats[i]), At(angles[i], 1.2f + PushContent.WaveDistance)), Is.LessThan(0.1f), $"at {angles[i]} degrees");
                Assert.That(IsPushed(sim, rats[i]), Is.False, "it is over");
            }

            var places = rats.Select(sim.LocalPosition).ToArray();
            sim.Tick(5);
            Assert.That(rats.Select((rat, i) => math.distance(sim.LocalPosition(rat), places[i])), Is.All.LessThan(0.01f), "they stand");
            Assert.That(math.distance(sim.LocalPosition(hero), Center), Is.LessThan(0.01f), "the user stays");
        }

        /// <summary>A push is an attack, also without damage.</summary>
        [Test]
        public void Wave_NoDamage_ButItsUserIsLastAttacker()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.2f)).Single();

            Use(sim, hero, Wave, rat);

            Assert.That(IsPushed(sim, rat), Is.True, "precondition");
            Assert.That((Lost(sim, rat), Hits(sim).Length), Is.EqualTo((0, 0)));
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(rat), Is.EqualTo(new LastAttacker { Unit = hero, Tick = sim.CurrentTick }));
            AssertArea(sim, hero, Wave, hero);
        }

        /// <summary>The range is from edge to edge: 2.1 is out of it, 1.9 is in.</summary>
        [Test]
        public void OutsideRadius_Unmoved()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 2.7f), At(180f, 2.5f));

            Use(sim, hero, Wave, rats[1]);
            sim.Tick(PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(rats[0]), At(0f, 2.7f)), Is.LessThan(0.01f));
            Assert.That(sim.LocalPosition(rats[1]).x, Is.LessThan(1f), "precondition: the other flew to the arena's edge");
        }

        /// <summary>The arena's edge, or a tree one tile thick with free ground behind it.</summary>
        [Test]
        public void AtWall_StopsBeforeIt([Values] bool isTree)
        {
            var content = PushingContent();
            if (isTree)
            {
                content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(8, 5));
            }

            AssertPushStopsBefore(content, isTree ? 8f : ArenaSize);
        }

        /// <summary>A pond one tile wide: the pushed one doesn't fly over it to the free ground behind.</summary>
        [Test]
        public void Push_AtWater_StopsBeforeIt()
        {
            var content = PushingContent();
            new TestContent().AddLow(content.Locations.Find(location => location.Key == Arena), new int2(8, 5));

            AssertPushStopsBefore(content, 8f);
        }

        [Test]
        public void CornerCrowd_NobodyInWall()
        {
            using var sim = NewSim(PushingContent());
            sim.Tick();
            var rats = Rats(sim, (from x in new[] { 7f, 7.8f, 8.6f } from y in new[] { 7f, 7.8f, 8.6f } select new float2(x, y)).ToArray());
            sim.Tick();

            for (int round = 0; round < 4; round++)
            {
                foreach (var rat in rats)
                {
                    Push(sim, rat, math.normalize(_right + _up), 2.5f);
                }

                sim.Tick();
                for (int i = 0; i < PushContent.WaveTicks; i++)
                {
                    sim.Tick();
                    foreach (var rat in rats)
                    {
                        Assert.That(math.cmax(sim.LocalPosition(rat)), Is.LessThan(ArenaSize - BodySize + 2f * Slop), $"round {round}, tick {i}");
                    }
                }
            }

            Assert.That(rats.Count(rat => math.cmin(sim.LocalPosition(rat)) > 8f), Is.GreaterThanOrEqualTo(6), "precondition: pressed into the corner");
        }

        [Test]
        public void BreaksSwing_CooldownSpent()
        {
            var content = PushingContent();
            Skill(content, Bite).ImpactTicks = 4;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, rat, Bite, hero);
            Assert.That(IsSwinging(sim, rat), Is.True, "precondition");

            Use(sim, hero, Wave, rat);

            Assert.That((IsSwinging(sim, rat), IsCoolingDown(sim, rat, Bite)), Is.EqualTo((false, true)));
            sim.Tick(10);
            Assert.That(Lost(sim, hero), Is.Zero, "it never lands");
        }

        [Test]
        public void HalfResistance_HalfDistance()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.2f)).Single();
            Resist(sim, rat, 50);

            Use(sim, hero, Wave, rat);
            sim.Tick(PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(rat), At(0f, 1.2f + PushContent.WaveDistance / 2f)), Is.LessThan(0.1f));
        }

        [Test]
        public void FullResistance_NotMoved_SwingGoesOn()
        {
            using var sim = NewSim(SlowBites());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Resist(sim, rat, 100);

            AssertUnmoved(sim, hero, rat);
        }

        [Test]
        public void ControlImmune_NotMoved_SwingGoesOn()
        {
            var content = SlowBites();
            content.Enemies.Find(enemy => enemy.Key == "rat").IsControlImmune = true;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();

            AssertUnmoved(sim, hero, rat);
        }

        [Test]
        public void SameSpot_PushedAlongX()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            var rat = Rats(sim, At(90f, 1.2f)).Single();
            sim.Tick();
            sim.Teleport(rat, sim.LocalPosition(hero));

            // At once: a tick would part the two bodies.
            sim.OrderSkill(hero, Wave, rat);
            sim.Tick();

            var push = PushOf(sim, rat);
            Assert.That((IsPushed(sim, rat), push.Velocity.x > 0f, push.Velocity.y), Is.EqualTo((true, true, 0f)));
        }

        /// <summary>The first one's rest is lost: a tick of its flight, then the whole second.</summary>
        [Test]
        public void SecondPush_Replaces()
        {
            using var sim = NewSim(PushingContent());
            sim.Tick();
            var rat = Rats(sim, Center).Single();
            sim.Tick();
            Push(sim, rat, _right, 2.5f);
            sim.Tick();

            Push(sim, rat, _up, 1f);
            sim.Tick(1 + PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(rat), Center + new float2(2.5f / PushContent.WaveTicks, 1f)), Is.LessThan(0.05f));
        }

        /// <summary>Whichever was asked for first, the one of the pusher with the larger PersistentId is handled last and stays.</summary>
        [Test]
        public void TwoPushesInOneTick_LaterPusherWins([Values] bool isLaterFirst)
        {
            using var sim = NewSim(PushingContent());
            sim.Tick();
            var rats = Rats(sim, Center, At(180f, 3f), At(270f, 3f));
            sim.Tick();

            var asked = new[] { (Way: _right, Source: rats[1]), (Way: _up, Source: rats[2]) };
            foreach (var (way, source) in isLaterFirst ? asked.Reverse() : asked)
            {
                Push(sim, rats[0], way, 1f, source);
            }

            sim.Tick(1 + PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(rats[0]), Center + _up), Is.LessThan(0.05f));
        }

        [Test]
        public void Stunned_IsPushed_StunRunsOn()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.2f)).Single();
            Land(sim, rat, Stun);

            Use(sim, hero, Wave, rat);
            sim.Tick(PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(rat), At(0f, 1.2f + PushContent.WaveDistance)), Is.LessThan(0.1f));
            sim.Tick(StunTicks - PushContent.WaveTicks - 3);
            Assert.That(IsStunned(sim, rat), Is.True, "neither longer");
            sim.Tick();
            Assert.That(IsStunned(sim, rat), Is.False, "nor shorter");
        }

        /// <summary>A stun that lands on a pushed unit doesn't stop it in its flight.</summary>
        [Test]
        public void StunLandsOnPushed_FliesOn()
        {
            using var sim = NewSim(PushingContent());
            sim.Tick();
            var rat = Rats(sim, Center).Single();
            sim.Tick();
            Push(sim, rat, _right, 2.5f);
            sim.Tick(2);

            Land(sim, rat, Stun);
            sim.Tick(PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(rat), At(0f, 2.5f)), Is.LessThan(0.1f));
        }

        [Test]
        public void PushEnds_WalksOn()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            var target = new float2(8.5f, 8.5f);
            sim.OrderMove(hero, target);
            sim.Tick(4);
            var place = sim.LocalPosition(hero);

            Push(sim, hero, -_right, 2.5f);
            sim.Tick(1 + PushContent.WaveTicks);

            Assert.That(sim.LocalPosition(hero).x, Is.LessThan(place.x - 2f), "precondition: thrown back");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True);
            sim.Tick(40);
            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(0.15f), "it arrived");
        }

        /// <summary>On autobattle or an enemy, with its target always in reach: the decisions don't even ask for a use.</summary>
        [Test]
        public void StartsNothingWhilePushed([Values] bool isEnemy)
        {
            var content = PushingContent();
            foreach (string key in new[] { Slash, Bite })
            {
                (Skill(content, key).Range, Skill(content, key).CooldownTicks) = (9f, 1);
            }

            using var sim = new SimTestWorld(content, ticks: 1);
            var hero = Hero(sim);
            var rat = Rats(sim, At(90f, 2f)).Single();
            var pushed = isEnemy ? rat : hero;
            sim.Tick(2);
            Assert.That(sim.SkillsSwung(pushed, PushContent.WaveTicks), Is.Not.Empty, "precondition: it strikes all the time");

            Push(sim, pushed, _right, 2.5f);
            sim.Tick();

            for (int i = 0; i < PushContent.WaveTicks; i++)
            {
                Assert.That(IsPushed(sim, pushed), Is.True, $"precondition: tick {i}");
                Assert.That(sim.SkillsSwung(pushed, 1), Is.Empty, $"tick {i}");
                Assert.That(Result(sim, pushed), Is.Not.EqualTo(SkillUseResult.Swinging), $"tick {i}");
            }

            Assert.That(IsPushed(sim, pushed), Is.False);
            Assert.That(sim.SkillsSwung(pushed, PushContent.WaveTicks), Is.Not.Empty, "free again");
        }

        /// <summary>The swing start refuses whatever asks for a use, a skill on oneself too.</summary>
        [Test]
        public void OrderWhilePushed_Swinging_NothingSpent()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            Push(sim, hero, _right, 2.5f);
            sim.Tick();

            sim.OrderSkill(hero, BattleCry, hero);
            sim.Tick();

            Assert.That((Result(sim, hero), IsCoolingDown(sim, hero, BattleCry)), Is.EqualTo((SkillUseResult.Swinging, false)));
        }

        [Test]
        public void UseByHandWhilePushed_WaitsThenGoes()
        {
            using var sim = new SimTestWorld(PushingContent(), ticks: 1);
            var hero = OrderedHero(sim);
            // The new hire used its looped shout on its own on arrival.
            sim.EntityManager.GetBuffer<SkillCooldown>(hero).Clear();
            sim.PutOnBar(hero, 0, BattleCry);
            Push(sim, hero, _right, 2.5f);
            sim.Tick();
            Assert.That((IsPushed(sim, hero), IsCoolingDown(sim, hero, BattleCry)), Is.EqualTo((true, false)), "precondition");

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 0, SkillId = new ContentId(BattleCry) });
            sim.Tick(PushContent.WaveTicks);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That((OrderOf(sim, hero).HasUse, IsCoolingDown(sim, hero, BattleCry)), Is.EqualTo((true, false)), "it waits");
            sim.Tick();
            Assert.That((OrderOf(sim, hero).HasUse, IsCoolingDown(sim, hero, BattleCry)), Is.EqualTo((false, true)), "it goes");
        }

        /// <summary>It flies through the place it was sent to, and comes back to it.</summary>
        [Test]
        public void PushedOverItsPoint_MoveOrderCarriedOutAfter()
        {
            using var sim = new SimTestWorld(PushingContent(), ticks: 1);
            var hero = OrderedHero(sim);
            // It walks 0.25 in the tick the push lands in; after two ticks of the push it is over the point.
            var point = sim.LocalPosition(hero) + new float2(0.25f + 2f * 2.5f / PushContent.WaveTicks, 0f);
            Push(sim, hero, _right, 2.5f);
            sim.OrderManualMove(hero, point);

            float nearest = AssertOrderKeptThroughPush(sim, hero, point);
            Assert.That(nearest, Is.LessThan(0.1f), "precondition: over it");
            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(point.x + 1f), "precondition: past it");
            sim.Tick();
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move), "the first tick after it");
            sim.Tick(15);

            AssertCarriedOut(sim, hero, point);
        }

        /// <summary>
        /// The wall stops it with its body over the place it was sent to. A move order ends when its character is stuck there; a
        /// pushed one stands as still, but isn't stuck.
        /// </summary>
        [Test]
        public void PushedAgainstWallAtItsPoint_MoveOrderCarriedOutAfter()
        {
            using var sim = new SimTestWorld(PushingContent(), ticks: 1);
            var hero = OrderedHero(sim);
            sim.Teleport(hero, new float2(9.1f, 5.5f));
            var point = new float2(9.5f, 5.5f);
            Push(sim, hero, _right, 2.5f);
            sim.OrderManualMove(hero, point);

            AssertOrderKeptThroughPush(sim, hero, point);
            Assert.That(math.distance(sim.LocalPosition(hero), point), Is.InRange(0.12f, 0.29f), "precondition: its body is over the point, its center not there");
            sim.Tick();
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move), "the first tick after it");
            sim.Tick(5);

            AssertCarriedOut(sim, hero, point);
        }

        /// <summary>Picking up goes by closeness and is no action; the loot lies halfway, out of reach from both ends of the flight.</summary>
        [Test]
        public void PushedOverLoot_PicksItUp()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            sim.DropItem("rat_tail", 1, Arena, Center + 1.25f * _right);
            sim.Tick(2);
            Assert.That(sim.CountOf(hero, "rat_tail"), Is.Zero, "precondition: out of reach");

            Push(sim, hero, _right, 2.5f);
            sim.Tick(PushContent.WaveTicks);

            Assert.That(IsPushed(sim, hero), Is.True, "precondition: still in flight");
            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1), "picked up on the way");
        }

        [Test]
        public void DiesPushed_BodyStays()
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            Push(sim, hero, _right, 2.5f);
            sim.Tick(2);

            sim.RequestDamage(hero, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
            var body = sim.Bodies().Single();
            var place = sim.LocalPosition(body);
            Assert.That(place.x, Is.InRange(Center.x + 0.5f, Center.x + 2f), "precondition: on its way");
            sim.Tick(5);

            Assert.That(math.distance(sim.LocalPosition(body), place), Is.LessThan(0.001f));
            sim.Queue(new ReviveRequest { Character = hero, Percent = 30 });
            sim.Tick(12);
            Assert.That(IsPushed(sim, hero), Is.False, "it gets up free");
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f));
        }

        [Test]
        public void EnemyDiesPushed_BodyStays()
        {
            var content = PushingContent();
            using var sim = NewSim(content);
            sim.Tick();
            var rat = Rats(sim, Center).Single();
            sim.Tick();
            Push(sim, rat, _right, 2.5f);
            sim.Tick(2);

            sim.RequestDamage(rat, 1_000_000);
            sim.Tick();
            var died = sim.Events<UnitDiedEvent>();

            Assert.That(died.Select(death => death.Victim), Is.EqualTo(new[] { rat }));
            Assert.That(math.distance(died[0].Position, sim.ToWorld(Arena, Center)), Is.InRange(0.5f, 2f), "where it was on its way");
            for (int i = 0; i < 5 && sim.EntityManager.Exists(rat); i++)
            {
                Assert.That(math.distance(sim.LocalPosition(rat) + sim.ToWorld(Arena, float2.zero), died[0].Position), Is.LessThan(0.001f), $"tick {i}");
                sim.Tick();
            }
        }

        [TestCase(1, PushContent.WaveCooldown)]
        [TestCase(2, PushContent.SecondLevelCooldown)]
        public void Wave_LevelsShortenCooldown(int level, int cooldown)
        {
            using var sim = NewSim(PushingContent());
            var hero = Hero(sim);
            sim.SetKnownLevel(hero, Wave, level);
            var rat = Rats(sim, At(0f, 1.2f)).Single();

            Use(sim, hero, Wave, rat);
            sim.Tick(PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(rat), At(0f, 1.2f + PushContent.WaveDistance)), Is.LessThan(0.1f), "as far on every level");
            uint ready = sim.EntityManager.GetBuffer<SkillCooldown>(hero).AsNativeArray().ToArray().Single(entry => entry.SkillId == new ContentId(Wave)).ReadyTick;
            Assert.That(ready - (sim.CurrentTick - PushContent.WaveTicks), Is.EqualTo(cooldown));
        }

        /// <summary>Not away from its shooter, who may be gone by then.</summary>
        [Test]
        public void Shot_PushesAlongItsWay()
        {
            using var sim = NewSim(PushingShots(area: 0f));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 3f)).Single();
            Use(sim, hero, ShootContent.Shoot, rat);
            Assert.That(sim.Projectiles(), Has.Length.EqualTo(1), "precondition: it flies");
            sim.Teleport(hero, At(90f, 4f));

            sim.Tick(8);

            Assert.That(math.distance(sim.LocalPosition(rat), At(0f, 4f)), Is.LessThan(0.1f));
        }

        /// <summary>The one it was shot at along its way, whoever stands around that one away from there.</summary>
        [Test]
        public void Burst_PushesFromItsMiddle()
        {
            using var sim = NewSim(PushingShots(area: 1.5f));
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 2f), At(0f, 2f) + _up);

            Use(sim, hero, ShootContent.Shoot, rats[0]);
            sim.Tick(8);

            Assert.That(math.distance(sim.LocalPosition(rats[0]), At(0f, 3f)), Is.LessThan(0.1f));
            Assert.That(math.distance(sim.LocalPosition(rats[1]), At(0f, 2f) + 2f * _up), Is.LessThan(0.1f));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            ulong first = Brawl(seed: 7);

            Assert.That(Brawl(seed: 7), Is.EqualTo(first));
            Assert.That(Brawl(seed: 8), Is.Not.EqualTo(first), "the seed matters: a crit");
        }

        /// <summary>Two warriors that loop the wave among rats that crit and shove; the state after 20 seconds.</summary>
        private ulong Brawl(uint seed)
        {
            var content = PushingContent();
            Skill(content, Wave).CooldownTicks = 30;
            Skill(content, Wave).Raises.Clear();
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.BasicCritChance, rat.Stats.BasicCritPower, rat.Stats.Resistance) = (500, 200, 25);
            rat.Skills.Add(PushContent.Shove);
            using var sim = new SimTestWorld(content, seed, ticks: 1);
            var heroes = new[] { "first", "second" }.Select(name => sim.Hire(name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Arena);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], Center - new float2(2f * i, 0f));
                sim.SetKnownLevel(heroes[i], Wave, 1);
                sim.PutOnBar(heroes[i], 0, Wave, isLooped: true);
            }

            var rats = Rats(sim, At(0f, 3f), At(90f, 3f), At(270f, 3f));
            var pushed = (Heroes: 0, Rats: 0);
            for (int tick = 0; tick < 200; tick++)
            {
                sim.Tick();
                pushed.Heroes += heroes.Count(hero => IsPushed(sim, hero));
                pushed.Rats += rats.Count(unit => IsPushed(sim, unit));
            }

            Assert.That((pushed.Heroes > 20, pushed.Rats > 20), Is.EqualTo((true, true)), $"precondition: both sides push, {pushed}");
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>The wave pushes a rat a tile from what blocks the hero's row at this x: it flies up to it and no farther.</summary>
        private void AssertPushStopsBefore(ContentDefinitions content, float wall)
        {
            using var sim = NewSim(content);
            var hero = Hero(sim);
            sim.Teleport(hero, new float2(wall - 2.2f, 5.5f));
            var rat = Rats(sim, new float2(wall - 1f, 5.5f)).Single();

            Use(sim, hero, Wave, rat);
            for (int i = 0; i < PushContent.WaveTicks + 3; i++)
            {
                sim.Tick();
                Assert.That(sim.LocalPosition(rat).x, Is.LessThan(wall - BodySize + Slop), $"tick {i}");
            }

            Assert.That(sim.LocalPosition(rat).x, Is.GreaterThan(wall - BodySize - 0.1f), "it flew up to it");
        }

        /// <summary>The rat, which resists or is immune, bites the hero in spite of the hero's wave and stays where it is.</summary>
        private void AssertUnmoved(SimTestWorld sim, Entity hero, Entity rat)
        {
            Use(sim, rat, Bite, hero);
            var place = sim.LocalPosition(rat);
            sim.OrderSkill(hero, Wave, rat);
            sim.Tick();
            Assert.That(Areas(sim), Has.Length.EqualTo(1), "precondition: the wave landed");
            Assert.That((IsPushed(sim, rat), IsSwinging(sim, rat)), Is.EqualTo((false, true)));

            sim.Tick(5);

            Assert.That(math.distance(sim.LocalPosition(rat), place), Is.LessThan(0.01f));
            Assert.That(Lost(sim, hero), Is.GreaterThan(0), "it bit");
        }

        /// <summary>Runs the ticks a push that has just landed takes, the move order there after each; how near to the point it came.</summary>
        private float AssertOrderKeptThroughPush(SimTestWorld sim, Entity hero, float2 point)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < PushContent.WaveTicks; i++)
            {
                Assert.That(IsPushed(sim, hero), Is.True, $"precondition: tick {i}");
                sim.Tick();
                Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move), $"tick {i}");
                nearest = math.min(nearest, math.distance(sim.LocalPosition(hero), point));
            }

            return nearest;
        }

        private void AssertCarriedOut(SimTestWorld sim, Entity hero, float2 point)
        {
            Assert.That(math.distance(sim.LocalPosition(hero), point), Is.LessThan(0.101f), "carried out");
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        /// <summary>The stuns too, and one pushing skill for the hero and one for a rat.</summary>
        private ContentDefinitions PushingContent()
        {
            return new PushContent().Add(StunningContent());
        }

        private ContentDefinitions SlowBites()
        {
            var content = PushingContent();
            Skill(content, Bite).ImpactTicks = 4;
            return content;
        }

        private ContentDefinitions PushingShots(float area)
        {
            var content = new ShootContent().Add(PushingContent());
            (Skill(content, ShootContent.Shoot).PushDistance, Skill(content, ShootContent.Shoot).AreaRadius) = (1f, area);
            return content;
        }

        /// <summary>The hero of a watched group, under the player's orders.</summary>
        private Entity OrderedHero(SimTestWorld sim)
        {
            var hero = Hero(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            return hero;
        }

        /// <summary>Requests a push for the next tick, as a skill's hit would.</summary>
        private void Push(SimTestWorld sim, Entity target, float2 direction, float distance, Entity source = default)
        {
            sim.Queue(new PushRequest { Target = target, Source = source, Direction = direction, Distance = distance });
        }

        private bool IsPushed(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Push>(unit);
        }

        private Push PushOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Push>(unit);
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(unit);
        }
    }
}
