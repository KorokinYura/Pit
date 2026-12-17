using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    /// <summary>A confirmed dismantle list is one deal: all its lines are dismantled, or none with one reason.</summary>
    public sealed class DismantleDealTests
    {
        [Test]
        public void Deal_AllLinesDismantled_CrystalsInStash_AnswerDone()
        {
            using var sim = StashWith("iron_sword", "great_axe");

            ulong dealId = sim.DismantleDeal((0, "iron_sword"), (1, "great_axe"));
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.Zero);
            AssertSlot(sim, 0, "crystal", 9);
            AssertSlot(sim, 1, null, 0);
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.EqualTo(2), "one event per line");
            var answer = sim.Answers.Dismantle;
            Assert.That((answer.DealId, answer.IsDone, answer.Reason.ToString()), Is.EqualTo((dealId, true, "")));
        }

        [Test]
        public void Deal_OneLineLocked_NothingChanges_OneReason_AnswerRefused()
        {
            using var sim = StashWith("iron_sword", "great_axe");
            ulong dealId = sim.DismantleDeal((0, "iron_sword"), (1, "great_axe"));
            var stash = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            var axe = stash[1];
            axe.IsLocked = true;
            stash[1] = axe;

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.Locked));
            AssertSlot(sim, 0, "iron_sword", 1);
            AssertSlot(sim, 1, "great_axe", 1);
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.Zero);
            var answer = sim.Answers.Dismantle;
            Assert.That((answer.DealId, answer.IsDone, answer.Reason.ToString()), Is.EqualTo((dealId, false, ItemRefusals.Locked)));
        }

        /// <summary>Review Focus 1: the list lives longer than a click; another copy of the same kind in the slot is not the one listed.</summary>
        [Test]
        public void DismantleDeal_SlotRefilledWithOtherInstance_RefusedWhole()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.Give(sim.Stash, "great_axe", 1);
            sim.Put(sim.InventoryOf(sim.Stash), 1, "iron_sword", 1, instance: EnhancedInstance(sim, "iron_sword", 2));
            sim.DismantleDeal((0, "great_axe"), (1, "iron_sword"));
            var other = EnhancedInstance(sim, "iron_sword", 5);
            sim.Put(sim.InventoryOf(sim.Stash), 1, "iron_sword", 1, instance: other);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.SlotChanged));
            AssertSlot(sim, 0, "great_axe", 1);
            AssertSlot(sim, 1, "iron_sword", 1);
            Assert.That(sim.SeenStack(sim.InventoryOf(sim.Stash), 1).Instance, Is.EqualTo(other));
            Assert.That(sim.EntityManager.Exists(other), Is.True, "the other copy kept");
            Assert.That(sim.Answers.Dismantle.IsDone, Is.False);
        }

        [Test]
        public void Deal_EmptyList_Refused()
        {
            using var sim = StashWith("iron_sword");

            ulong dealId = sim.DismantleDeal();
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ShopRefusals.Empty));
            AssertSlot(sim, 0, "iron_sword", 1);
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.Zero);
            var answer = sim.Answers.Dismantle;
            Assert.That((answer.DealId, answer.IsDone, answer.Reason.ToString()), Is.EqualTo((dealId, false, ShopRefusals.Empty)));
        }

        [Test]
        public void Deal_SlotListedTwice_Refused()
        {
            using var sim = StashWith("iron_sword");

            sim.DismantleDeal((0, "iron_sword"), (0, "iron_sword"));
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ShopRefusals.SlotTwice));
            AssertSlot(sim, 0, "iron_sword", 1);
            Assert.That(sim.Answers.Dismantle.IsDone, Is.False);
        }

        /// <summary>
        /// The longer deal is sent first but handled second (a list that is the start of another comes first): it finds
        /// slot 0 already broken into crystals and is refused whole.
        /// </summary>
        [Test]
        public void TwoDealsSameTick_SecondSeesFirstsWrites_ContentOrder()
        {
            using var sim = StashWith("iron_sword", "great_axe");

            ulong longer = sim.DismantleDeal((0, "iron_sword"), (1, "great_axe"));
            ulong shorter = sim.DismantleDeal((0, "iron_sword"));
            Assert.That(longer, Is.LessThan(shorter));
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.SlotChanged), "the longer deal");
            AssertSlot(sim, 0, "crystal", 3);
            AssertSlot(sim, 1, "great_axe", 1);
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.EqualTo(1));
            var answer = sim.Answers.Dismantle;
            Assert.That((answer.DealId, answer.IsDone), Is.EqualTo((longer, false)), "the answer of the deal handled last");
        }

        [Test]
        public void RefusedDeal_StashChangeVersionUnchanged()
        {
            using var sim = StashWith("iron_sword", "rusty_sword");
            sim.Tick();
            uint settled = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            sim.Tick();
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(settled), "precondition: a tick without deals doesn't write the stash");

            sim.DismantleDeal((0, "iron_sword"), (1, "rusty_sword"));
            // Read after the deal is queued: the test world's own read of the slots' instances writes.
            uint version = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.NotDismantlable));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(version), "the checks read the stash read-only");
        }

        [Test]
        public void Yield_EnhancementAddsNothing()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "iron_sword", 1, instance: EnhancedInstance(sim, "iron_sword", 4));
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.DismantleDeal((0, "iron_sword"), (1, "iron_sword"));
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.Zero);
            AssertSlot(sim, 0, "crystal", 6);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.Zero, "the instance destroyed");
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ItemDismantledEvent>());
            foreach (var dismantled in query.ToComponentDataArray<ItemDismantledEvent>(Unity.Collections.Allocator.Temp))
            {
                Assert.That(dismantled.CrystalCount, Is.EqualTo(3), "the enhanced copy yields what a fresh one does");
            }
        }

        /// <summary>A world after its first tick with one of each item in the stash's slots, in order.</summary>
        private SimTestWorld StashWith(params string[] itemKeys)
        {
            var sim = new SimTestWorld(ticks: 1);
            try
            {
                foreach (var itemKey in itemKeys)
                {
                    sim.Give(sim.Stash, itemKey, 1);
                }
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private Entity EnhancedInstance(SimTestWorld sim, string itemKey, int level)
        {
            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new ItemInstance { ItemId = new ContentId(itemKey) });
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = level });
            return instance;
        }

        private void AssertSlot(SimTestWorld sim, int slot, string? itemKey, int count)
        {
            var stack = sim.SeenStack(sim.InventoryOf(sim.Stash), slot);
            Assert.That(stack.ItemId, Is.EqualTo(itemKey != null ? new ContentId(itemKey) : default), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(count), $"count in slot {slot}");
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
