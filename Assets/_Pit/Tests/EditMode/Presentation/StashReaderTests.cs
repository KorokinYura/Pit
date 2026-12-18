using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The stash's read for its windows: the slots are read again only when they or an item's level may have changed.</summary>
    public sealed class StashReaderTests
    {
        private const int Items = 1000;

        [Test]
        public void StashUnchanged_SkipsRead()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var stash = sim.InventoryOf(sim.Stash);
            for (int i = 0; i < Items; i++)
            {
                sim.Put(stash, i, i % 2 == 0 ? "iron_sword" : "rat_tail", 1);
            }

            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = 2 });
            sim.Put(stash, 3, "iron_sword", 1, instance: instance);
            // Written before a tick: the systems' versions move past the writes.
            sim.Tick();
            var reader = new StashReader(sim.World);
            reader.Read();
            var snapshot = reader.Snapshot.Value;
            Assert.That(snapshot.Count, Is.EqualTo(Items));
            Assert.That(snapshot.Capacity, Is.EqualTo(sim.GetSingleton<SharedStash>().Capacity));
            Assert.That(snapshot.Owner, Is.EqualTo(sim.Stash));
            Assert.That(snapshot.Find(3).Level, Is.EqualTo(2));
            uint version = reader.Snapshot.Version;

            // Unchanged: no read and no allocation.
            Assert.That(() => reader.Read(), Is.Not.AllocatingGCMemory());
            Assert.That(reader.Snapshot.Version, Is.EqualTo(version));

            // A slot that changed, a level that changed and a slot that emptied are read.
            sim.Put(stash, Items - 1, "weapon_scroll", 4);
            sim.Tick();
            reader.Read();
            Assert.That(reader.Snapshot.Value.Find(Items - 1).Count, Is.EqualTo(4));
            sim.EntityManager.SetComponentData(instance, new Enhancement { Level = 3 });
            sim.Tick();
            reader.Read();
            Assert.That(reader.Snapshot.Value.Find(3).Level, Is.EqualTo(3));
            sim.CreateItemContainers().Set(stash, 5, default(ItemStack));
            sim.Tick();
            version = reader.Snapshot.Version;
            reader.Read();
            Assert.That(reader.Snapshot.Version, Is.Not.EqualTo(version));
            Assert.That(reader.Snapshot.Value.Count, Is.EqualTo(Items - 1));
            Assert.That(reader.Snapshot.Value.IndexOf(5), Is.EqualTo(-1), "an empty slot is no item");
            Assert.That(reader.Snapshot.Value.Slots[5], Is.EqualTo(6));
        }
    }
}
