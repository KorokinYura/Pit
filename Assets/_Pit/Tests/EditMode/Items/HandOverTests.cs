using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Items
{
    /// <summary>
    /// items-and-enhancement.md, Moving items: in a location an item reaches another character's bag only from a living
    /// character near it there (HandOverDistance, edge to edge). Bodies have radius 0.5 and stand on one axis at whole
    /// offsets, so every distance is exact.
    /// </summary>
    public sealed class HandOverTests
    {
        private const float Radius = 0.5f;
        private const float Row = 5f;
        private const string TooFar = "The characters are too far apart.";
        private const string NotHere = "Items reach a character out in a location only from a character close to it there.";

        [Test]
        public void InLocation_NearLivingCharacters_InventoryToInventory_Moves()
        {
            using var sim = new SimTestWorld(decisions: false);
            var (giver, taker) = PairInArena(sim, sameGroup: true, centers: 2f);
            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.InventoryOf(taker), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(taker), 0, "rat_tail", 5);
            Assert.That(Get(sim, sim.InventoryOf(giver), 0).IsEmpty, Is.True);
        }

        [Test]
        public void InLocation_DifferentGroups_Near_Moves()
        {
            using var sim = new SimTestWorld(decisions: false);
            var (giver, taker) = PairInArena(sim, sameGroup: false, centers: 2f);
            sim.Put(sim.InventoryOf(giver), 0, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.InventoryOf(taker), 3);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(taker), 3, "iron_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(giver), 0).IsEmpty, Is.True);
        }

        [Test]
        public void InLocation_WornItemToNearBag_TakenOffIntoIt()
        {
            using var sim = new SimTestWorld(decisions: false);
            var (giver, taker) = PairInArena(sim, sameGroup: true, centers: 2f);
            sim.Equip(giver, "rusty_sword", 0);

            sim.MoveItem(sim.EquipmentOf(giver), 0, sim.InventoryOf(taker), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(taker), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(giver), 0).IsEmpty, Is.True);
        }

        [Test]
        public void InLocation_EdgesFartherThanHandOverDistance_Rejected_TooFarApart_NothingChanges()
        {
            using var sim = new SimTestWorld(decisions: false);
            // Centers 4 apart: edges 3 apart, past the distance of 2.
            var (giver, taker) = PairInArena(sim, sameGroup: true, centers: 4f);
            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);
            sim.Put(sim.InventoryOf(taker), 0, "leather_cap", 1);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.InventoryOf(taker), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo(TooFar));
            AssertSlot(sim, sim.InventoryOf(giver), 0, "rat_tail", 5);
            AssertSlot(sim, sim.InventoryOf(taker), 0, "leather_cap", 1);
            Assert.That(Get(sim, sim.InventoryOf(taker), 1).IsEmpty, Is.True);
        }

        [Test]
        public void InLocation_ExactlyAtDistance_Moves()
        {
            using var sim = new SimTestWorld(decisions: false);
            // Centers 3 apart: edges exactly 2 apart.
            var (giver, taker) = PairInArena(sim, sameGroup: true, centers: 3f);
            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.InventoryOf(taker), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(taker), 0, "rat_tail", 5);
        }

        [Test]
        public void InLocation_IntoAnothersEquipment_Rejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var (giver, taker) = PairInArena(sim, sameGroup: true, centers: 2f);
            sim.Put(sim.InventoryOf(giver), 0, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.EquipmentOf(taker), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo(NotHere));
            AssertSlot(sim, sim.InventoryOf(giver), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(taker), 0).IsEmpty, Is.True);
        }

        [Test]
        public void DifferentLocations_Rejected_NothingChanges()
        {
            using var sim = new SimTestWorld(decisions: false);
            var giver = sim.Hire("a", "warrior");
            var taker = sim.Hire("b", "warrior");
            sim.SendGroup(sim.CreateGroup(giver), "arena");
            sim.SendGroup(sim.CreateGroup(taker), "field");
            // The same local spot in both: only the location sets them apart.
            Place(sim, giver, 2f);
            Place(sim, taker, 2f);
            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.InventoryOf(taker), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo(NotHere));
            AssertSlot(sim, sim.InventoryOf(giver), 0, "rat_tail", 5);
            Assert.That(Count(sim, taker, "rat_tail"), Is.EqualTo(0));
        }

        [Test]
        public void LocationCharacter_FromStash_Rejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            sim.Give(sim.Stash, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(hero), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo(NotHere));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);
            Assert.That(Count(sim, hero, "rat_tail"), Is.EqualTo(0));
        }

        /// <summary>Anything goes into the stash from anywhere.</summary>
        [Test]
        public void LocationCharacter_IntoStash_StillMoves()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            sim.Equip(hero, "rusty_sword", 0);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), -1);
            Assert.That(Rejections(sim), Is.EqualTo(0), "from the bag");
            sim.MoveItem(sim.EquipmentOf(hero), 0, sim.InventoryOf(sim.Stash), -1);
            Assert.That(Rejections(sim), Is.EqualTo(0), "worn");

            Assert.That(Count(sim, sim.Stash, "rat_tail"), Is.EqualTo(5));
            Assert.That(Count(sim, sim.Stash, "rusty_sword"), Is.EqualTo(1));
        }

        [Test]
        public void DeadGiverOrTaker_Rejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var dead = sim.CreateDeadMember();
            var living = sim.FindCharacter("b");
            sim.Put(sim.InventoryOf(dead), 0, "rat_tail", 5);
            sim.Put(sim.InventoryOf(living), 0, "leather_cap", 1);

            sim.MoveItem(sim.InventoryOf(dead), 0, sim.InventoryOf(living), -1);
            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character takes no item orders."), "a dead giver");
            sim.MoveItem(sim.InventoryOf(living), 0, sim.InventoryOf(dead), -1);
            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character takes no item orders."), "a dead taker");

            AssertSlot(sim, sim.InventoryOf(dead), 0, "rat_tail", 5);
            AssertSlot(sim, sim.InventoryOf(living), 0, "leather_cap", 1);
        }

        /// <summary>The hub's rule is unchanged: a character in the hub takes items from anyone alive, wherever the giver is.</summary>
        [Test]
        public void HubTaker_FromGiverInLocation_StillMoves()
        {
            using var sim = new SimTestWorld(decisions: false);
            var giver = sim.HireInArena();
            var taker = sim.Hire("b", "warrior");
            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.InventoryOf(taker), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(taker), 0, "rat_tail", 5);
        }

        [Test]
        public void LocationTaker_FromHubGiver_Rejected_NotHere()
        {
            using var sim = new SimTestWorld(decisions: false);
            var taker = sim.HireInArena();
            var giver = sim.Hire("b", "warrior");
            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(giver), 0, sim.InventoryOf(taker), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo(NotHere));
            AssertSlot(sim, sim.InventoryOf(giver), 0, "rat_tail", 5);
            Assert.That(Count(sim, taker, "rat_tail"), Is.EqualTo(0));
        }

        /// <summary>The distance is read in the tick that applies the move, not when the player dragged.</summary>
        [Test]
        public void WalkedApartBeforeTheTick_Rejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var (giver, taker) = PairInArena(sim, sameGroup: true, centers: 2f);
            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(giver), FromSlot = 0, ItemId = new ContentId("rat_tail"), To = sim.InventoryOf(taker), ToSlot = -1 });

            Place(sim, taker, 6f);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(TooFar));
            AssertSlot(sim, sim.InventoryOf(giver), 0, "rat_tail", 5);
            Assert.That(Count(sim, taker, "rat_tail"), Is.EqualTo(0));
        }

        /// <summary>
        /// Two characters near a third hand it an item in one tick, and it has room for one: the giver first in content
        /// order (PersistentId) gets it in, whatever order the requests were made in.
        /// </summary>
        [Test]
        public void TwoHandOversOneTick_OrderedByContent()
        {
            using var sim = new SimTestWorld(decisions: false);
            var first = sim.Hire("a", "warrior");
            var taker = sim.Hire("b", "warrior");
            var second = sim.Hire("c", "warrior");
            sim.SendGroup(sim.CreateGroup(first, taker, second), "arena");
            Place(sim, first, 2f);
            Place(sim, taker, 4f);
            Place(sim, second, 6f);
            sim.Give(taker, "leather_cap", 19);
            sim.Put(sim.InventoryOf(first), 0, "iron_sword", 1);
            sim.Put(sim.InventoryOf(second), 0, "rusty_sword", 1);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(second), FromSlot = 0, ItemId = new ContentId("rusty_sword"), To = sim.InventoryOf(taker), ToSlot = -1 });
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(first), FromSlot = 0, ItemId = new ContentId("iron_sword"), To = sim.InventoryOf(taker), ToSlot = -1 });

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("No room for the item."));
            AssertSlot(sim, sim.InventoryOf(taker), 19, "iron_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(first), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(second), 0, "rusty_sword", 1);
        }

        /// <summary>A hand-over refused as too far or from the hub leaves both bags' change versions.</summary>
        [TestCase(true, TooFar)]
        [TestCase(false, NotHere)]
        public void Move_Refused_SourceVersionUnchanged(bool isGiverInArena, string reason)
        {
            using var sim = new SimTestWorld(decisions: false);
            var (giver, taker) = PairInArena(sim, sameGroup: false, centers: 4f);
            if (!isGiverInArena)
            {
                sim.Recall(sim.EntityManager.GetComponentData<Pit.Sim.Roster.GroupMember>(giver).Group);
            }

            sim.Put(sim.InventoryOf(giver), 0, "rat_tail", 5);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(giver), FromSlot = 0, ItemId = new ContentId("rat_tail"), To = sim.InventoryOf(taker), ToSlot = -1 });
            uint source = sim.ChangeVersionOf<InventorySlot>(giver);
            uint target = sim.ChangeVersionOf<InventorySlot>(taker);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(reason));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(giver), Is.EqualTo(source), "the giver's bag");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(taker), Is.EqualTo(target), "the taker's bag");
        }

        /// <summary>Hires "a" and "b", sends them to the arena (one group or two) and stands them on one row, centers apart.</summary>
        private (Entity Giver, Entity Taker) PairInArena(SimTestWorld sim, bool sameGroup, float centers)
        {
            var giver = sim.Hire("a", "warrior");
            var taker = sim.Hire("b", "warrior");
            if (sameGroup)
            {
                sim.SendGroup(sim.CreateGroup(giver, taker), "arena");
            }
            else
            {
                sim.SendGroup(sim.CreateGroup(giver), "arena");
                sim.SendGroup(sim.CreateGroup(taker), "arena");
            }

            Place(sim, giver, 2f);
            Place(sim, taker, 2f + centers);
            return (giver, taker);
        }

        /// <summary>A body of radius 0.5 on the test row at a whole local x.</summary>
        private void Place(SimTestWorld sim, Entity unit, float x)
        {
            sim.EntityManager.SetComponentData(unit, new BodyRadius { Value = Radius });
            sim.Teleport(unit, new float2(x, Row));
        }

        private ItemStack Get(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            return sim.CreateItemContainers().Get(container, slot);
        }

        private void AssertSlot(SimTestWorld sim, ItemContainerRef container, int slot, string itemKey, int count)
        {
            var stack = Get(sim, container, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(count), $"count in slot {slot}");
        }

        private int Count(SimTestWorld sim, Entity owner, string itemKey)
        {
            return new InventoryEditor(sim.EntityManager.GetBuffer<InventorySlot>(owner), sim.GetSingleton<ContentDatabase>().Blob).CountOf(new ContentId(itemKey));
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
