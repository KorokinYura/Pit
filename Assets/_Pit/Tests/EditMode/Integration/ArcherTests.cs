using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Integration
{
    /// <summary>The archer's first version (Plan 06 M5 Task 6) from the hire to the field, on the shipped content.</summary>
    public sealed class ArcherTests
    {
        [Test]
        public void Archer_NotAStarter_RefusedFirst()
        {
            using var sim = NewSim(decisions: false);

            Assert.That(sim.Hire("first", ArcherContent.Archer), Is.EqualTo(Entity.Null));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.NotStarter }));

            Assert.That(HireArcher(sim), Is.Not.EqualTo(Entity.Null), "after a starter class it can be hired");
        }

        /// <summary>It can shoot at once: the bow it starts with is the one Power shot needs, and Power shot is on its bar, looped.</summary>
        [Test]
        public void Hire_Archer_WearsBow_PowerShotLooped()
        {
            using var sim = NewSim(decisions: false);
            var archer = HireArcher(sim);
            var layout = default(EquipmentLayout);

            var gear = sim.EntityManager.GetBuffer<EquipmentSlot>(archer);
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.MainHand)].ItemId, Is.EqualTo(new ContentId(BowContent.ShortBow)));
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.Armor)].ItemId, Is.EqualTo(new ContentId(ArcherContent.LeatherArmor)));
            Assert.That(gear.AsNativeArray().ToArray().Count(slot => !slot.IsEmpty), Is.EqualTo(2), "nothing else");

            Assert.That(sim.KnownLevel(archer, ArcherContent.PowerShot), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<KnownSkill>(archer).Length, Is.EqualTo(1), "the rest is learned");
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(archer).AsNativeArray().ToArray();
            Assert.That((bar[0].SkillId, bar[0].IsLooped), Is.EqualTo((new ContentId(ArcherContent.PowerShot), true)));
            Assert.That(bar.Skip(1).All(slot => slot.SkillId.IsNone && slot.ItemId.IsNone), Is.True);
            Assert.That(sim.AreRequirementsMet(archer, ArcherContent.PowerShot), Is.True, "with the bow in its hands");
        }

        /// <summary>Both are learned for gold at their levels, and Arcane arrow, as any learned skill, waits for the player to put it on the bar.</summary>
        [Test]
        public void Archer_LearnsForGold_LearnedSkillNotOnTheBar()
        {
            using var sim = NewSim(decisions: false);
            var archer = HireArcher(sim);
            sim.Gold = 1000;

            sim.Learn(archer, ArcherContent.ArcaneArrow);
            Assert.That(sim.KnownLevel(archer, ArcherContent.ArcaneArrow), Is.Zero, "not on level 1");
            sim.SetLevel(archer, 3);
            sim.Learn(archer, ArcherContent.ArcaneArrow);
            sim.Learn(archer, ArcherContent.EagleEye);

            Assert.That((sim.KnownLevel(archer, ArcherContent.ArcaneArrow), sim.KnownLevel(archer, ArcherContent.EagleEye)), Is.EqualTo((1, 1)));
            Assert.That(sim.Gold, Is.Zero, "500 gold each");
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(archer).AsNativeArray().ToArray();
            Assert.That(bar.Count(slot => !slot.SkillId.IsNone), Is.EqualTo(1), "Power shot alone");
            Assert.That(sim.AreRequirementsMet(archer, ArcherContent.ArcaneArrow), Is.False, "the Short bow is no magic bow");
        }

        /// <summary>Serrated arrow (Plan 07 M1) is learned for gold, and shot with the starting bow leaves its target bleeding.</summary>
        [Test]
        public void LearnsSerratedArrow_TargetBleeds()
        {
            using var sim = new SimTestWorld(new ArcherContent().Create(), decisions: false);
            var archer = HireArcher(sim);
            sim.SetLevel(archer, 4);
            sim.Gold = 600;
            sim.Learn(archer, ArcherContent.SerratedArrow);
            Assert.That((sim.KnownLevel(archer, ArcherContent.SerratedArrow), sim.Gold), Is.EqualTo((1, 0L)));
            sim.SendGroup(sim.CreateGroup(archer), "arena");
            var king = sim.SpawnEnemy("rat_king", "arena", sim.LocalPosition(archer) + new float2(3f, 0f));
            sim.Tick();

            sim.OrderSkill(archer, ArcherContent.SerratedArrow, king);
            sim.Tick(10);

            var held = sim.EntityManager.GetBuffer<ActiveEffect>(king).AsNativeArray().ToArray().Single();
            Assert.That((held.EffectId, held.Source), Is.EqualTo((new ContentId(ArcherContent.Bleeding), archer)));
            Assert.That(held.HitDamage, Is.EqualTo(8), "40% of 21: 12 and 2 a level, and the Short bow's 3");
        }

        /// <summary>
        /// Alone in the shipped field it goes on killing, some in each third of the time (<see cref="FarmRun"/>); it shoots Power
        /// shot when it is ready, and gets experience and gold.
        /// </summary>
        [Test]
        public void HiredArcher_Farms()
        {
            var run = new FarmRun().Run(ArcherContent.Archer);

            Assert.That(run.Kills, Has.All.GreaterThan(0), $"kills by thirds: {string.Join(", ", run.Kills)}");
            Assert.That(run.HasExperience, Is.True, "experience");
            Assert.That(run.Gold, Is.GreaterThan(0));
            Assert.That(run.SwingsOf(ArcherContent.PowerShot), Is.GreaterThan(1));
        }

        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(new ShippedContent().Create(), decisions: decisions);
        }

        /// <summary>An archer, after the starter class a new game asks for first.</summary>
        private Entity HireArcher(SimTestWorld sim)
        {
            return sim.HireAfterStarter("archer", ArcherContent.Archer);
        }
    }
}
