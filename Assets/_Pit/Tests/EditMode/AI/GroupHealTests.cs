using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// When autobattle heals the whole group (<see cref="ManaTransferContent"/>): a healer and two more in the arena, all with 100
    /// health and a threshold of 50%.
    /// </summary>
    public sealed class GroupHealTests
    {
        private const int Ticks = 20;
        private readonly float2 _far = new float2(6.5f, 1.5f);

        /// <summary>The healer counts as one of the two.</summary>
        [TestCase(100, 40, 100, ManaTransferContent.AllyHeal)]
        [TestCase(40, 100, 100, ManaTransferContent.AllyHeal)]
        [TestCase(100, 40, 40, ManaTransferContent.GroupHeal)]
        [TestCase(40, 100, 40, ManaTransferContent.GroupHeal)]
        [TestCase(100, 40, 50, ManaTransferContent.AllyHeal)]
        public void LeftOfHeal_FromTwoWoundedOn(int healer, int first, int second, string expected)
        {
            using var sim = CreateWorld();
            var group = HealerAndTwo(sim, ManaTransferContent.GroupHeal, ManaTransferContent.AllyHeal);
            SetHealth(sim, group, healer, first, second);

            sim.Tick();

            AssertSwung(sim, group.Healer, expected);
        }

        /// <summary>The slots' order decides: with Heal on the left it goes first, and the group heal follows while two are still low.</summary>
        [Test]
        public void HealLeftOfIt_HealFirst()
        {
            using var sim = CreateWorld();
            var group = HealerAndTwo(sim, ManaTransferContent.AllyHeal, ManaTransferContent.GroupHeal);
            SetHealth(sim, group, 100, 20, 20);

            Assert.That(sim.SkillsSwung(group.Healer, Ticks), Is.EqualTo(new[] { new ContentId(ManaTransferContent.AllyHeal), new ContentId(ManaTransferContent.GroupHeal) }));
        }

        /// <summary>A wounded member out of the group heal's range is none of the two; once two are in range it is not healed with them.</summary>
        [Test]
        public void OutOfRange_NeitherCountsNorIsHealed([Values] bool isHealerWounded)
        {
            using var sim = CreateWorld();
            var group = HealerAndTwo(sim, ManaTransferContent.GroupHeal, ManaTransferContent.AllyHeal);
            sim.Teleport(group.Second, _far);
            SetHealth(sim, group, isHealerWounded ? 30 : 100, 30, 10);

            sim.Tick();

            AssertSwung(sim, group.Healer, isHealerWounded ? ManaTransferContent.GroupHeal : ManaTransferContent.AllyHeal);
            if (isHealerWounded)
            {
                Assert.That((HealthOf(sim, group.Healer), HealthOf(sim, group.First), HealthOf(sim, group.Second)), Is.EqualTo((40, 40, 10)));
            }
        }

        /// <summary>Each by its own threshold.</summary>
        [Test]
        public void EachMembersOwnThreshold([Values] bool isLowered)
        {
            using var sim = CreateWorld();
            var group = HealerAndTwo(sim, ManaTransferContent.GroupHeal);
            sim.SetHealThreshold(group.Second, isLowered ? 30 : 50);
            SetHealth(sim, group, 100, 40, 40);

            sim.Tick();

            AssertSwung(sim, group.Healer, isLowered ? null : ManaTransferContent.GroupHeal);
        }

        /// <summary>With no other heal looped one wounded waits for the second, and the slots after it go on.</summary>
        [Test]
        public void OneWounded_NextSlotsGoOn()
        {
            using var sim = CreateWorld();
            var group = HealerAndTwo(sim, ManaTransferContent.GroupHeal, "battle_cry");
            SetHealth(sim, group, 100, 20, 100);
            sim.SpawnEnemy("rat", "arena", new float2(3.5f, 1.5f)); // ticks once

            AssertSwung(sim, group.Healer, "battle_cry");
        }

        private SimTestWorld CreateWorld()
        {
            return new SimTestWorld(new ManaTransferContent().Add(new TestContent().Create()));
        }

        /// <summary>A healer with these skills looped from the first slot on and two with empty bars, all near each other.</summary>
        private (Entity Healer, Entity First, Entity Second) HealerAndTwo(SimTestWorld sim, params string[] looped)
        {
            var (healer, first, second) = (sim.Hire("healer", "warrior"), sim.Hire("a", "warrior"), sim.Hire("b", "warrior"));
            foreach (var character in new[] { healer, first, second })
            {
                var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bar[slot] = default;
                }
            }

            for (int slot = 0; slot < looped.Length; slot++)
            {
                sim.SetKnownLevel(healer, looped[slot], 1);
                sim.PutOnBar(healer, slot, looped[slot], isLooped: true);
            }

            sim.SendGroup(sim.CreateGroup(healer, first, second), "arena");
            return (healer, first, second);
        }

        private void SetHealth(SimTestWorld sim, (Entity Healer, Entity First, Entity Second) group, int healer, int first, int second)
        {
            sim.EntityManager.SetHealth(group.Healer, healer);
            sim.EntityManager.SetHealth(group.First, first);
            sim.EntityManager.SetHealth(group.Second, second);
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }

        /// <summary>The unit started this skill in this tick; null: none.</summary>
        private void AssertSwung(SimTestWorld sim, Entity unit, string? skillKey)
        {
            var swing = sim.EntityManager.GetComponentData<Swing>(unit);
            var expected = skillKey != null ? (new ContentId(skillKey), sim.CurrentTick) : (default, 0u);
            Assert.That((swing.SkillId, swing.StartTick), Is.EqualTo(expected));
        }
    }
}
