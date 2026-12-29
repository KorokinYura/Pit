using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The elemental mage from the hire to the field, on the shipped content: Fireball (a cast of 4 seconds, reach 6, a burst of
    /// 1.5), ready every 6 seconds, and Spark (a cast of 3, reach 5) between them. In the arena it stands at the
    /// entry (1.5, 1.5), bodies are 0.3 in radius, and the rats have 100 000 health and stand still.
    /// </summary>
    public sealed class MageTests
    {
        private const string Arena = "arena";
        private const int RatHealth = 100_000;
        /// <summary>Empty hands (<see cref="Hold"/>).</summary>
        private const string Nothing = "";

        /// <summary>Its spells that strike: the wave after the ring, whose reach it throws the target out of, and Spark, ready again after every cast, last.</summary>
        private readonly string[] _spells = { MageContent.RingOfFrost, MageContent.Meteor, MageContent.Fireball, MageContent.ForceWave, MageContent.Spark };

        /// <summary>Where the loot lies, apart and away from the rats beside the entry.</summary>
        private readonly float2[] _tails = { new float2(1.5f, 4f), new float2(1.5f, 6.5f), new float2(4f, 6.5f) };

        private int MainHand => default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);

        [Test]
        public void Mage_CanBeTheFirst()
        {
            using var sim = NewSim(decisions: false);

            Assert.That(sim.Hire("first", MageContent.Mage), Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>A new game's only character, as it is hired, against one of the field's rats, which fights back.</summary>
        [Test]
        public void NewMage_BeatsARatAlone()
        {
            using var subscene = new SimulationSubscene();
            var content = new ShippedContent().Create();
            content.Locations = new TestContent().Create().Locations;
            using var sim = new SimTestWorld(content, settings: subscene.Find<SimConfigAuthoring>());
            var mage = sim.Hire("mage", MageContent.Mage);
            sim.SendGroup(sim.CreateGroup(mage), Arena);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));

            for (int i = 0; i < 300 && sim.EntityManager.Exists(rat); i++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "it killed the rat");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(mage), Is.False, "and stands");
        }

        /// <summary>It can use both skills at once: it knows them, they are looped on its bar, Fireball first, and they need nothing else.</summary>
        [Test]
        public void Hire_Mage_BothSkillsLooped()
        {
            using var sim = NewSim(decisions: false);
            var mage = HireMage(sim);
            var layout = default(EquipmentLayout);

            var gear = sim.EntityManager.GetBuffer<EquipmentSlot>(mage);
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.MainHand)].ItemId, Is.EqualTo(Id(MageContent.WoodenStaff)));
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.Armor)].ItemId, Is.EqualTo(Id(MageContent.ClothArmor)));
            Assert.That(gear.AsNativeArray().ToArray().Count(slot => !slot.IsEmpty), Is.EqualTo(2), "nothing else");

            Assert.That((sim.KnownLevel(mage, MageContent.Fireball), sim.KnownLevel(mage, MageContent.Spark)), Is.EqualTo((1, 1)));
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(mage).AsNativeArray().ToArray();
            Assert.That(bar.Take(2).Select(slot => (slot.SkillId, slot.IsLooped)), Is.EqualTo(new[] { (Id(MageContent.Fireball), true), (Id(MageContent.Spark), true) }));
            Assert.That(bar.Skip(2).All(slot => slot.SkillId.IsNone && slot.ItemId.IsNone), Is.True);
            Assert.That((sim.AreRequirementsMet(mage, MageContent.Fireball), sim.AreRequirementsMet(mage, MageContent.Spark)), Is.EqualTo((true, true)));
        }

        [Test]
        public void Hire_Mage_AutoAttackOff()
        {
            using var sim = NewSim(decisions: false);
            var mage = HireMage(sim);

            Assert.That(sim.EntityManager.GetComponentData<AutoAttack>(mage).IsOn, Is.False);
            Assert.That(sim.EntityManager.GetComponentData<AutoAttack>(sim.FindCharacter("starter")).IsOn, Is.True, "the warrior attacks between its skills");
        }

        /// <summary>The rat is 6.4 from its edge: it walks no nearer than Spark needs, and never strikes with the staff.</summary>
        [Test]
        public void Autobattle_Mage_FireballAndSparkInTurn_KeepsDistance()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swings = sim.SkillsSwung(mage, 200);

            Assert.That(swings.Take(4), Is.EqualTo(new[] { Id(MageContent.Fireball), Id(MageContent.Spark), Id(MageContent.Fireball), Id(MageContent.Spark) }), "the ball is ready again during the spark of three seconds");
            Assert.That(swings.Distinct(), Is.EquivalentTo(new[] { Id(MageContent.Fireball), Id(MageContent.Spark) }), "no basic attack");
            Assert.That(EdgeDistance(sim, mage, rat), Is.InRange(4.5f, 5f), "it stands where both reach");
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>One ball hurts its target and the two within 1.5 of the target's center, and not the rat behind them.</summary>
        [Test]
        public void Fireball_BurstsOnAPack()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            var target = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            var beside = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 2.5f));
            var behind = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));
            var far = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            sim.OrderSkill(mage, MageContent.Fireball, target);
            sim.Tick(40);
            Assert.That(HealthOf(sim, target), Is.EqualTo(PointReads.Hundredths(RatHealth)), "it casts for 4 seconds");
            sim.Tick(15);

            foreach (var hurt in new[] { target, beside, behind })
            {
                Assert.That(HealthOf(sim, hurt), Is.LessThan(PointReads.Hundredths(RatHealth)));
            }

            Assert.That(HealthOf(sim, far), Is.EqualTo(PointReads.Hundredths(RatHealth)), "2.7 from the target's center");
        }

        /// <summary>Learned at level 3 for its gold (Plan 06 M8): it throws everyone within 2 tiles back by 2.5, 0.3 seconds after the order, and hurts nobody.</summary>
        [Test]
        public void ForceWave_Learned_PushesAround()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.Teleport(mage, new float2(5.5f, 5.5f));
            sim.SetLevel(mage, 3);
            sim.Gold = 500;
            sim.Learn(mage, MageContent.ForceWave);
            Assert.That((sim.KnownLevel(mage, MageContent.ForceWave), sim.Gold), Is.EqualTo((1, 0L)));
            var rats = new[] { sim.SpawnEnemy("rat", Arena, new float2(6.7f, 5.5f)), sim.SpawnEnemy("rat", Arena, new float2(5.5f, 4.3f)) };
            sim.Tick();

            sim.OrderSkill(mage, MageContent.ForceWave, rats[0]);
            sim.Tick(4);
            Assert.That(sim.EntityManager.IsComponentEnabled<Push>(rats[0]), Is.True, "precondition: thrown");
            sim.Tick(6);

            Assert.That(sim.LocalPosition(rats[0]).x, Is.EqualTo(9.2f).Within(0.1f));
            Assert.That(sim.LocalPosition(rats[1]).y, Is.EqualTo(1.8f).Within(0.1f));
            Assert.That(rats.Select(rat => HealthOf(sim, rat)), Is.All.EqualTo(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>Learned at level 2 for its gold: after three seconds it hurts and slows everyone within 2 tiles, whoever stands there by then.</summary>
        [Test]
        public void RingOfFrost_Learned_HurtsAndSlowsAround()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.Teleport(mage, new float2(5.5f, 5.5f));
            sim.SetLevel(mage, 2);
            sim.Gold = 300;
            sim.Learn(mage, MageContent.RingOfFrost);
            Assert.That((sim.KnownLevel(mage, MageContent.RingOfFrost), sim.Gold), Is.EqualTo((1, 0L)));
            var near = new[] { sim.SpawnEnemy("rat", Arena, new float2(6.7f, 5.5f)), sim.SpawnEnemy("rat", Arena, new float2(5.5f, 3.3f)) };
            var far = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 8.5f));
            sim.Tick();
            int speed = StatsOf(sim, near[0]).MoveSpeed;

            sim.OrderSkill(mage, MageContent.RingOfFrost, near[0]);
            sim.Tick(29);
            Assert.That(near.Select(rat => HealthOf(sim, rat)), Is.All.EqualTo(PointReads.Hundredths(RatHealth)), "it casts for three seconds");
            sim.Tick(4);

            foreach (var rat in near)
            {
                Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
                Assert.That(EffectsOn(sim, rat), Is.EqualTo(new[] { Id(MageContent.Chilled) }));
                Assert.That(StatsOf(sim, rat).MoveSpeed, Is.LessThan(speed));
            }

            Assert.That((HealthOf(sim, far), EffectsOn(sim, far).Length), Is.EqualTo((PointReads.Hundredths(RatHealth), 0)));
        }

        /// <summary>With the ring looped it still stands where its spells reach, and doesn't use it on nobody.</summary>
        [Test]
        public void RingLooped_KeepsDistance()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            LoopRing(sim, mage);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swings = sim.SkillsSwung(mage, 200);

            Assert.That(swings.Distinct(), Is.EquivalentTo(new[] { Id(MageContent.Fireball), Id(MageContent.Spark) }));
            Assert.That(EdgeDistance(sim, mage, rat), Is.InRange(4.5f, 5f));
        }

        /// <summary>
        /// It fights a rat across the arena while two wolves lie calm within the ring: none is hurt. Once one of them is after it, it
        /// uses the ring.
        /// </summary>
        [Test]
        public void RingLooped_CalmWolvesNear_NotWoken_UsedOnceOneAttacks()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            LoopRing(sim, mage);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.6f, 1.5f));
            var wolves = new[] { sim.SpawnEnemy("wolf", Arena, new float2(1.5f, 3f)), sim.SpawnEnemy("wolf", Arena, new float2(0.6f, 2.9f)) };
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = mage });
            int health = HealthOf(sim, wolves[0]);

            var swings = sim.SkillsSwung(mage, 60);
            Assert.That(swings, Has.Member(Id(MageContent.Fireball)).And.No.Member(Id(MageContent.RingOfFrost)));
            Assert.That(wolves.Select(wolf => HealthOf(sim, wolf)), Is.All.EqualTo(health));

            sim.EntityManager.SetComponentData(wolves[0], new EnemyTarget { Value = mage });
            Assert.That(sim.SkillsSwung(mage, 30), Has.Member(Id(MageContent.RingOfFrost)));
        }

        /// <summary>Everyone the ball's burst hits burns for a fifth of the magic attack a second, five times; Spark lights nobody.</summary>
        [Test]
        public void Ignite_FireballBurnsEveryoneItHits_SparkNobody()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.SetKnownLevel(mage, MageContent.Ignite, 1);
            var target = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            var beside = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 2.5f));
            sim.OrderSkill(mage, MageContent.Spark, target);
            sim.Tick(50);
            Assert.That(HealthOf(sim, target), Is.LessThan(PointReads.Hundredths(RatHealth)), "precondition: it hit");
            Assert.That(EffectsOn(sim, target), Is.Empty);

            CastFireball(sim, mage, target);

            var burns = BurnsOver(sim, 65);
            int hit = StatsOf(sim, mage).MagicAttack / 5;
            Assert.That(burns.Where(burn => burn.Target == target).Select(burn => (burn.Source, burn.Amount)), Is.EqualTo(Enumerable.Repeat((mage, hit), 5)));
            Assert.That(burns.Count(burn => burn.Target == beside), Is.EqualTo(5));
        }

        /// <summary>The ball that was being cast when it learned it sets nobody on fire, the next one does.</summary>
        [Test]
        public void Ignite_LearnedMidCast_CountsFromTheNextBall()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.SetLevel(mage, 4);
            sim.Gold = 600;
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));

            sim.OrderSkill(mage, MageContent.Fireball, rat);
            sim.Tick(10);
            sim.Learn(mage, MageContent.Ignite);
            Assert.That(sim.KnownLevel(mage, MageContent.Ignite), Is.EqualTo(1));
            sim.Tick(45);
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)), "precondition: it hit");
            Assert.That(EffectsOn(sim, rat), Is.Empty);
            sim.Tick(40);
            CastFireball(sim, mage, rat);

            Assert.That(EffectsOn(sim, rat), Is.EqualTo(new[] { Id(MageContent.Burning) }));
        }

        /// <summary>A fire once lit takes what it took: without the staff the mage's still, of a dead mage nobody's.</summary>
        [Test]
        public void Ignite_CasterDeadOrWithoutStaff_BurnsOn([Values] bool isDead)
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.SetKnownLevel(mage, MageContent.Ignite, 1);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            int hit = StatsOf(sim, mage).MagicAttack / 5;
            CastFireball(sim, mage, rat);

            if (isDead)
            {
                sim.RequestDamage(mage, 1_000_000);
            }
            else
            {
                sim.MoveItem(sim.EquipmentOf(mage), default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand), sim.InventoryOf(mage), 0);
            }

            sim.Tick();
            Assert.That((sim.EntityManager.IsComponentEnabled<Fallen>(mage), StatsOf(sim, mage).MagicAttack / 5 < hit), isDead ? Is.EqualTo((true, false)) : Is.EqualTo((false, true)), "precondition");
            var burns = BurnsOver(sim, 55);

            Assert.That(burns, Has.Count.GreaterThanOrEqualTo(4));
            Assert.That(burns.Select(burn => (burn.Source, burn.Amount)), Is.All.EqualTo((isDead ? Entity.Null : mage, hit)));
        }

        /// <summary>Two mages' fires don't add up: the stronger one stays, whoever threw the last ball.</summary>
        [Test]
        public void Ignite_TwoMages_StrongerFireStays([Values] bool isStrongerFirst)
        {
            using var sim = NewSim(decisions: false);
            var weak = HireMage(sim);
            var strong = sim.Hire("strong", MageContent.Mage);
            sim.SendGroup(sim.CreateGroup(weak, strong), Arena);
            sim.Equip(strong, MageContent.TallStaff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            foreach (var mage in new[] { weak, strong })
            {
                sim.SetKnownLevel(mage, MageContent.Ignite, 1);
            }

            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);
            int hit = StatsOf(sim, strong).MagicAttack / 5;
            Assert.That(hit, Is.GreaterThan(StatsOf(sim, weak).MagicAttack / 5), "precondition");

            // Their casts overlap, so that both balls burst within one fire.
            sim.OrderSkill(isStrongerFirst ? strong : weak, MageContent.Fireball, rat);
            sim.Tick(20);
            CastFireball(sim, isStrongerFirst ? weak : strong, rat, bursts: 2);

            var burns = BurnsOver(sim, 10);
            Assert.That(burns.Select(burn => (burn.Source, burn.Amount)), Is.EqualTo(new[] { (strong, hit) }));
        }

        /// <summary>Fire and frost work on a boss in full (Yura, 2026-12-24): both land by the debuff chance alone.</summary>
        [Test]
        public void Boss_BurnsAndIsChilled()
        {
            var content = new ShippedContent().CreateOnTestMaps(RatHealth);
            var kings = content.Enemies.Find(enemy => enemy.Key == "rat_king");
            Assert.That((kings.IsControlImmune, kings.Stats.DebuffResist), Is.EqualTo((true, 43)), "precondition: a boss that resists some");
            (kings.Stats.MaxHp, kings.Stats.DebuffResist) = (RatHealth, 0);
            using var sim = new SimTestWorld(content, decisions: false);
            var mage = SendMage(sim);
            sim.SetKnownLevel(mage, MageContent.Ignite, 1);
            sim.SetKnownLevel(mage, MageContent.RingOfFrost, 1);
            var king = sim.SpawnEnemy("rat_king", Arena, new float2(3f, 1.5f));

            CastFireball(sim, mage, king);
            sim.OrderSkill(mage, MageContent.RingOfFrost, king);
            sim.Tick(33);

            Assert.That(EffectsOn(sim, king), Is.EquivalentTo(new[] { Id(MageContent.Burning), Id(MageContent.Chilled) }));
        }

        /// <summary>Learned at level 6 for its gold: five seconds after the order it hurts everyone within 2 tiles of its target.</summary>
        [Test]
        public void Meteor_Learned_FallsOnAPack()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            sim.SetLevel(mage, 6);
            sim.Gold = 1000;
            sim.Learn(mage, MageContent.Meteor);
            Assert.That((sim.KnownLevel(mage, MageContent.Meteor), sim.Gold), Is.EqualTo((1, 0L)));
            var pack = new[] { sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f)), sim.SpawnEnemy("rat", Arena, new float2(6.5f, 3.5f)), sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f)) };
            var far = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 5.5f));
            sim.Tick();

            sim.OrderSkill(mage, MageContent.Meteor, pack[0]);
            sim.Tick(49);
            Assert.That(pack.Select(rat => HealthOf(sim, rat)), Is.All.EqualTo(PointReads.Hundredths(RatHealth)), "it casts for five seconds");
            sim.Tick(4);

            Assert.That(pack.Select(rat => HealthOf(sim, rat)), Is.All.LessThan(PointReads.Hundredths(RatHealth)));
            Assert.That(HealthOf(sim, far), Is.EqualTo(PointReads.Hundredths(RatHealth)), "3.7 from the target's center");
        }

        /// <summary>A wall between stops the cast at its start, and nothing is spent.</summary>
        [Test]
        public void Meteor_WallBetween_NotCast()
        {
            using var sim = new SimTestWorld(Walled(new int2(3, 1), new int2(3, 2)), decisions: false);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);
            int mana = ManaOf(sim, mage);

            sim.OrderSkill(mage, MageContent.Meteor, rat);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(mage).Value, Is.EqualTo(SkillUseResult.NoClearLine));
            Assert.That((sim.EntityManager.IsComponentEnabled<Swing>(mage), ManaOf(sim, mage)), Is.EqualTo((false, mana)));
        }

        /// <summary>On autobattle the mage, in range but behind a wall, walks round it and casts once its line is clear, with its auto-attack off too.</summary>
        [Test]
        public void MeteorLooped_WallBetween_WalksRoundThenCasts([Values] bool autoAttacks)
        {
            using var sim = new SimTestWorld(Walled(new int2(3, 0), new int2(3, 1), new int2(3, 2)), enemyDecisions: false);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            sim.SetKnownLevel(mage, MageContent.Meteor, 1);
            for (int slot = 0; slot < sim.BarOf(mage).Length; slot++)
            {
                sim.PutOnBar(mage, slot);
            }

            sim.PutOnBar(mage, 0, MageContent.Meteor, isLooped: true);
            sim.SetAutoAttack(mage, autoAttacks);
            // The walls join the physics world in the second tick.
            sim.Tick(2);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick();
            var start = sim.LocalPosition(mage);
            Assert.That(EdgeDistance(sim, mage, rat), Is.LessThan(6f), "precondition: in range");
            Assert.That(IsLineClear(sim, mage, rat), Is.False, "precondition: the wall is between");

            for (int i = 0; i < 100 && !sim.EntityManager.IsComponentEnabled<Swing>(mage); i++)
            {
                sim.Tick();
            }

            var swing = sim.EntityManager.GetComponentData<Swing>(mage);
            Assert.That((swing.SkillId, swing.Target), Is.EqualTo((Id(MageContent.Meteor), rat)));
            Assert.That(IsLineClear(sim, mage, rat), Is.True);
            Assert.That(math.distance(sim.LocalPosition(mage), start), Is.GreaterThan(0.5f), "it walked");
        }

        /// <summary>It falls where its target went, or was when it died, on whoever stands there; what hides behind a wall during the cast is no safer.</summary>
        [Test]
        public void Meteor_TargetLost_FallsWhereItWas([Values] bool isDead)
        {
            using var sim = new SimTestWorld(Walled(new int2(5, 5)), decisions: false);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            var target = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            var last = new float2(8.5f, 8.5f);
            var there = sim.SpawnEnemy("rat", Arena, new float2(9.5f, 8.5f));
            var left = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 2.5f));
            sim.Tick();

            sim.OrderSkill(mage, MageContent.Meteor, target);
            sim.Tick(10);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(mage), Is.True, "precondition: it casts");
            sim.Teleport(target, last);
            sim.Tick(2);
            Assert.That(IsLineClear(sim, mage, target), Is.False, "precondition: behind the wall");
            if (isDead)
            {
                sim.RequestDamage(target, 10 * RatHealth);
            }

            var areas = AreasOver(sim, 45);

            Assert.That(sim.EntityManager.Exists(target), Is.EqualTo(!isDead), "precondition");
            Assert.That(areas.Select(area => (area.Source, area.SkillId)), Is.EqualTo(new[] { (mage, Id(MageContent.Meteor)) }));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, last)), Is.LessThan(0.01f));
            Assert.That(HealthOf(sim, there), Is.LessThan(PointReads.Hundredths(RatHealth)));
            Assert.That(HealthOf(sim, left), Is.EqualTo(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>Aimed by hand at bare ground it falls all the same, once.</summary>
        [Test]
        public void Meteor_NobodyThere_StillFalls()
        {
            const int Slot = 0;
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            sim.SetKnownLevel(mage, MageContent.Meteor, 1);
            sim.PutOnBar(mage, Slot, MageContent.Meteor, isLooped: false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(mage).Group);
            sim.SetControlMode(mage, ControlMode.Manual);
            var place = sim.ToWorld(Arena, new float2(5.5f, 5.5f));

            sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = Slot, SkillId = Id(MageContent.Meteor), Aim = new SkillAim { Kind = AimKind.Place, Place = place } });
            var areas = AreasOver(sim, 60);

            Assert.That(areas, Has.Count.EqualTo(1));
            Assert.That(math.distance(areas[0].Position, place), Is.LessThan(0.01f));
        }

        [Test]
        public void Meteor_Stunned_NothingFalls_Spent()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);
            int mana = ManaOf(sim, mage);

            sim.OrderSkill(mage, MageContent.Meteor, rat);
            sim.Tick(48);
            sim.LandEffect(mage, "stunned");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(mage), Is.False, "precondition: broken off");

            Assert.That(AreasOver(sim, 40), Is.Empty);
            Assert.That(HealthOf(sim, rat), Is.EqualTo(PointReads.Hundredths(RatHealth)));
            Assert.That(ManaOf(sim, mage), Is.LessThan(mana));
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(mage).AsNativeArray().ToArray().Select(cooldown => cooldown.SkillId), Has.Member(Id(MageContent.Meteor)));
        }

        /// <summary>
        /// Two move orders in the middle of the cast: the meteor falls all the same, paid for once, and only then the mage walks, to
        /// the last place, and holds it.
        /// </summary>
        [Test]
        public void Meteor_MoveOrdersDuringCast_FallsThenWalksToTheLast()
        {
            const int Slot = 0;
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            sim.SetKnownLevel(mage, MageContent.Meteor, 1);
            sim.PutOnBar(mage, Slot, MageContent.Meteor, isLooped: false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(mage).Group);
            sim.SetControlMode(mage, ControlMode.Manual);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);
            int mana = ManaOf(sim, mage);
            var place = sim.LocalPosition(mage);
            var goal = new float2(1.5f, 6.5f);

            sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = Slot, SkillId = Id(MageContent.Meteor), Aim = new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Arena, sim.LocalPosition(rat)) } });
            sim.Tick();
            int spent = ManaOf(sim, mage);
            Assert.That((sim.EntityManager.IsComponentEnabled<Swing>(mage), spent), Is.EqualTo((true, mana - 100)), "precondition: it casts");
            sim.Tick(10);
            sim.OrderManualMove(mage, new float2(8.5f, 8.5f));
            sim.OrderManualMove(mage, goal);

            int waited = 0;
            for (; waited < 60 && sim.EntityManager.IsComponentEnabled<Swing>(mage); waited++)
            {
                Assert.That(math.distance(sim.LocalPosition(mage), place), Is.LessThan(0.01f), "it stands");
                sim.Tick();
            }

            Assert.That(waited, Is.GreaterThan(5), "precondition: ordered in the middle");
            Assert.That(sim.Events<AreaHitEvent>().Select(area => (area.Source, area.SkillId)), Is.EqualTo(new[] { (mage, Id(MageContent.Meteor)) }));
            sim.Tick();
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
            Assert.That(ManaOf(sim, mage), Is.InRange(spent, spent + 10), "paid once; some came back");
            sim.Tick(40);
            Assert.That(math.distance(sim.LocalPosition(mage), goal), Is.LessThan(0.15f));
            var order = sim.EntityManager.GetComponentData<ManualOrder>(mage);
            Assert.That((order.Kind, order.IsHoldingPlace), Is.EqualTo((ManualOrderKind.None, true)), "it holds the place");
        }

        /// <summary>An order while a meteor waits for a spark: the spark lands, the meteor and its mana stay unspent, and the mage walks.</summary>
        [Test]
        public void MeteorWaitsForSpark_MoveOrder_SparkLandsThenWalks()
        {
            const int SparkSlot = 0;
            const int MeteorSlot = 1;
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            sim.SetKnownLevel(mage, MageContent.Meteor, 1);
            sim.PutOnBar(mage, SparkSlot, MageContent.Spark, isLooped: false);
            sim.PutOnBar(mage, MeteorSlot, MageContent.Meteor, isLooped: false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(mage).Group);
            sim.SetControlMode(mage, ControlMode.Manual);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);
            var goal = new float2(1.5f, 6.5f);
            sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = SparkSlot, SkillId = Id(MageContent.Spark), Aim = new SkillAim { Kind = AimKind.Unit, Unit = rat } });
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(mage), Is.True, "precondition: it casts");
            int spent = ManaOf(sim, mage);
            sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = MeteorSlot, SkillId = Id(MageContent.Meteor), Aim = new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Arena, sim.LocalPosition(rat)) } });
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(mage).UseSkillId, Is.EqualTo(Id(MageContent.Meteor)), "precondition: it waits");

            sim.OrderManualMove(mage, goal);

            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(mage).HasUse, Is.False, "nothing waits");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(mage), Is.True, "it casts on");
            for (int i = 0; i < 80; i++)
            {
                sim.Tick();
                Assert.That(sim.Events<AreaHitEvent>().Where(area => area.SkillId == Id(MageContent.Meteor)), Is.Empty);
            }

            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)), "the spark landed");
            Assert.That(ManaOf(sim, mage), Is.GreaterThanOrEqualTo(spent), "no mana for the meteor");
            Assert.That(sim.EntityManager.GetComponentData<Swing>(mage).SkillId, Is.EqualTo(Id(MageContent.Spark)));
            Assert.That(math.distance(sim.LocalPosition(mage), goal), Is.LessThan(0.15f));
        }

        /// <summary>A stop in the middle of the cast: no meteor, its mana is gone, and the mage stands.</summary>
        [Test]
        public void Meteor_StopDuringCast_NoHit()
        {
            const int Slot = 0;
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            sim.SetKnownLevel(mage, MageContent.Meteor, 1);
            sim.PutOnBar(mage, Slot, MageContent.Meteor, isLooped: false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(mage).Group);
            sim.SetControlMode(mage, ControlMode.Manual);
            sim.SetAutoAttack(mage, false);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);
            int mana = ManaOf(sim, mage);
            var place = sim.LocalPosition(mage);
            sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = Slot, SkillId = Id(MageContent.Meteor), Aim = new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Arena, sim.LocalPosition(rat)) } });
            sim.Tick();
            int spent = ManaOf(sim, mage);
            Assert.That((sim.EntityManager.IsComponentEnabled<Swing>(mage), spent), Is.EqualTo((true, mana - 100)), "precondition: it casts");
            sim.Tick(10);

            sim.OrderManualStop(mage);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(mage), Is.False);
            for (int tick = 0; tick < 60; tick++)
            {
                sim.Tick();
                Assert.That(sim.Events<AreaHitEvent>(), Is.Empty, $"tick {tick}");
            }

            Assert.That(HealthOf(sim, rat), Is.EqualTo(PointReads.Hundredths(RatHealth)));
            Assert.That(ManaOf(sim, mage), Is.InRange(spent, mana - 1), "no mana back but by the regeneration");
            Assert.That(math.distance(sim.LocalPosition(mage), place), Is.LessThan(0.01f));
        }

        /// <summary>
        /// The two-handed staff changed for a one-handed one during the cast, with both focuses: it lands no sooner, for the cast's
        /// length was settled at its start, and hits by the weaker staff.
        /// </summary>
        [Test]
        public void Meteor_StaffChangedDuringCast_NoGain()
        {
            var (kept, keptTicks) = CastMeteor(isStaffChanged: false);
            var (changed, changedTicks) = CastMeteor(isStaffChanged: true);

            Assert.That(changedTicks, Is.EqualTo(keptTicks));
            Assert.That(changed, Is.GreaterThan(0).And.LessThan(kept));
        }

        /// <summary>Looped first it is cast as soon as it can be, and its other spells fill the 20 seconds between; it keeps its distance.</summary>
        [Test]
        public void MeteorLooped_CastWhenReady()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            sim.SetKnownLevel(mage, MageContent.Meteor, 1);
            sim.PutOnBar(mage, 0, MageContent.Meteor, isLooped: true);
            sim.PutOnBar(mage, 1, MageContent.Fireball, isLooped: true);
            sim.PutOnBar(mage, 2, MageContent.Spark, isLooped: true);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            // Its own mana would pay for the meteor and no ball after it, which is not what this checks.
            var swings = SwungWithMana(sim, mage, 100, 190);

            Assert.That(swings[0], Is.EqualTo(Id(MageContent.Meteor)));
            Assert.That(swings.Skip(1).Distinct(), Is.EquivalentTo(new[] { Id(MageContent.Fireball), Id(MageContent.Spark) }));
            Assert.That(EdgeDistance(sim, mage, rat), Is.InRange(4.5f, 5f));
        }

        /// <summary>No spell of a mage asks for a weapon (Yura, 2026-12-28): used by hand, each lands whatever it holds, or nothing.</summary>
        [Test]
        public void EverySpell_ByHand_LandsWithAnyWeapon([Values(Nothing, MageContent.WoodenStaff, "rusty_sword", "great_axe", "wooden_shield", "short_bow")] string held)
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            Hold(sim, mage, held);
            KnowSpells(sim, mage, isLooped: false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(mage).Group);
            sim.SetControlMode(mage, ControlMode.Manual);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(3f, 1.5f));
            sim.Tick(2);

            for (int slot = 0; slot < _spells.Length; slot++)
            {
                string spell = _spells[slot];
                sim.SetMana(mage, 100);
                var aim = spell switch
                {
                    MageContent.Spark => new SkillAim { Kind = AimKind.Unit, Unit = rat },
                    MageContent.Meteor or MageContent.Fireball => new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Arena, sim.LocalPosition(rat)) },
                    _ => default,
                };
                sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = slot, SkillId = Id(spell), Aim = aim });

                Assert.That(TicksUntilLanded(sim, mage, spell, 65), Is.LessThan(65), spell);
                sim.Tick(2);
            }
        }

        /// <summary>On autobattle it uses them all too, and no basic attack beside them.</summary>
        [Test]
        public void EverySpell_Autobattle_CastWithAnyWeapon([Values(Nothing, "rusty_sword", "wooden_shield", "short_bow")] string held)
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            Hold(sim, mage, held);
            KnowSpells(sim, mage, isLooped: true);
            sim.SpawnEnemy("rat", Arena, new float2(3f, 1.5f));

            // One round costs more than its mana, which is not what this checks.
            var swings = SwungWithMana(sim, mage, 100, 230);

            Assert.That(swings.Distinct(), Is.EquivalentTo(_spells.Select(Id)));
        }

        /// <summary>
        /// Out of mana it stands off at the range of its spells, strikes nobody, not even a rat beside it, and casts again once it has the
        /// mana; with its auto-attack on it walks up and strikes meanwhile.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Mage_WithoutMana_StrikesOnlyWithAutoAttack(bool isOn)
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.SetAutoAttack(mage, isOn);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swings = SwungWithoutMana(sim, mage, 100);

            Assert.That(swings.Distinct(), Is.EqualTo(isOn ? new[] { Id("slash") } : new ContentId[0]));
            Assert.That(EdgeDistance(sim, mage, rat), isOn ? Is.LessThan(0.6f) : Is.InRange(4.5f, 5f));
            if (isOn)
            {
                return;
            }

            sim.SpawnEnemy("rat", Arena, sim.LocalPosition(mage) + new float2(0f, 0.9f));
            var stand = sim.LocalPosition(mage);
            Assert.That(SwungWithoutMana(sim, mage, 50), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(mage), stand), Is.LessThan(0.05f), "it doesn't step away either");

            sim.SetMana(mage, 100);
            Assert.That(sim.SkillsSwung(mage, 60), Has.Member(Id(MageContent.Fireball)).And.Member(Id(MageContent.Spark)));
        }

        /// <summary>
        /// Out of mana it waits for a calm rat within Spark's reach, which is no reason to leave the loot lying (Yura, 2026-12-28);
        /// an angry one is.
        /// </summary>
        [Test]
        public void Mage_WithoutMana_CalmRatNear_PicksUpLoot([Values] bool isAngry)
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.9f, 1.5f));
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = isAngry ? mage : Entity.Null });
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 5.5f));
            sim.SetMana(mage, 0);
            Assert.That(sim.EntityManager.GetComponentData<AutoAttack>(mage).IsOn, Is.False, "precondition");
            Assert.That(EdgeDistance(sim, mage, rat), Is.LessThan(5f), "precondition: within Spark's reach");

            Assert.That(SwungWithoutMana(sim, mage, 40), Is.Empty);

            Assert.That(sim.CountOf(mage, "rat_tail"), Is.EqualTo(isAngry ? 0 : 1));
        }

        /// <summary>
        /// Every spell and Ice spikes looped, calm rats around it: it casts nothing until it has picked up all three tails
        /// (Yura, 2026-12-28), and then goes on with the rats.
        /// </summary>
        [Test]
        public void EverySpell_CalmRatsNear_AllLootFirst()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            KnowSpells(sim, mage, isLooped: true);
            sim.SetKnownLevel(mage, MageContent.IceSpikes, 1);
            sim.PutOnBar(mage, _spells.Length, MageContent.IceSpikes, isLooped: true);
            Assert.That(sim.EntityManager.GetComponentData<AutoAttack>(mage).IsOn, Is.False, "precondition");
            SpawnRatsBeside(sim);

            AssertNothingCastUntilLooted(sim, mage, _tails);

            Assert.That(sim.SkillsSwung(mage, 60), Is.Not.Empty);
        }

        /// <summary>One spell alone, so that none hides behind another: those that need no target must not go off either.</summary>
        [Test]
        public void OneSpell_CalmRatsNear_AllLootFirst([Values(MageContent.ForceWave, MageContent.RingOfFrost, MageContent.Meteor, MageContent.Fireball, MageContent.IceSpikes)] string spell)
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            LoopOnly(sim, mage, spell);
            SpawnRatsBeside(sim);

            AssertNothingCastUntilLooted(sim, mage, _tails);
        }

        /// <summary>A wolf that is after the mage but far off doesn't make the calm rat beside it one to throw back on the way to the loot.</summary>
        [Test]
        public void ForceWave_WolfAfterItFar_CalmRatNear_AllLootFirst()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            LoopOnly(sim, mage, MageContent.ForceWave);
            SpawnRatsBeside(sim);
            var wolf = sim.SpawnEnemy("wolf", Arena, new float2(9.5f, 0.5f));
            sim.EntityManager.SetComponentData(wolf, new EnemyTarget { Value = mage });
            Assert.That(EdgeDistance(sim, mage, wolf), Is.GreaterThan(sim.GetSingleton<SimConfig>().LootSafeRadius), "precondition: no threat near");

            AssertNothingCastUntilLooted(sim, mage, new float2(1.5f, 4.5f));
        }

        /// <summary>On its way to a body it could raise the mage throws no calm rat back either.</summary>
        [Test]
        public void ForceWave_OnWayToBody_CalmRatSpared()
        {
            using var sim = NewSim(decisions: true);
            var mage = HireMage(sim);
            var dead = sim.Hire("dead", MageContent.Mage);
            sim.SendGroup(sim.CreateGroup(mage, dead), Arena);
            LoopOnly(sim, mage, MageContent.ForceWave);
            sim.Give(mage, "resurrection_scroll", 1);
            sim.PutOnBar(mage, 1, itemKey: "resurrection_scroll", isLooped: true);
            sim.Teleport(dead, new float2(1.5f, 8.5f));
            sim.RequestDamage(dead, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "precondition");
            SpawnRatsBeside(sim);

            var swings = sim.SkillsSwung(mage, 60);

            Assert.That(sim.CountOf(mage, "resurrection_scroll"), Is.Zero, "it got there");
            Assert.That(swings[0], Is.Not.EqualTo(Id(MageContent.ForceWave)));
        }

        /// <summary>A wave that reaches as far as that wolf is used: it spares only the calm.</summary>
        [Test]
        public void ForceWaveThatReachesFar_WolfAfterItFar_OnWayToLoot_Used()
        {
            var content = new ShippedContent().CreateOnTestMaps(RatHealth);
            content.Skills.Find(skill => skill.Key == MageContent.ForceWave).Range = 9f;
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var mage = SendMage(sim);
            LoopOnly(sim, mage, MageContent.ForceWave);
            SpawnRatsBeside(sim);
            var wolf = sim.SpawnEnemy("wolf", Arena, new float2(9.5f, 0.5f));
            sim.EntityManager.SetComponentData(wolf, new EnemyTarget { Value = mage });
            sim.DropItem("rat_tail", 1, Arena, _tails[1]);

            Assert.That(sim.SkillsSwung(mage, 3), Is.EqualTo(new[] { Id(MageContent.ForceWave) }));
        }

        /// <summary>
        /// A mage that loops only what it never waits for an enemy with has no attack of its own, so it never gives the tail up. While
        /// an ally that stands for good in the only doorway holds it up, or no way is found, it doesn't spare the calm rat beside it.
        /// </summary>
        [Test]
        public void NoAttackOfItsOwn_LootOutOfReach_CalmRatStruck([Values(MageContent.ForceWave, MageContent.RingOfFrost)] string spell, [Values] bool isWayFound)
        {
            using var sim = new SimTestWorld(Doorway(), enemyDecisions: false);
            var (mage, _) = MageBeforeDoorway(sim, spell);
            sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 5.5f));
            if (!isWayFound)
            {
                sim.SetSearchBudget(1);
            }

            Assert.That(sim.SkillsSwung(mage, 1), Is.Empty, "it is on its way");
            Assert.That(sim.SkillsSwung(mage, 60), Has.Member(Id(spell)));
        }

        /// <summary>The same with a body behind the doorway instead of the tail.</summary>
        [Test]
        public void NoAttackOfItsOwn_BodyHeldUp_CalmRatStruck()
        {
            using var sim = new SimTestWorld(Doorway(), enemyDecisions: false);
            var (mage, dead) = MageBeforeDoorway(sim, MageContent.ForceWave);
            sim.Give(mage, "resurrection_scroll", 1);
            sim.PutOnBar(mage, 1, itemKey: "resurrection_scroll", isLooped: true);
            sim.Teleport(dead, new float2(8.5f, 5.5f));
            sim.RequestDamage(dead, 1_000_000);

            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "precondition");
            Assert.That(sim.SkillsSwung(mage, 60), Has.Member(Id(MageContent.ForceWave)));
        }

        /// <summary>The rat Fireball is cast at dies before it leaves: it bursts where that one was, beside the other rat.</summary>
        [Test]
        public void Autobattle_FireballsTargetDiesDuringCast_BurstsWhereItWas()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            var place = new float2(6.5f, 1.5f);
            var target = sim.SpawnEnemy("rat", Arena, place);
            var beside = sim.SpawnEnemy("rat", Arena, new float2(7.5f, 1.5f));
            sim.TickUntilSwung(mage, MageContent.Fireball, target);

            sim.RequestDamage(target, 10 * RatHealth);
            var landed = new AreaHitEvent[0];
            for (int i = 0; i < 60 && landed.Length == 0; i++)
            {
                sim.Tick();
                landed = sim.Events<AreaHitEvent>();
            }

            Assert.That(sim.EntityManager.Exists(target), Is.False, "precondition: dead");
            Assert.That(landed.Select(area => (area.Source, area.SkillId)), Is.EqualTo(new[] { (mage, Id(MageContent.Fireball)) }));
            Assert.That(math.distance(landed[0].Position, sim.ToWorld(Arena, place)), Is.LessThan(0.01f));
            sim.Tick();
            Assert.That(HealthOf(sim, beside), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>The rat walks out of Spark's reach within its three seconds: the spark still leaves and hits it.</summary>
        [Test]
        public void SparksTargetWalksOutOfReach_StillHit([Values] bool isByHand)
        {
            const int Slot = 1;
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.PutOnBar(mage, 0);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            if (isByHand)
            {
                sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(mage).Group);
                sim.SetControlMode(mage, ControlMode.Manual);
                sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = Slot, SkillId = Id(MageContent.Spark), Aim = new SkillAim { Kind = AimKind.Unit, Unit = rat } });
            }

            sim.TickUntilSwung(mage, MageContent.Spark, rat);
            sim.Teleport(rat, new float2(9.5f, 9.5f));
            sim.Tick(29);
            Assert.That(HealthOf(sim, rat), Is.EqualTo(PointReads.Hundredths(RatHealth)), "precondition: still casting");
            sim.Tick(15);

            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>A fifth more mana and cast speed while it wears a robe; the robe off, what is above the maximum is gone.</summary>
        [Test]
        public void RobeMastery_OnlyInRobe_ManaKeepsWithinMax()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.SetKnownLevel(mage, MageContent.RobeMastery, 1);
            sim.Tick(2);
            Assert.That((StatsOf(sim, mage).MaxMana, StatsOf(sim, mage).CastSpeed), Is.EqualTo((144, 120)), "120 and 100, and a fifth");
            sim.SetMana(mage, 144);

            int armor = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor);
            sim.Equip(mage, "leather_armor", armor);
            sim.Tick(2);
            Assert.That((StatsOf(sim, mage).MaxMana, StatsOf(sim, mage).CastSpeed), Is.EqualTo((120, 100)), "in light armor");
            Assert.That(ManaOf(sim, mage), Is.EqualTo(120));

            sim.Equip(mage, MageContent.ClothArmor, armor);
            sim.Tick(2);
            Assert.That((StatsOf(sim, mage).MaxMana, ManaOf(sim, mage)), Is.EqualTo((144, 120)), "the room is back, the mana not at once");
        }

        /// <summary>Each focus works with its own staff alone; both weapons keep their own magic attack, 16 and 18.</summary>
        [TestCase(MageContent.TwoHandedFocus, MageContent.TallStaff, 2160, 100)]
        [TestCase(MageContent.TwoHandedFocus, MageContent.WoodenStaff, 1600, 100)]
        [TestCase(MageContent.OneHandedFocus, MageContent.WoodenStaff, 1600, 120)]
        [TestCase(MageContent.OneHandedFocus, MageContent.TallStaff, 1800, 100)]
        public void Focus_OnlyWithItsStaff(string focus, string weapon, int magicAttack, int castSpeed)
        {
            using var sim = NewSim(decisions: false);
            var mage = HireMage(sim);
            sim.SetKnownLevel(mage, focus, 1);
            sim.Equip(mage, weapon, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            sim.Tick(2);

            Assert.That((StatsOf(sim, mage).MagicAttack, StatsOf(sim, mage).CastSpeed), Is.EqualTo((magicAttack, castSpeed)));
        }

        /// <summary>Cast speed shortens the cast: with the robe's fifth and the one-handed staff's a cast of 4 seconds takes 28 ticks.</summary>
        [Test]
        public void CastSpeed_ShortensFireball()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.SetKnownLevel(mage, MageContent.RobeMastery, 1);
            sim.SetKnownLevel(mage, MageContent.OneHandedFocus, 1);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);

            sim.OrderSkill(mage, MageContent.Fireball, rat);
            sim.Tick();

            var swing = sim.EntityManager.GetComponentData<Swing>(mage);
            Assert.That(swing.ImpactTick - swing.StartTick, Is.EqualTo(28), "40 at 140%, rounded down");
        }

        /// <summary>A mage saved before it had its passives and while Spark was free: its bar and its skills come back as they were.</summary>
        [Test]
        public void OldMage_KeepsItsBar()
        {
            SaveGame save;
            (ContentId Skill, bool IsLooped)[] savedBar;
            using (var original = new SimTestWorld(OldContent(), decisions: false))
            {
                var hired = HireMage(original);
                original.SetLevel(hired, 3);
                original.Gold = 500;
                original.Learn(hired, MageContent.ForceWave);
                original.PutOnBar(hired, 0, MageContent.Spark, isLooped: true);
                original.PutOnBar(hired, 1, MageContent.ForceWave, isLooped: false);
                original.PutOnBar(hired, 4, MageContent.Fireball, isLooped: true);
                savedBar = original.BarOf(hired);
                save = new SaveWriter().Write(original.World);
            }

            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1);
            var report = new SaveLoader().Load(sim.World, save);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            var mage = sim.FindCharacter("mage");
            Assert.That(sim.BarOf(mage), Is.EqualTo(savedBar));
            Assert.That(savedBar.Count(slot => !slot.Skill.IsNone), Is.EqualTo(3), "precondition: three on it");
            sim.Gold = 300;
            sim.Learn(mage, MageContent.RobeMastery);
            Assert.That((sim.KnownLevel(mage, MageContent.RobeMastery), sim.Gold), Is.EqualTo((1, 0L)), "it can learn what is new");
        }

        /// <summary>Blade storm is an attack skill of a short range: a warrior that loops only it walks up for it.</summary>
        [Test]
        public void Warrior_AutoAttackOff_OnlyBladeStorm_WalksUp()
        {
            const string BladeStorm = "blade_storm";
            using var sim = NewSim(decisions: true);
            var warrior = sim.Hire("warrior", "warrior");
            sim.SetAutoAttack(warrior, false);
            sim.SetKnownLevel(warrior, BladeStorm, 1);
            sim.Equip(warrior, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            sim.PutOnBar(warrior, 0, BladeStorm, isLooped: true);
            sim.SendGroup(sim.CreateGroup(warrior), Arena);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swings = sim.SkillsSwung(warrior, 200);

            Assert.That(swings.Distinct(), Is.EqualTo(new[] { Id(BladeStorm) }));
            Assert.That(EdgeDistance(sim, warrior, rat), Is.LessThanOrEqualTo(1f));
        }

        /// <summary>Alone in the shipped field it goes on killing, some in each third of the time, with both its skills, and gets experience.</summary>
        [Test]
        public void Mage_Farms()
        {
            var run = new FarmRun().Run(MageContent.Mage);

            Assert.That(run.Kills, Has.All.GreaterThan(0), $"kills by thirds: {string.Join(", ", run.Kills)}");
            Assert.That(run.HasExperience, Is.True, "experience");
            Assert.That(run.SwingsOf(MageContent.Fireball), Is.GreaterThan(1));
            Assert.That(run.SwingsOf(MageContent.Spark), Is.GreaterThan(1));
        }

        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(new ShippedContent().CreateOnTestMaps(RatHealth), decisions: decisions, enemyDecisions: false);
        }

        /// <summary>The shipped content on the test maps with these cells of the arena blocked by walls.</summary>
        private ContentDefinitions Walled(params int2[] cells)
        {
            var content = new ShippedContent().CreateOnTestMaps(RatHealth);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(cells);
            return content;
        }

        private bool IsLineClear(SimTestWorld sim, Entity from, Entity to)
        {
            var line = new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
            return line.IsClear(sim.EntityManager.GetComponentData<LocalTransform>(from).Position.xy, sim.EntityManager.GetComponentData<LocalTransform>(to).Position.xy);
        }

        /// <summary>The shipped content with the mage as it was before Plan 07 M2.</summary>
        private ContentDefinitions OldContent()
        {
            var content = new ShippedContent().Create();
            var mage = content.Classes.Find(characterClass => characterClass.Key == MageContent.Mage);
            mage.IsStarter = false;
            mage.Learnable.RemoveAll(learnable => learnable.Skill != MageContent.ForceWave);
            content.Skills.Find(skill => skill.Key == MageContent.Spark).ManaCost = 0;
            return content;
        }

        private StatBlock StatsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value;
        }

        private int ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit).Current;
        }

        /// <summary>SimTestWorld.SkillsSwung while the unit never has any mana at the start of a tick.</summary>
        private List<ContentId> SwungWithoutMana(SimTestWorld sim, Entity unit, int ticks) => SwungWithMana(sim, unit, 0, ticks);

        /// <summary>SimTestWorld.SkillsSwung while the unit has this much mana at the start of every tick.</summary>
        private List<ContentId> SwungWithMana(SimTestWorld sim, Entity unit, int mana, int ticks)
        {
            var swings = new List<ContentId>();
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.SetMana(unit, mana);
                swings.AddRange(sim.SkillsSwung(unit, 1));
            }

            return swings;
        }

        /// <summary>A mage, after the starter class a new game asks for first.</summary>
        private Entity HireMage(SimTestWorld sim)
        {
            return sim.HireAfterStarter("mage", MageContent.Mage);
        }

        private Entity SendMage(SimTestWorld sim)
        {
            var mage = HireMage(sim);
            sim.SendGroup(sim.CreateGroup(mage), Arena);
            return mage;
        }

        /// <summary>Its staff goes into the bag, and it takes this instead, a shield in the other hand.</summary>
        private void Hold(SimTestWorld sim, Entity mage, string held)
        {
            sim.MoveItem(sim.EquipmentOf(mage), MainHand, sim.InventoryOf(mage), 0);
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(mage)[MainHand].IsEmpty, Is.True, "precondition: no staff");
            if (held != Nothing)
            {
                sim.Equip(mage, held, held == "wooden_shield" ? default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand) : MainHand);
            }
        }

        /// <summary>The mage knows every spell of <see cref="_spells"/> and has them on its bar in that order, and nothing else.</summary>
        private void KnowSpells(SimTestWorld sim, Entity mage, bool isLooped)
        {
            for (int slot = 0; slot < _spells.Length; slot++)
            {
                sim.SetKnownLevel(mage, _spells[slot], 1);
                sim.PutOnBar(mage, slot, _spells[slot], isLooped: isLooped);
            }
        }

        /// <summary>The mage knows the spell and has it looped, alone on its bar.</summary>
        private void LoopOnly(SimTestWorld sim, Entity mage, string spell)
        {
            sim.SetKnownLevel(mage, spell, 1);
            for (int slot = 0; slot < sim.BarOf(mage).Length; slot++)
            {
                sim.PutOnBar(mage, slot);
            }

            sim.PutOnBar(mage, 0, spell, isLooped: true);
        }

        /// <summary>A wall across the arena at x = 5 with one doorway at y = 5.</summary>
        private ContentDefinitions Doorway()
        {
            return Walled(Enumerable.Range(0, 10).Where(y => y != 5).Select(y => new int2(5, y)).ToArray());
        }

        /// <summary>
        /// A mage with one looped spell, three tiles before the doorway an ally fills for good, a calm rat within that spell's reach
        /// where the ally holds it up and where it starts, and a third member, out of everyone's way.
        /// </summary>
        private (Entity Mage, Entity Other) MageBeforeDoorway(SimTestWorld sim, string spell)
        {
            var mage = HireMage(sim);
            var ally = sim.Hire("ally", MageContent.Mage);
            var other = sim.Hire("other", MageContent.Mage);
            sim.SendGroup(sim.CreateGroup(mage, ally, other), Arena);
            LoopOnly(sim, mage, spell);
            sim.SetControlMode(other, ControlMode.Manual);
            sim.Teleport(other, new float2(1.5f, 8.5f));
            sim.StandForGood(ally, new float2(5.5f, 5.5f));
            sim.Teleport(mage, new float2(2.8f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(3.6f, 4.3f));
            return (mage, other);
        }

        /// <summary>Two calm rats within the wave and the ring of who stands at the entry.</summary>
        private void SpawnRatsBeside(SimTestWorld sim)
        {
            sim.SpawnEnemy("rat", Arena, new float2(2.9f, 1.5f));
            sim.SpawnEnemy("rat", Arena, new float2(2.9f, 2.5f));
        }

        /// <summary>Drops a tail at each place and has the mage pick them all up; a test failure when it starts any skill before.</summary>
        private void AssertNothingCastUntilLooted(SimTestWorld sim, Entity mage, params float2[] places)
        {
            foreach (var place in places)
            {
                sim.DropItem("rat_tail", 1, Arena, place);
            }

            for (int tick = 0; tick < 100 && sim.CountOf(mage, "rat_tail") < places.Length; tick++)
            {
                Assert.That(sim.SkillsSwung(mage, 1), Is.Empty, $"tick {tick}");
            }

            Assert.That(sim.CountOf(mage, "rat_tail"), Is.EqualTo(places.Length));
        }

        /// <summary>The ticks until the mage's skill hits somebody or its area lands; <paramref name="most"/> when it doesn't in so many.</summary>
        private int TicksUntilLanded(SimTestWorld sim, Entity mage, string skill, int most)
        {
            for (int tick = 0; tick < most; tick++)
            {
                sim.Tick();
                if (sim.Events<AreaHitEvent>().Any(area => area.Source == mage && area.SkillId == Id(skill))
                    || sim.Events<HitEvent>().Any(hit => hit.Source == mage && hit.SkillId == Id(skill)))
                {
                    return tick;
                }
            }

            return most;
        }

        /// <summary>The mage knows the ring and has it looped before its two spells.</summary>
        private void LoopRing(SimTestWorld sim, Entity mage)
        {
            sim.SetKnownLevel(mage, MageContent.RingOfFrost, 1);
            sim.PutOnBar(mage, 0, MageContent.RingOfFrost, isLooped: true);
            sim.PutOnBar(mage, 1, MageContent.Fireball, isLooped: true);
            sim.PutOnBar(mage, 2, MageContent.Spark, isLooped: true);
        }

        /// <summary>Orders a ball and runs until it, or as many balls as are on their way with it, has burst and its hits' effects have landed.</summary>
        private void CastFireball(SimTestWorld sim, Entity mage, Entity target, int bursts = 1)
        {
            sim.OrderSkill(mage, MageContent.Fireball, target);
            for (int i = 0; i < 60; i++)
            {
                sim.Tick();
                bursts -= sim.Events<AreaHitEvent>().Count(area => area.SkillId == Id(MageContent.Fireball));
                if (bursts <= 0)
                {
                    sim.Tick();
                    return;
                }
            }

            Assert.Fail("precondition: the ball burst");
        }

        /// <summary>What a Meteor takes from the rat it falls on, and the ticks from the order until it does; with both focuses known.</summary>
        private (int Lost, int Ticks) CastMeteor(bool isStaffChanged)
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            sim.SetKnownLevel(mage, MageContent.TwoHandedFocus, 1);
            sim.SetKnownLevel(mage, MageContent.OneHandedFocus, 1);
            sim.Equip(mage, MageContent.TallStaff, MainHand);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(2);
            sim.OrderSkill(mage, MageContent.Meteor, rat);
            sim.Tick(5);
            if (isStaffChanged)
            {
                sim.Equip(mage, MageContent.WoodenStaff, MainHand);
            }

            for (int ticks = 5; ticks < 80; ticks++)
            {
                int lost = PointReads.Hundredths(RatHealth) - HealthOf(sim, rat);
                if (lost > 0)
                {
                    return (lost, ticks);
                }

                sim.Tick();
            }

            return default;
        }

        private List<AreaHitEvent> AreasOver(SimTestWorld sim, int ticks)
        {
            var areas = new List<AreaHitEvent>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                areas.AddRange(sim.Events<AreaHitEvent>());
            }

            return areas;
        }

        /// <summary>Every hit of burning in this many ticks.</summary>
        private List<(Entity Target, Entity Source, int Amount)> BurnsOver(SimTestWorld sim, int ticks)
        {
            var burns = new List<(Entity, Entity, int)>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                burns.AddRange(sim.Events<HitEvent>().Where(hit => hit.IsOverTime && hit.EffectId == Id(MageContent.Burning)).Select(hit => (hit.Target, hit.Source, hit.Amount)));
            }

            return burns;
        }

        private ContentId[] EffectsOn(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Select(effect => effect.EffectId).ToArray();
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthInHundredths(unit);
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
