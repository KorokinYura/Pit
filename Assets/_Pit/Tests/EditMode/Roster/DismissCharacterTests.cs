using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    /// <summary>
    /// DismissCharacterSystem and DismissRule: who can be dismissed, what becomes of its items and its group, and two
    /// dismissals in one tick. With another command in the same tick: DismissSameTickTests.
    /// </summary>
    public sealed class DismissCharacterTests
    {
        private SimTestWorld _sim = null!;

        private EntityManager Entities => _sim.EntityManager;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(ticks: 1, stashCapacity: 3);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void FromThePool_GoneForGood_IdNeverUsedAgain()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            ulong gone = Entities.GetComponentData<PersistentId>(b).Value;

            Dismiss(b);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That((Entities.Exists(a), Entities.Exists(b)), Is.EqualTo((true, false)));
            Assert.That(_sim.CountEntitiesWith<DismissCharacterRequest>(), Is.Zero);
            Assert.That(Entities.GetComponentData<PersistentId>(Hire("c")).Value, Is.GreaterThan(gone));
        }

        [Test]
        public void FromAHubGroup_OthersKeepOrder()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(c, a, b);

            Dismiss(a);

            Assert.That(Entities.Exists(a), Is.False);
            Assert.That(Entities.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray().Select(entry => entry.Character), Is.EqualTo(new[] { c, b }));
        }

        /// <summary>A group left empty goes with its last member; a watched one leaves the player at the hub.</summary>
        [Test]
        public void LastOfAWatchedGroup_GroupGone_HubWatched()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var (left, kept) = (_sim.CreateGroup(a), _sim.CreateGroup(b));
            _sim.Observe(left);
            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(left), "precondition: watched");

            Dismiss(a);

            Assert.That((Entities.Exists(left), Entities.Exists(kept)), Is.EqualTo((false, true)));
            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
            Assert.That(_sim.CountEntitiesWith<ObserveGroupRequest>(), Is.Zero);
        }

        /// <summary>The bag's items first, then the worn ones, each keeping its lock and its enhancement.</summary>
        [Test]
        public void Items_GoToTheStash_LocksAndEnhancementsKept()
        {
            Hire("a");
            var b = Hire("b");
            Undress(b);
            var (held, worn) = (Enhanced("iron_sword", 2), Enhanced("iron_sword", 3));
            _sim.Put(_sim.InventoryOf(b), 1, "iron_sword", 1, isLocked: true, instance: held);
            _sim.Put(_sim.InventoryOf(b), 4, "heal_potion", 7, isLocked: true);
            _sim.Put(_sim.EquipmentOf(b), 0, "iron_sword", 1, isLocked: true, instance: worn);

            Dismiss(b);

            Assert.That(Entities.Exists(b), Is.False);
            Assert.That(Stash(), Is.EqualTo(new[]
            {
                (new ContentId("iron_sword"), 1, held, true),
                (new ContentId("heal_potion"), 7, Entity.Null, true),
                (new ContentId("iron_sword"), 1, worn, true),
            }));
            Assert.That(new[] { held, worn }.Select(instance => Entities.GetComponentData<Enhancement>(instance).Level), Is.EqualTo(new[] { 2, 3 }));
        }

        /// <summary>A locked stack that tops up one of the stash stays locked with it.</summary>
        [Test]
        public void LockedStack_TopsUpAStack_StaysLocked()
        {
            Hire("a");
            var b = Hire("b");
            Undress(b);
            _sim.Give(_sim.Stash, "heal_potion", 5);
            _sim.Put(_sim.InventoryOf(b), 0, "heal_potion", 7, isLocked: true);

            Dismiss(b);

            Assert.That(Stash(), Is.EqualTo(new[] { (new ContentId("heal_potion"), 12, Entity.Null, true) }));
        }

        /// <summary>The stash's three slots are taken and its potions have room for 15: two stacks of the bag are checked together.</summary>
        [TestCase(10, 5, true)]
        [TestCase(10, 6, false)]
        public void FullStash_StacksTopUp_AllOrNothing(int first, int second, bool isDismissed)
        {
            Hire("a");
            var b = Hire("b");
            Undress(b);
            _sim.Put(_sim.InventoryOf(_sim.Stash), 0, "heal_potion", 5);
            _sim.Put(_sim.InventoryOf(_sim.Stash), 1, "iron_sword", 1);
            _sim.Put(_sim.InventoryOf(_sim.Stash), 2, "iron_sword", 1);
            _sim.Put(_sim.InventoryOf(b), 0, "heal_potion", first);
            _sim.Put(_sim.InventoryOf(b), 1, "heal_potion", second);
            var stash = Stash();
            uint version = _sim.ChangeVersionOf<InventorySlot>(_sim.Stash);

            Dismiss(b);

            Assert.That(Entities.Exists(b), Is.EqualTo(!isDismissed));
            if (isDismissed)
            {
                Assert.That(Stash()[0], Is.EqualTo((new ContentId("heal_potion"), 20, Entity.Null, false)));
                return;
            }

            AssertRefused(RosterRefusals.DismissNoRoom);
            Assert.That(Stash(), Is.EqualTo(stash));
            Assert.That(_sim.ChangeVersionOf<InventorySlot>(_sim.Stash), Is.EqualTo(version), "nothing was written");
            Assert.That(_sim.CountOf(b, "heal_potion"), Is.EqualTo(first + second));
        }

        /// <summary>What is worn needs its room as the bag does.</summary>
        [Test]
        public void WornItemWithoutRoom_Refused_StillWorn()
        {
            Hire("a");
            var b = Hire("b");
            Undress(b);
            _sim.Put(_sim.EquipmentOf(b), 0, "iron_sword", 1);
            for (int i = 0; i < 3; i++)
            {
                _sim.Put(_sim.InventoryOf(_sim.Stash), i, "iron_sword", 1);
            }

            Dismiss(b);

            AssertRefused(RosterRefusals.DismissNoRoom);
            Assert.That(_sim.SeenItem(_sim.EquipmentOf(b), 0), Is.EqualTo(new ContentId("iron_sword")));
        }

        /// <summary>An item the content doesn't know has no place in the stash, and nothing is lost in silence.</summary>
        [Test]
        public void UnknownItem_Refused()
        {
            Hire("a");
            var b = Hire("b");
            _sim.Put(_sim.InventoryOf(b), 0, "no_such_item", 1);

            Dismiss(b);

            AssertRefused(RosterRefusals.DismissNoRoom);
            Assert.That(Entities.Exists(b), Is.True);
        }

        [Test]
        public void OutInALocation_Refused()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            _sim.SendGroup(_sim.CreateGroup(b), "arena");

            Dismiss(b);

            AssertRefused(RosterRefusals.DismissAway);
            Assert.That((Entities.Exists(a), Entities.Exists(b)), Is.EqualTo((true, true)));
        }

        [Test]
        public void HubClosed_Refused()
        {
            Hire("a");
            var b = Hire("b");
            _sim.CloseLocation("hub");

            _sim.Queue(new DismissCharacterRequest { Character = b });
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.HubClosed }));
            Assert.That(Entities.Exists(b), Is.True);
        }

        /// <summary>A loaded group on its way back into its location takes no change.</summary>
        [Test]
        public void GroupGoingBackAfterALoad_Refused()
        {
            var (_, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(b, c);
            Entities.AddComponentData(group, new ReenterLocation { LocationId = new ContentId("arena") });

            Dismiss(b);

            AssertRefused(RosterRefusals.DismissReentering);
            Assert.That(Entities.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(2));
        }

        [Test]
        public void Dead_Refused()
        {
            Hire("a");
            var b = Hire("b");
            Entities.SetComponentEnabled<Fallen>(b, true);

            Dismiss(b);

            AssertRefused(RosterRefusals.DismissDead);
            Assert.That(Entities.Exists(b), Is.True);
        }

        /// <summary>The last one stays; the dead and those away count as somebody left.</summary>
        [Test]
        public void TheLastCharacter_Refused_OneAwayIsEnough()
        {
            var a = Hire("a");

            Dismiss(a);
            AssertRefused(RosterRefusals.DismissLast);

            _sim.SendGroup(_sim.CreateGroup(Hire("b")), "arena");
            Dismiss(a);
            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(Entities.Exists(a), Is.False);
        }

        [Test]
        public void NotACharacter_Refused()
        {
            var a = Hire("a");

            _sim.Queue(new DismissCharacterRequest { Character = Entity.Null });
            _sim.Queue(new DismissCharacterRequest { Character = _sim.Stash });
            _sim.Tick();

            AssertRefused(RosterRefusals.DismissGone, RosterRefusals.DismissGone);
            Assert.That(Entities.Exists(a), Is.True);
        }

        [Test]
        public void TwiceInOneTick_GoesOnce()
        {
            var (_, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(b, c);

            _sim.Queue(new DismissCharacterRequest { Character = b });
            _sim.Queue(new DismissCharacterRequest { Character = b });
            _sim.Tick();

            AssertRefused(RosterRefusals.DismissGone);
            Assert.That((Entities.Exists(b), Entities.Exists(c)), Is.EqualTo((false, true)));
            Assert.That(Entities.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(1));
        }

        /// <summary>The older one goes, whichever was asked first.</summary>
        [Test]
        public void TheLastTwoInOneTick_ByPersistentId_OneStays([Values] bool isReversed)
        {
            var (a, b) = (Hire("a"), Hire("b"));

            DismissBoth(a, b, isReversed);

            AssertRefused(RosterRefusals.DismissLast);
            Assert.That((Entities.Exists(a), Entities.Exists(b)), Is.EqualTo((false, true)));
        }

        /// <summary>Room for the items of one: the older one takes it.</summary>
        [Test]
        public void TwoInOneTick_RoomForOnesItems_TheSecondStays([Values] bool isReversed)
        {
            var (_, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            foreach (var character in new[] { b, c })
            {
                Undress(character);
                _sim.Put(_sim.InventoryOf(character), 0, "iron_sword", 1);
                _sim.Put(_sim.InventoryOf(character), 1, "iron_sword", 1);
            }

            DismissBoth(b, c, isReversed);

            AssertRefused(RosterRefusals.DismissNoRoom);
            Assert.That((Entities.Exists(b), Entities.Exists(c)), Is.EqualTo((false, true)));
            Assert.That((Stash().Length, _sim.CountOf(c, "iron_sword")), Is.EqualTo((2, 2)));
        }

        /// <summary>No gold comes back, and the next hire costs what it did: a dismissal returns no free hire.</summary>
        [Test]
        public void Wallet_Unchanged_NextHireCostsTheSame()
        {
            var economy = _sim.GetSingleton<EconomyRules>();
            (economy.HireCost, economy.FreeHires) = (1000, 2);
            _sim.SetSingleton(economy);
            var (_, b) = (Hire("a"), Hire("b"));
            _sim.Gold = 1500;
            var before = _sim.GetSingleton<PlayerWallet>();

            Dismiss(b);
            Assert.That(_sim.GetSingleton<PlayerWallet>(), Is.EqualTo(before));

            Hire("c");
            Assert.That((_sim.Gold, _sim.HiredCount), Is.EqualTo((500L, 3)));
        }

        private Entity Hire(string name)
        {
            return _sim.Hire(name, "warrior");
        }

        private void Dismiss(Entity character)
        {
            _sim.Queue(new DismissCharacterRequest { Character = character });
            _sim.Tick();
        }

        private void DismissBoth(Entity first, Entity second, bool isReversed)
        {
            _sim.Queue(new DismissCharacterRequest { Character = isReversed ? second : first });
            _sim.Queue(new DismissCharacterRequest { Character = isReversed ? first : second });
            _sim.Tick();
        }

        private void AssertRefused(params string[] reasons)
        {
            Assert.That(_sim.RejectionReasons(), Is.EqualTo(reasons));
        }

        /// <summary>Takes the starting gear off, so a test counts only what it gives.</summary>
        private void Undress(Entity character)
        {
            var worn = Entities.GetBuffer<EquipmentSlot>(character);
            for (int i = 0; i < worn.Length; i++)
            {
                worn[i] = new EquipmentSlot { Kind = worn[i].Kind };
            }
        }

        private Entity Enhanced(string itemKey, int level)
        {
            using var commands = new EntityCommandBuffer(Unity.Collections.Allocator.Temp);
            ref var ids = ref Entities.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>()).GetSingletonRW<PersistentIdAllocator>().ValueRW;
            ulong id = ids.Allocate();
            new ItemInstanceFactory(commands).Create(new ContentId(itemKey), id, level);
            commands.Playback(Entities);
            using var instances = Entities.CreateEntityQuery(ComponentType.ReadOnly<Enhancement>(), ComponentType.ReadOnly<PersistentId>()).ToEntityArray(Unity.Collections.Allocator.Temp);
            return instances.ToArray().Single(instance => Entities.GetComponentData<PersistentId>(instance).Value == id);
        }

        private (ContentId Item, int Count, Entity Instance, bool IsLocked)[] Stash()
        {
            return Entities.GetBuffer<InventorySlot>(_sim.Stash, true).AsNativeArray().ToArray().Select(slot => (slot.ItemId, slot.Count, slot.Instance, slot.IsLocked)).ToArray();
        }
    }
}
