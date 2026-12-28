using NUnit.Framework;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    public sealed class ObserveRequestOrderTests
    {
        private readonly Entity _watched = new Entity { Index = 1, Version = 1 };
        private readonly Entity _low = new Entity { Index = 9, Version = 1 };
        private readonly Entity _high = new Entity { Index = 2, Version = 1 };
        private readonly Entity _notAGroup = new Entity { Index = 5, Version = 1 };

        /// <summary>The group with the highest PersistentId wins, whatever the entity or request order; a non-group is rejected.</summary>
        [Test]
        public void Apply_LastValidInPersistentIdOrderWins()
        {
            var order = new ObserveRequestOrder();
            using var requests = new NativeArray<ObserveGroupRequest>(new[]
            {
                new ObserveGroupRequest { Group = _high },
                new ObserveGroupRequest { Group = _notAGroup },
                new ObserveGroupRequest { Group = Entity.Null },
                new ObserveGroupRequest { Group = _low },
            }, Allocator.Temp);
            using var groupIds = new NativeArray<ulong>(new ulong[] { 7, 9, 0, 3 }, Allocator.Temp);
            using var isGroup = new NativeArray<bool>(new[] { true, false, true, true }, Allocator.Temp);

            var result = order.Apply(_watched, requests, groupIds, isGroup, true, out int rejected, out int refusedHubViews);

            Assert.That(result, Is.EqualTo(_high));
            Assert.That((rejected, refusedHubViews), Is.EqualTo((1, 0)));
        }

        /// <summary>The view of a closed hub is refused, counted apart from what is no group, and leaves the watch as it was.</summary>
        [Test]
        public void Apply_ClosedHub_HubViewRefused()
        {
            var order = new ObserveRequestOrder();
            using var hub = new NativeArray<ObserveGroupRequest>(new[] { new ObserveGroupRequest { Group = Entity.Null }, new ObserveGroupRequest { Group = Entity.Null } }, Allocator.Temp);
            using var groupIds = new NativeArray<ulong>(new ulong[] { 0, 0 }, Allocator.Temp);
            using var isGroup = new NativeArray<bool>(new[] { false, false }, Allocator.Temp);

            Assert.That(order.Apply(_watched, hub, groupIds, isGroup, false, out int rejected, out int refusedHubViews), Is.EqualTo(_watched));
            Assert.That((rejected, refusedHubViews), Is.EqualTo((0, 2)));
        }

        /// <summary>The three arrays are index-aligned; a length mismatch is a caller bug, caught where collection checks are on.</summary>
        [Test]
        public void Apply_ArraysOfDifferentLengths_Throws()
        {
            var order = new ObserveRequestOrder();
            using var requests = new NativeArray<ObserveGroupRequest>(new[] { new ObserveGroupRequest { Group = _high } }, Allocator.Temp);
            using var groupIds = new NativeArray<ulong>(0, Allocator.Temp);
            using var isGroup = new NativeArray<bool>(new[] { true }, Allocator.Temp);

            Assert.That(() => order.Apply(_watched, requests, groupIds, isGroup, true, out _, out _), Throws.ArgumentException);
        }

        [Test]
        public void Apply_OnlyTheHubViewOrInvalid_HubViewOrUnchanged()
        {
            var order = new ObserveRequestOrder();
            using var hub = new NativeArray<ObserveGroupRequest>(new[] { new ObserveGroupRequest { Group = Entity.Null } }, Allocator.Temp);
            using var invalid = new NativeArray<ObserveGroupRequest>(new[] { new ObserveGroupRequest { Group = _notAGroup } }, Allocator.Temp);
            using var noId = new NativeArray<ulong>(new ulong[] { 0 }, Allocator.Temp);
            using var yes = new NativeArray<bool>(new[] { true }, Allocator.Temp);
            using var no = new NativeArray<bool>(new[] { false }, Allocator.Temp);

            Assert.That(order.Apply(_watched, hub, noId, yes, true, out int hubRejected, out _), Is.EqualTo(Entity.Null));
            Assert.That(hubRejected, Is.EqualTo(0));
            Assert.That(order.Apply(_watched, invalid, noId, no, true, out int invalidRejected, out _), Is.EqualTo(_watched));
            Assert.That(invalidRejected, Is.EqualTo(1));
        }
    }
}
