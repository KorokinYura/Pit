using System.Linq;
using NUnit.Framework;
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
    /// The basic attack between skills (BasicAttackUse). A lone warrior stands at the arena entry (1.5, 1.5), its basic attack
    /// is slash (range 0.5, every 10 ticks); bodies are 0.3 in radius; the rats have 100 000 health and stand still.
    /// </summary>
    public sealed class BasicAttackUseTests
    {
        private const string Arena = "arena";
        private const string Slash = "slash";
        private const string Whirlwind = "whirlwind";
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
            var hero = Solo(sim, isHeldBack: false, Whirlwind);
            sim.SpawnEnemy("rat", Arena, _beside);

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, Does.Contain(Id(Whirlwind)));
            Assert.That(swung, Does.Contain(Id(Slash)));
        }

        /// <summary>Shoot reaches 7 and whirlwind 3 here: it walks on until both can strike, and stands there.</summary>
        [Test]
        public void BasicAttackOff_StandsAtShortestReach()
        {
            using var sim = NewSim(Content(whirlwindRange: 3f));
            var hero = Solo(sim, isHeldBack: true, Shoot, Whirlwind);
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
        public void BasicAttackOff_BothLoopedSkillsUsed()
        {
            using var sim = NewSim(Content(whirlwindRange: 3f));
            var hero = Solo(sim, isHeldBack: true, Shoot, Whirlwind);
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swung = sim.SkillsSwung(hero, 300);

            Assert.That(swung, Does.Contain(Id(Shoot)));
            Assert.That(swung, Does.Contain(Id(Whirlwind)));
            Assert.That(swung, Has.No.Member(Id(Slash)));
        }

        /// <summary>An enemy beside it changes nothing: it neither attacks between its shots nor steps away.</summary>
        [Test]
        public void BasicAttackOff_EnemyAdjacent_NoBasicAttack()
        {
            using var sim = NewSim(Content(shootCooldown: 30));
            var hero = Solo(sim, isHeldBack: true, Shoot);
            sim.SpawnEnemy("rat", Arena, _beside);
            var start = sim.LocalPosition(hero);

            var swung = sim.SkillsSwung(hero, 100);

            Assert.That(swung.Count(skill => skill == Id(Shoot)), Is.GreaterThan(1), "it waits for it and uses it again");
            Assert.That(swung, Has.No.Member(Id(Slash)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        [Test]
        public void BasicAttackOff_NoMana_Attacks()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == Whirlwind).ManaCost = 90;
            using var sim = NewSim(content);
            var hero = Solo(sim, isHeldBack: true, Whirlwind);
            sim.SetMana(hero, 0);
            sim.SpawnEnemy("rat", Arena, _beside);

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, Has.No.Member(Id(Whirlwind)), "precondition");
            Assert.That(swung, Does.Contain(Id(Slash)));
        }

        [Test]
        public void BasicAttackOff_GearMissing_Attacks()
        {
            var content = Content();
            new TestContent().BindWhirlwind(content);
            using var sim = NewSim(content);
            var hero = Solo(sim, isHeldBack: true, Whirlwind);
            sim.SpawnEnemy("rat", Arena, _beside);

            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Slash)));
        }

        /// <summary>A skill on the bar that is not looped is the player's to use: autobattle would wait for it in vain.</summary>
        [Test]
        public void BasicAttackOff_NothingLooped_Attacks()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isHeldBack: true);
            sim.PutOnBar(hero, 0);
            sim.PutOnBar(hero, 1, Whirlwind);
            sim.SpawnEnemy("rat", Arena, _beside);

            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Slash)));
        }

        [Test]
        public void BasicAttackOff_OnlyBuffsLooped_Attacks()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isHeldBack: true);
            var first = sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[0];
            Assert.That((first.SkillId, first.IsLooped), Is.EqualTo((Id("battle_cry"), true)), "precondition");
            sim.SpawnEnemy("rat", Arena, _beside);

            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Slash)));
        }

        /// <summary>
        /// A taunt deals no damage, so it is no attack to wait for (Plan 06 M7): the hero fights with its basic attack, while
        /// one with an attack skill beside the taunt waits for that at its reach, not at the taunt's.
        /// </summary>
        [Test]
        public void BasicAttackOff_OnlyTauntLooped_Attacks()
        {
            using var sim = NewSim(new TauntContent().Add(Content()));
            var hero = Solo(sim, isHeldBack: true, TauntContent.Taunt);
            sim.SpawnEnemy("rat", Arena, _far);

            var swung = sim.SkillsSwung(hero, 100);

            Assert.That(swung, Does.Contain(Id(TauntContent.Taunt)));
            Assert.That(swung, Does.Contain(Id(Slash)));
        }

        /// <summary>The wave only pushes, so nobody waits for it either (Plan 06 M8).</summary>
        [Test]
        public void BasicAttackOff_OnlyWaveLooped_Attacks()
        {
            using var sim = NewSim(new PushContent().Add(Content()));
            var hero = Solo(sim, isHeldBack: true, PushContent.Wave);
            sim.SpawnEnemy("rat", Arena, _far);

            var swung = sim.SkillsSwung(hero, 100);

            Assert.That(swung, Does.Contain(Id(PushContent.Wave)));
            Assert.That(swung, Does.Contain(Id(Slash)));
        }

        /// <summary>
        /// The charge strikes, but never from beside its target, so nobody waits for it there (Plan 06 M8): after it the hero
        /// fights with its basic attack.
        /// </summary>
        [Test]
        public void BasicAttackOff_OnlyChargeLooped_Attacks()
        {
            using var sim = NewSim(new ChargeContent().Add(new StunContent().Add(Content())));
            var hero = Solo(sim, isHeldBack: true, ChargeContent.Charge);
            sim.SpawnEnemy("rat", Arena, _far);

            var swung = sim.SkillsSwung(hero, 100);

            Assert.That(swung, Does.Contain(Id(ChargeContent.Charge)));
            Assert.That(swung, Does.Contain(Id(Slash)));
        }

        [Test]
        public void BasicAttackOff_TauntBesideAttack_WaitsForTheAttack()
        {
            using var sim = NewSim(new TauntContent().Add(Content(whirlwindRange: 1f)));
            var hero = Solo(sim, isHeldBack: true, TauntContent.Taunt, Whirlwind);
            var rat = sim.SpawnEnemy("rat", Arena, _far);

            var swung = sim.SkillsSwung(hero, 200);

            Assert.That(swung, Has.Member(Id(Whirlwind)).And.No.Member(Id(Slash)));
            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(0.6f, 1f));
        }

        /// <summary>In range with a tree in the way: it walks until the line is clear, and shoots from there.</summary>
        [Test]
        public void BasicAttackOff_LineBlocked_WalksOn()
        {
            var content = Content();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(4, 1));
            using var sim = NewSim(content);
            var hero = Solo(sim, isHeldBack: true, Shoot);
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
        public void BasicAttackOff_LineBlockedForOneOfTwo_WalksUntilBothStrike()
        {
            var content = Content(whirlwindRange: 3f);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(3, 1));
            using var sim = NewSim(content);
            var hero = Solo(sim, isHeldBack: true, Shoot, Whirlwind);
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
        public void BasicAttackOff_BeyondSearchDistance_ShootsFromHere()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isHeldBack: true, Shoot);
            sim.SetSearchRadius(hero, 3f);
            sim.SpawnEnemy("rat", Arena, _far);
            var start = sim.LocalPosition(hero);

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, Does.Contain(Id(Shoot)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        /// <summary>An attack order is a basic attack, whatever the setting.</summary>
        [Test]
        public void BasicAttackOff_ManualOrder_Attacks()
        {
            using var sim = NewSim(Content());
            var hero = Solo(sim, isHeldBack: true, Whirlwind);
            var rat = sim.SpawnEnemy("rat", Arena, _beside);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            sim.OrderManualAttack(hero, rat);

            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Slash)));
        }

        [Test]
        public void Request_Sets()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");

            sim.SetBasicAttackUse(hero, true);
            Assert.That((IsHeldBack(sim, hero), IsHeldBack(sim, other)), Is.EqualTo((true, false)));
            Assert.That(sim.CountEntitiesWith<SetBasicAttackUseRequest>(), Is.Zero);

            sim.SetBasicAttackUse(hero, false);
            Assert.That(IsHeldBack(sim, hero), Is.False);
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        [Test]
        public void Request_NotACharacter_Refused()
        {
            using var sim = new SimTestWorld();
            sim.Hire("hero", "warrior");

            sim.SetBasicAttackUse(sim.Stash, true);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Only a character has a basic attack setting." }));
            Assert.That(sim.CountEntitiesWith<SetBasicAttackUseRequest>(), Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Request_TwoInOneTick_HoldingBackWins(bool first)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");

            sim.Queue(new SetBasicAttackUseRequest { Character = hero, IsHeldBack = first });
            sim.Queue(new SetBasicAttackUseRequest { Character = hero, IsHeldBack = !first });
            sim.Tick();

            Assert.That(IsHeldBack(sim, hero), Is.True);
        }

        [Test]
        public void NewCharacter_TakesItsClassValue()
        {
            var content = new TestContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").HoldsBackBasicAttack = true;
            using var holding = new SimTestWorld(content);
            using var plain = new SimTestWorld();

            Assert.That(IsHeldBack(holding, holding.Hire("hero", "warrior")), Is.True);
            Assert.That(IsHeldBack(plain, plain.Hire("hero", "warrior")), Is.False);
        }

        /// <summary>
        /// Whirlwind reaches 5 at level 2 and 0.5 at level 1 (Plan 06 M8): a character that knows level 2 strikes from afar, and
        /// waits out the cooldown there.
        /// </summary>
        [Test]
        public void BasicAttackOff_Level2_StrikesAndWaitsAtItsRange()
        {
            const float farther = 5f;
            var content = Content();
            var whirlwind = content.Skills.Find(skill => skill.Key == Whirlwind);
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 7, Range = farther, CooldownTicks = whirlwind.CooldownTicks, DamagePercent = whirlwind.DamagePercent });
            using var sim = NewSim(content);
            var hero = Solo(sim, isHeldBack: true, Whirlwind);
            sim.SetKnownLevel(hero, Whirlwind, 2);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swung = sim.SkillsSwung(hero, 300);

            Assert.That(swung, Has.Member(Id(Whirlwind)).And.No.Member(Id(Slash)));
            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(farther - 0.5f, farther + 0.01f), "no nearer between two strikes");
        }

        /// <summary>A skill with a MinRange is nothing to hold back for: beside the enemy it could never strike.</summary>
        [Test]
        public void BasicAttackOff_OnlyMinRangeLooped_Attacks()
        {
            var content = Content(whirlwindRange: 6f);
            content.Skills.Find(skill => skill.Key == Whirlwind).MinRange = 2f;
            using var sim = NewSim(content);
            var hero = Solo(sim, isHeldBack: true, Whirlwind);
            sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));

            var swings = sim.SkillsSwung(hero, 60);

            Assert.That(swings, Has.Member(Id(Slash)).And.No.Member(Id(Whirlwind)));
        }

        /// <summary>The test content with shoot (range 7), and rats that outlive the test.</summary>
        private ContentDefinitions Content(float whirlwindRange = 0.5f, int shootCooldown = 10)
        {
            var content = new ShootContent().Add(new TestContent().Create(), cooldownTicks: shootCooldown);
            content.Skills.Find(skill => skill.Key == Whirlwind).Range = whirlwindRange;
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, enemyDecisions: false);
        }

        /// <summary>A warrior alone in the arena, with these skills looped after its battle cry.</summary>
        private Entity Solo(SimTestWorld sim, bool isHeldBack, params string[] looped)
        {
            var hero = sim.Hire("hero", "warrior");
            for (int i = 0; i < looped.Length; i++)
            {
                sim.PutOnBar(hero, i + 1, looped[i], isLooped: true);
            }

            sim.SetBasicAttackUse(hero, isHeldBack);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        private float EdgeDistance(SimTestWorld sim, Entity unit, Entity other)
        {
            float radii = sim.EntityManager.GetComponentData<BodyRadius>(unit).Value + sim.EntityManager.GetComponentData<BodyRadius>(other).Value;
            return math.distance(sim.LocalPosition(unit), sim.LocalPosition(other)) - radii;
        }

        private bool IsHeldBack(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<BasicAttackUse>(character).IsHeldBack;
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
