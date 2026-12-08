using System;
using NUnit.Framework;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    /// <summary>A group's autobattle settings and the requests that change them (SetGroupTacticsSystem).</summary>
    public sealed class GroupTacticsTests
    {
        [Test]
        public void NewGroup_IsDefend()
        {
            using var sim = new SimTestWorld();

            var group = sim.CreateGroup(sim.Hire("a", "warrior"));

            Assert.That(ModeOf(sim, group), Is.EqualTo(GroupTargetMode.Defend));
        }

        [Test]
        public void SetGroupTargetMode_Applies_NonGroupRejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));

            sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
            Assert.That(ModeOf(sim, group), Is.EqualTo(GroupTargetMode.Spread));

            sim.SetGroupTargetMode(sim.Stash, GroupTargetMode.Focus);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "not a group");

            sim.SetGroupTargetMode(group, (GroupTargetMode)7);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "not a mode");
            Assert.That(ModeOf(sim, group), Is.EqualTo(GroupTargetMode.Spread));
        }

        /// <summary>The determinism hash sees the mode, so two runs that differ only in it can't hash alike.</summary>
        [Test]
        public void TargetMode_ChangesStateHash()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.Tick();
            ulong before = new SimStateHasher().Hash(sim);

            sim.EntityManager.SetComponentData(group, new GroupTactics { Mode = GroupTargetMode.Focus });

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        /// <summary>Every mode the enum defines is accepted, so a new mode can't fall outside the system's check unnoticed.</summary>
        [Test]
        public void SetGroupTargetMode_EveryDefinedMode_Accepted()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));

            foreach (GroupTargetMode mode in Enum.GetValues(typeof(GroupTargetMode)))
            {
                sim.SetGroupTargetMode(group, mode);
                Assert.That(ModeOf(sim, group), Is.EqualTo(mode));
            }

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
        }

        [Test]
        public void SetGroupTargetMode_TwoInOneTick_LargestWins([Values(false, true)] bool reversed)
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            var first = reversed ? GroupTargetMode.Spread : GroupTargetMode.Focus;
            var second = reversed ? GroupTargetMode.Focus : GroupTargetMode.Spread;

            Queue(sim, new SetGroupTacticsRequest { Group = group, Mode = first });
            Queue(sim, new SetGroupTacticsRequest { Group = group, Mode = second });
            sim.Tick();

            Assert.That(ModeOf(sim, group), Is.EqualTo(GroupTargetMode.Spread));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
        }

        private GroupTargetMode ModeOf(SimTestWorld sim, Entity group)
        {
            return sim.EntityManager.GetComponentData<GroupTactics>(group).Mode;
        }

        private void Queue<T>(SimTestWorld sim, T request) where T : unmanaged, IComponentData
        {
            var entity = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(entity, request);
        }
    }
}
