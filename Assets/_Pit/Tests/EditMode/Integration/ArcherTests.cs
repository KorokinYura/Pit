using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Integration
{
    /// <summary>The archer's first version (Plan 06 M5 Task 6) from the hire to the field, on the shipped content.</summary>
    public sealed class ArcherTests
    {
        // Ten minutes, asked about in thirds.
        private const int FarmThirds = 3;
        private const int FarmThirdTicks = 2000;
        // Set by the player with the slider: the rat zone nearest the entry is two arcs either side of the road, and from the end
        // of one the default doesn't reach the other, so with an unlucky spawn the character would stand there for good.
        private const float FarmSearchRadius = 15f;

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
            Assert.That(AreMet(sim, archer, ArcherContent.PowerShot), Is.True, "with the bow in its hands");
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
            Assert.That(AreMet(sim, archer, ArcherContent.ArcaneArrow), Is.False, "the Short bow is no magic bow");
        }

        /// <summary>
        /// Alone in the shipped field with the shipped settings and a raised search distance, on autobattle, it goes on killing:
        /// some in each third of the time. When it falls the player recalls it and sends it again; one that lives and stands
        /// still gets no help. It shoots Power shot when it is ready, and gets experience and gold.
        /// </summary>
        [Test]
        public void HiredArcher_Farms()
        {
            using var subscene = new SimulationSubscene();
            var settings = subscene.Find<SimConfigAuthoring>();
            using var sim = new SimTestWorld(new ArcherContent().CreateShipped(), settings: settings, ticks: 1);
            sim.Gold = 2 * settings.CreateEconomyRules().HireCost;
            var archer = HireArcher(sim);
            sim.SetSearchRadius(archer, FarmSearchRadius);
            sim.Gold = 0;
            var group = sim.CreateGroup(archer);
            sim.SendGroup(group, "field");
            using var died = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
            var kills = new int[FarmThirds];
            int powerShots = 0;
            uint lastSwing = 0;

            for (int tick = 0; tick < FarmThirds * FarmThirdTicks; tick++)
            {
                if (sim.EntityManager.GetComponentData<Group>(group).Location == Entity.Null)
                {
                    sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId("field") });
                }
                else if (sim.EntityManager.IsComponentEnabled<Fallen>(archer))
                {
                    sim.Queue(new RecallGroupRequest { Group = group });
                }

                sim.Tick();
                using (var deaths = died.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp))
                {
                    kills[tick / FarmThirdTicks] += deaths.Count(death => death.Killer == archer);
                }

                if (!sim.EntityManager.HasComponent<Swing>(archer))
                {
                    continue;
                }

                var swing = sim.EntityManager.GetComponentData<Swing>(archer);
                powerShots += swing.StartTick > lastSwing && swing.SkillId == new ContentId(ArcherContent.PowerShot) ? 1 : 0;
                lastSwing = swing.StartTick;
            }

            var character = sim.EntityManager.GetComponentData<Character>(archer);
            Assert.That(kills, Has.All.GreaterThan(0), $"kills by thirds: {string.Join(", ", kills)}");
            Assert.That(character.Level > 1 || character.Xp > 0, Is.True, "experience");
            Assert.That(sim.Gold, Is.GreaterThan(0));
            Assert.That(powerShots, Is.GreaterThan(1));
        }

        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(new ArcherContent().CreateShipped(), decisions: decisions);
        }

        /// <summary>An archer, after the starter class a new game asks for first.</summary>
        private Entity HireArcher(SimTestWorld sim)
        {
            sim.Hire("starter", "warrior");
            return sim.Hire("archer", ArcherContent.Archer);
        }

        private bool AreMet(SimTestWorld sim, Entity archer, string skillKey)
        {
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            var requirements = default(SkillRequirements);
            var gear = requirements.GearOf(sim.EntityManager.GetBuffer<EquipmentSlot>(archer, true), ref content);
            return requirements.AreMet(ref content.Skills[content.FindSkill(new ContentId(skillKey))], gear);
        }
    }
}
