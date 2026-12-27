using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The elemental mage's first version (Plan 06 M6 Task 8) from the hire to the field, on the shipped content: Fireball
    /// (reach 6, a burst of 1.5) every 8 seconds and Spark (reach 5) every 1.5 between them. In the arena it stands at the
    /// entry (1.5, 1.5), bodies are 0.3 in radius, and the rats have 100 000 health and stand still.
    /// </summary>
    public sealed class MageTests
    {
        private const string Arena = "arena";
        private const int RatHealth = 100_000;

        [Test]
        public void Mage_NotAStarter()
        {
            using var sim = NewSim(decisions: false);

            Assert.That(sim.Hire("first", MageContent.Mage), Is.EqualTo(Entity.Null));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.NotStarter }));

            Assert.That(HireMage(sim), Is.Not.EqualTo(Entity.Null), "after a starter class it can be hired");
        }

        /// <summary>It can use both skills at once: it knows them, they are looped on its bar, Fireball first, and its staff allows them.</summary>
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
            Assert.That((sim.AreRequirementsMet(mage, MageContent.Fireball), sim.AreRequirementsMet(mage, MageContent.Spark)), Is.EqualTo((true, true)), "with the staff in its hand");
        }

        [Test]
        public void Hire_Mage_HoldsBackBasicAttack()
        {
            using var sim = NewSim(decisions: false);
            var mage = HireMage(sim);

            Assert.That(sim.EntityManager.GetComponentData<BasicAttackUse>(mage).IsHeldBack, Is.True);
            Assert.That(sim.EntityManager.GetComponentData<BasicAttackUse>(sim.FindCharacter("starter")).IsHeldBack, Is.False, "the warrior attacks between its skills");
        }

        /// <summary>The rat is 6.4 from its edge: it walks no nearer than Spark needs, and never strikes with the staff.</summary>
        [Test]
        public void Autobattle_Mage_FireballThenSparks_KeepsDistance()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swings = sim.SkillsSwung(mage, 200);

            Assert.That(swings[0], Is.EqualTo(Id(MageContent.Fireball)));
            Assert.That(swings.Skip(1).TakeWhile(skill => skill == Id(MageContent.Spark)).Count(), Is.InRange(3, 6), "8 seconds of a spark every 1.5, less the walk");
            Assert.That(swings.Count(skill => skill == Id(MageContent.Fireball)), Is.GreaterThan(1), "again when it is ready");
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
            sim.Tick(30);

            foreach (var hurt in new[] { target, beside, behind })
            {
                Assert.That(HealthOf(sim, hurt), Is.LessThan(PointReads.Hundredths(RatHealth)));
            }

            Assert.That(HealthOf(sim, far), Is.EqualTo(PointReads.Hundredths(RatHealth)), "2.7 from the target's center");
        }

        /// <summary>Learned at level 3 for its gold (Plan 06 M8): it throws everyone within 2 tiles back by 2.5, 0.4 seconds after the order, and hurts nobody.</summary>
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
            sim.Tick(10);

            Assert.That(sim.LocalPosition(rats[0]).x, Is.EqualTo(9.2f).Within(0.1f));
            Assert.That(sim.LocalPosition(rats[1]).y, Is.EqualTo(1.8f).Within(0.1f));
            Assert.That(rats.Select(rat => HealthOf(sim, rat)), Is.All.EqualTo(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>A sword is no staff: the order is refused, nothing flies and no mana is spent.</summary>
        [Test]
        public void Fireball_WithoutStaff_Skipped()
        {
            using var sim = NewSim(decisions: false);
            var mage = SendMage(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Equip(mage, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            sim.Tick();
            int mana = sim.EntityManager.GetComponentData<Mana>(mage).Current;

            sim.OrderSkill(mage, MageContent.Fireball, rat);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(mage).Value, Is.EqualTo(SkillUseResult.RequirementsNotMet));
            sim.Tick(10);
            Assert.That(sim.Projectiles(), Is.Empty);
            Assert.That(HealthOf(sim, rat), Is.EqualTo(PointReads.Hundredths(RatHealth)));
            Assert.That(sim.EntityManager.GetComponentData<Mana>(mage).Current, Is.GreaterThanOrEqualTo(mana));
        }

        /// <summary>Its staff in the bag, neither skill can be used, so there is nothing to wait for: it walks up and strikes.</summary>
        [Test]
        public void Mage_OutOfStaff_AttacksByHand()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.MoveItem(sim.EquipmentOf(mage), default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand), sim.InventoryOf(mage), 0);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));

            var swings = sim.SkillsSwung(mage, 100);

            Assert.That(swings.Distinct(), Is.EqualTo(new[] { Id("slash") }));
            Assert.That(EdgeDistance(sim, mage, rat), Is.LessThan(0.6f), "at melee range");
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>Alone in the shipped field it goes on killing, some in each third of the time, with both its skills, and gets experience and gold.</summary>
        [Test]
        public void Mage_Farms()
        {
            var run = new FarmRun().Run(MageContent.Mage);

            Assert.That(run.Kills, Has.All.GreaterThan(0), $"kills by thirds: {string.Join(", ", run.Kills)}");
            Assert.That(run.HasExperience, Is.True, "experience");
            Assert.That(run.Gold, Is.GreaterThan(0));
            Assert.That(run.SwingsOf(MageContent.Fireball), Is.GreaterThan(1));
            Assert.That(run.SwingsOf(MageContent.Spark), Is.GreaterThan(1));
        }

        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(new ShippedContent().CreateOnTestMaps(RatHealth), decisions: decisions, enemyDecisions: false);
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
