using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// What a character on autobattle does with its auto-attack on and off (AutoAttack). A lone warrior stands at the arena entry (1.5, 1.5), its basic attack
    /// is slash (range 0.5, every 10 ticks); bodies are 0.3 in radius; the rats have 100 000 health and stand still.
    /// </summary>
    public sealed class AutoAttackAutobattleTests
    {
        private const string Arena = "arena";
        private const string Slash = "slash";
        private const string Whirlwind = "whirlwind";
        private const string BattleCry = "battle_cry";
        private const string Shoot = ShootContent.Shoot;
        private const int Ticks = 60;

        /// <summary>0.2 from the hero's edge.</summary>
        private readonly float2 _beside = new float2(2.3f, 1.5f);
        /// <summary>5.4 from the hero's edge.</summary>
        private readonly float2 _far = new float2(7.5f, 1.5f);

        [Test]
        public void On_AttacksWhileCoolingDown()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isOn: true, Whirlwind);
            sim.SpawnEnemy("rat", Arena, _beside);

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, Does.Contain(Id(Whirlwind)));
            Assert.That(swung, Does.Contain(Id(Slash)));
        }

        /// <summary>Shoot reaches 7 and whirlwind 3 here: it walks on until both can strike, and stands there.</summary>
        [Test]
        public void Off_StandsAtShortestReach()
        {
            using var sim = NewSim(Content(whirlwindRange: 3f));
            var hero = Solo(sim, isOn: false, Shoot, Whirlwind);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            sim.Tick(300);

            float edge = EdgeDistance(sim, hero, rat);
            Assert.That(edge, Is.LessThanOrEqualTo(3f));
            Assert.That(edge, Is.GreaterThan(2.5f), "no nearer than it needs");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "it stands");
            var stand = sim.LocalPosition(hero);
            sim.Tick(Ticks);
            Assert.That(math.distance(sim.LocalPosition(hero), stand), Is.LessThan(0.05f));
        }

        [Test]
        public void Off_BothLoopedSkillsUsed()
        {
            using var sim = NewSim(Content(whirlwindRange: 3f));
            var hero = Solo(sim, isOn: false, Shoot, Whirlwind);
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swung = sim.SkillsSwung(hero, 300);

            Assert.That(swung, Does.Contain(Id(Shoot)));
            Assert.That(swung, Does.Contain(Id(Whirlwind)));
            Assert.That(swung, Has.No.Member(Id(Slash)));
        }

        /// <summary>An enemy beside it changes nothing: it neither attacks between its shots nor steps away.</summary>
        [Test]
        public void Off_EnemyAdjacent_NoBasicAttack()
        {
            using var sim = NewSim(Content(shootCooldown: 30));
            var hero = Solo(sim, isOn: false, Shoot);
            sim.SpawnEnemy("rat", Arena, _beside);
            var start = sim.LocalPosition(hero);

            var swung = sim.SkillsSwung(hero, 100);

            Assert.That(swung.Count(skill => skill == Id(Shoot)), Is.GreaterThan(1), "it waits for it and uses it again");
            Assert.That(swung, Has.No.Member(Id(Slash)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        /// <summary>Mana comes back, so it is no reason to strike with the weapon: it waits at the skill's range and uses it then.</summary>
        [Test]
        public void Off_NoMana_WaitsAtItsRange()
        {
            var content = Content(whirlwindRange: 3f);
            content.Skills.Find(skill => skill.Key == Whirlwind).ManaCost = 90;
            using var sim = NewSim(content);
            var hero = Solo(sim, isOn: false, Whirlwind);
            sim.SetMana(hero, 0);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            Assert.That(sim.SkillsSwung(hero, 100).Where(skill => skill != Id(BattleCry)), Is.Empty);
            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(2.5f, 3f));

            sim.SetMana(hero, 90);
            Assert.That(sim.SkillsSwung(hero, 30), Does.Contain(Id(Whirlwind)));
        }

        /// <summary>
        /// Without a looped skill to wait for it strikes nobody, not even the rat beside it, and as the leader of its group it stands.
        /// A skill on the bar that is not looped is the player's to use, a buff is no attack, and one that lacks its weapon stays unusable.
        /// </summary>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Off_NoAttackSkill_StandsAndStrikesNobody(bool isOnBar, bool isLooped)
        {
            var content = Content();
            new TestContent().BindWhirlwind(content);
            using var sim = NewSim(content);
            var hero = Solo(sim, isOn: false);
            var first = sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[0];
            Assert.That((first.SkillId, first.IsLooped), Is.EqualTo((Id(BattleCry), true)), "precondition");
            if (isOnBar)
            {
                sim.PutOnBar(hero, 1, Whirlwind, isLooped: isLooped);
            }

            sim.SpawnEnemy("rat", Arena, _beside);
            sim.SpawnEnemy("rat", Arena, _far);
            var start = sim.LocalPosition(hero);

            Assert.That(sim.SkillsSwung(hero, Ticks).Where(skill => skill != Id(BattleCry)), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        /// <summary>
        /// A taunt and the wave deal no damage and a charge never strikes from beside its target, so nobody waits for them or walks
        /// up for them (Plan 06 M7, M8): they are used on whom they cover from where the hero stands.
        /// </summary>
        [TestCase(TauntContent.Taunt, 4.5f)]
        [TestCase(PushContent.Wave, 2.5f)]
        [TestCase(ChargeContent.Charge, 7.5f)]
        public void Off_OnlySkillsNobodyWaitsFor_UsedOnWhomTheyCover(string skill, float ratX)
        {
            using var sim = NewSim(new ChargeContent().Add(new StunContent().Add(new PushContent().Add(new TauntContent().Add(Content())))));
            var hero = Solo(sim, isOn: false, skill);
            sim.SpawnEnemy("rat", Arena, new float2(ratX, 1.5f));

            var swung = sim.SkillsSwung(hero, 100);

            Assert.That(swung, Does.Contain(Id(skill)));
            Assert.That(swung, Has.No.Member(Id(Slash)));
        }

        [Test]
        public void Off_OnlyTauntLooped_WalksToNobody()
        {
            using var sim = NewSim(new TauntContent().Add(Content()));
            var hero = Solo(sim, isOn: false, TauntContent.Taunt);
            sim.SpawnEnemy("rat", Arena, _far);
            var start = sim.LocalPosition(hero);

            Assert.That(sim.SkillsSwung(hero, Ticks), Has.No.Member(Id(TauntContent.Taunt)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        /// <summary>Loot still comes first: an enemy far from the hero doesn't keep it from picking up.</summary>
        [Test]
        public void Off_NoAttackSkill_StillPicksUpLoot()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isOn: false);
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 8.5f));
            var tail = sim.DropItem("rat_tail", 1, Arena, new float2(3.5f, 1.5f));

            sim.Tick(Ticks);

            Assert.That(sim.EntityManager.Exists(tail), Is.False);
        }

        /// <summary>
        /// A skill for whoever comes near (Plan 07 M2) reaches 1, whirlwind 3: it waits where whirlwind reaches, and alone on the
        /// bar the near one is nothing to walk up for.
        /// </summary>
        [Test]
        public void Off_NearSkill_WaitsAtTheOthersReach()
        {
            using var sim = NewSim(NearSkillContent());
            var hero = Solo(sim, isOn: false, AreaContent.Spin, Whirlwind);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swung = sim.SkillsSwung(hero, 300);

            Assert.That(swung, Has.Member(Id(Whirlwind)).And.No.Member(Id(AreaContent.Spin)));
            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(2.5f, 3f));
        }

        [Test]
        public void Off_OnlyNearSkill_WalksToNobody_StrikesWhoCameNear()
        {
            using var sim = NewSim(NearSkillContent());
            var hero = Solo(sim, isOn: false, AreaContent.Spin);
            var rat = sim.SpawnEnemy("rat", Arena, _far);
            var start = sim.LocalPosition(hero);

            Assert.That(sim.SkillsSwung(hero, Ticks), Has.No.Member(Id(AreaContent.Spin)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));

            sim.Teleport(rat, _beside);
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = hero });
            Assert.That(sim.SkillsSwung(hero, Ticks), Has.Member(Id(AreaContent.Spin)).And.No.Member(Id(Slash)));
        }

        [Test]
        public void Off_TauntBesideAttack_WaitsForTheAttack()
        {
            using var sim = NewSim(new TauntContent().Add(Content(whirlwindRange: 1f)));
            var hero = Solo(sim, isOn: false, TauntContent.Taunt, Whirlwind);
            var rat = sim.SpawnEnemy("rat", Arena, _far);

            var swung = sim.SkillsSwung(hero, 200);

            Assert.That(swung, Has.Member(Id(Whirlwind)).And.No.Member(Id(Slash)));
            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(0.6f, 1f));
        }

        /// <summary>In range with a tree in the way: it walks until the line is clear, and shoots from there.</summary>
        [Test]
        public void Off_LineBlocked_WalksOn()
        {
            var content = Content();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(4, 1));
            using var sim = NewSim(content);
            var hero = Solo(sim, isOn: false, Shoot);
            var rat = sim.SpawnEnemy("rat", Arena, _far);
            var start = sim.LocalPosition(hero);

            var swung = sim.SkillsSwung(hero, 200);

            Assert.That(swung, Does.Contain(Id(Shoot)));
            Assert.That(swung, Has.No.Member(Id(Slash)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.GreaterThan(0.2f), "it walked");
            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(1f), "and stood as soon as the line was clear");
        }

        /// <summary>
        /// The one that needs no line is last on the bar and already reaches the rat behind the tree: it walks on until the shot
        /// can strike too.
        /// </summary>
        [Test]
        public void Off_LineBlockedForOneOfTwo_WalksUntilBothStrike()
        {
            var content = Content(whirlwindRange: 3f);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(3, 1));
            using var sim = NewSim(content);
            var hero = Solo(sim, isOn: false, Shoot, Whirlwind);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4.7f, 1.5f));
            Assert.That(EdgeDistance(sim, hero, rat), Is.LessThan(3f), "precondition: in whirlwind's range");
            var start = sim.LocalPosition(hero);

            var swung = sim.SkillsSwung(hero, 200);

            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.GreaterThan(0.2f), "it walked");
            Assert.That(swung, Does.Contain(Id(Shoot)));
            Assert.That(swung, Does.Contain(Id(Whirlwind)));
            Assert.That(swung, Has.No.Member(Id(Slash)));
        }

        /// <summary>The target search asks for the reach it fights at: beyond its search distance it shoots, without walking.</summary>
        [Test]
        public void Off_BeyondSearchDistance_ShootsFromHere()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isOn: false, Shoot);
            sim.SetSearchRadius(hero, 3f);
            sim.SpawnEnemy("rat", Arena, _far);
            var start = sim.LocalPosition(hero);

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, Does.Contain(Id(Shoot)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        /// <summary>An attack order is a basic attack, whatever the setting, and ends with its target.</summary>
        [Test]
        public void Off_ManualOrder_Attacks()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isOn: false, Whirlwind);
            var rat = sim.SpawnEnemy("rat", Arena, _beside);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            var other = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 2.3f));

            sim.OrderManualAttack(hero, rat);
            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Slash)));

            sim.RequestDamage(rat, 100_000);
            sim.Tick(5);
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: its target died");
            Assert.That(sim.SkillsSwung(hero, Ticks), Is.Empty, "the other rat beside it is left alone");
            Assert.That(sim.EntityManager.HealthOf(other), Is.EqualTo(100_000));
        }

        /// <summary>
        /// Whirlwind reaches 5 at level 2 and 0.5 at level 1 (Plan 06 M8): a character that knows level 2 strikes from afar, and
        /// waits out the cooldown there.
        /// </summary>
        [Test]
        public void Off_Level2_StrikesAndWaitsAtItsRange()
        {
            const float farther = 5f;
            var content = Content();
            var whirlwind = content.Skills.Find(skill => skill.Key == Whirlwind);
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 7, Range = farther, CooldownTicks = whirlwind.CooldownTicks, DamagePercent = whirlwind.DamagePercent });
            using var sim = NewSim(content);
            var hero = Solo(sim, isOn: false, Whirlwind);
            sim.SetKnownLevel(hero, Whirlwind, 2);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swung = sim.SkillsSwung(hero, 300);

            Assert.That(swung, Has.Member(Id(Whirlwind)).And.No.Member(Id(Slash)));
            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(farther - 0.5f, farther + 0.01f), "no nearer between two strikes");
        }

        /// <summary>A skill with a MinRange is nothing to wait for: beside the enemy it could never strike.</summary>
        [Test]
        public void Off_OnlyMinRangeLooped_StrikesNobody()
        {
            var content = Content(whirlwindRange: 6f);
            content.Skills.Find(skill => skill.Key == Whirlwind).MinRange = 2f;
            using var sim = NewSim(content);
            var hero = Solo(sim, isOn: false, Whirlwind);
            sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));

            Assert.That(sim.SkillsSwung(hero, 60), Has.No.Member(Id(Slash)).And.No.Member(Id(Whirlwind)));
        }

        /// <summary>The test content with shoot (range 7), and rats that outlive the test.</summary>
        private ContentDefinitions Content(float whirlwindRange = 0.5f, int shootCooldown = 10)
        {
            var content = new ShootContent().Add(new TestContent().Create(), cooldownTicks: shootCooldown);
            content.Skills.Find(skill => skill.Key == Whirlwind).Range = whirlwindRange;
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            return content;
        }

        /// <summary>Whirlwind reaches 3 and spin 1, which is for whoever comes near.</summary>
        private ContentDefinitions NearSkillContent()
        {
            var content = new AreaContent().Add(Content(whirlwindRange: 3f));
            content.Skills.Find(skill => skill.Key == AreaContent.Spin).StrikesWhoComesNear = true;
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, enemyDecisions: false);
        }

        /// <summary>A warrior alone in the arena, with these skills looped after its battle cry.</summary>
        private Entity Solo(SimTestWorld sim, bool isOn, params string[] looped)
        {
            var hero = sim.Hire("hero", "warrior");
            for (int i = 0; i < looped.Length; i++)
            {
                sim.PutOnBar(hero, i + 1, looped[i], isLooped: true);
            }

            sim.SetAutoAttack(hero, isOn);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        private float EdgeDistance(SimTestWorld sim, Entity unit, Entity other)
        {
            float radii = sim.EntityManager.GetComponentData<BodyRadius>(unit).Value + sim.EntityManager.GetComponentData<BodyRadius>(other).Value;
            return math.distance(sim.LocalPosition(unit), sim.LocalPosition(other)) - radii;
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
