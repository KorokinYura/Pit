using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    /// <summary>
    /// A dismissal beside another command on the same character in one tick: what decides who is in which group and where the
    /// groups are is done first, and every later command finds the character gone.
    /// </summary>
    public sealed class DismissSameTickTests
    {
        private SimTestWorld _sim = null!;
        private Entity _first;
        private Entity _gone;

        private EntityManager Entities => _sim.EntityManager;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(ticks: 1);
            _first = _sim.Hire("a", "warrior");
            _gone = _sim.Hire("b", "warrior");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        /// <summary>The hire is asked first, so the place a dismissal frees is there on the next tick.</summary>
        [Test]
        public void Hire_AtTheLimit_Refused_Dismissed()
        {
            _sim.CharacterLimit = 2;
            _sim.Queue(new HireCharacterRequest { Name = "c", ClassId = new ContentId("warrior") });

            Dismiss();

            AssertGone(RosterRefusals.TooMany);
            Assert.That(_sim.Hire("c", "warrior"), Is.Not.EqualTo(Entity.Null));
        }

        /// <summary>The new group is made, and goes with its only member.</summary>
        [Test]
        public void CreateGroup_MadeFirst_LeftEmpty_Gone()
        {
            _sim.Queue(default(CreateGroupRequest), new CreateGroupRequestMember { Character = _gone });

            Dismiss();

            AssertGone();
            Assert.That(_sim.CountEntitiesWith<Group>(), Is.Zero);
        }

        [Test]
        public void MoveToAHubGroup_MovedFirst_LeavesIt()
        {
            var group = _sim.CreateGroup(_first);
            _sim.Queue(new MoveMemberRequest { Character = _gone, ToGroup = group });

            Dismiss();

            AssertGone();
            AssertMembers(group, _first);
        }

        /// <summary>Who joined a group out in a location is there, so the dismissal is refused.</summary>
        [Test]
        public void MoveToAGroupInALocation_Joined_DismissalRefused()
        {
            var group = _sim.CreateGroup(_first);
            _sim.SendGroup(group, "arena");
            _sim.Queue(new MoveMemberRequest { Character = _gone, ToGroup = group });

            Dismiss();

            AssertStays();
            AssertMembers(group, _first, _gone);
        }

        [Test]
        public void Reorder_DoneFirst()
        {
            var third = _sim.Hire("c", "warrior");
            var group = _sim.CreateGroup(_first, _gone, third);
            _sim.QueueReorder(group, third, _gone, _first);

            Dismiss();

            AssertGone();
            AssertMembers(group, third, _first);
        }

        [Test]
        public void Disband_DoneFirst_DismissedFromThePool()
        {
            _sim.Queue(new DisbandGroupRequest { Group = _sim.CreateGroup(_first, _gone) });

            Dismiss();

            AssertGone();
            Assert.That(_sim.CountEntitiesWith<Group>(), Is.Zero);
        }

        [Test]
        public void Send_GoneOut_DismissalRefused()
        {
            _sim.Queue(new SendGroupRequest { Group = _sim.CreateGroup(_gone), LocationId = new ContentId("arena") });

            Dismiss();

            AssertStays();
        }

        [Test]
        public void Recall_HomeFirst_Dismissed()
        {
            var group = _sim.CreateGroup(_gone, _first);
            _sim.SendGroup(group, "arena");
            _sim.Queue(new RecallGroupRequest { Group = group });

            Dismiss();

            AssertGone();
            AssertMembers(group, _first);
        }

        /// <summary>A rejoin raises the dead in its location, so the raised one is still out there.</summary>
        [Test]
        public void Rejoin_RaisedOutThere_DismissalRefused()
        {
            var group = _sim.CreateGroup(_gone, _first);
            _sim.SendGroup(group, "arena");
            _sim.RequestDamage(_gone, 100000);
            _sim.Tick();
            _sim.Queue(new RejoinGroupRequest { Group = group });

            Dismiss();

            AssertStays();
        }

        /// <summary>Asking to watch the group that the dismissal empties ends at the hub.</summary>
        [Test]
        public void Observe_TheGroupLeftEmpty_HubWatched()
        {
            _sim.Queue(new ObserveGroupRequest { Group = _sim.CreateGroup(_gone) });

            Dismiss();

            Assert.That(Entities.Exists(_gone), Is.False);
            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
        }

        /// <summary>Every command that names a character and runs later is refused because there is no such character, and changes nothing in the stash.</summary>
        [Test]
        public void LaterCommands_FindNobody_EachRefused()
        {
            _sim.Put(_sim.InventoryOf(_gone), 0, "iron_sword", 1);
            _sim.Put(_sim.InventoryOf(_gone), 1, "weapon_scroll", 1);
            _sim.Give(_sim.Stash, "heal_potion", 5);
            var (bag, stash, sword, potion) = (_sim.InventoryOf(_gone), _sim.InventoryOf(_sim.Stash), new ContentId("iron_sword"), new ContentId("heal_potion"));
            var skill = new ContentId("basic_strike");
            const string outside = "Character is not in a location.";
            const string noContainer = "Item container does not exist.";
            var expected = new List<string>();
            void Queue<T>(string reason, T request)
                where T : unmanaged, IComponentData
            {
                _sim.Queue(request);
                expected.Add(reason);
            }

            Queue("Character does not exist.", new SetControlModeRequest { Character = _gone, Mode = ControlMode.Manual });
            Queue(outside, new ManualMoveRequest { Character = _gone });
            Queue(outside, new ManualAttackRequest { Character = _gone, Target = _first });
            Queue(outside, new ManualFollowRequest { Character = _gone, Ally = _first });
            Queue(outside, new ManualApproachRequest { Character = _gone, Target = _first });
            Queue(outside, new ManualStopRequest { Character = _gone });
            Queue(outside, new UseSkillBarSlotRequest { Character = _gone, SkillId = skill });
            Queue(outside, new UseBagItemRequest { Character = _gone, ItemId = potion });
            Queue("Only a character has a skill bar.", new SetSkillBarSlotRequest { Character = _gone, ItemId = potion });
            Queue("Only a character has a skill bar.", new SwapSkillBarSlotsRequest { Character = _gone, To = 1 });
            Queue("Only a character has a heal threshold.", new SetThresholdRequest { Character = _gone, Kind = ThresholdKind.Heal, Percent = 10 });
            Queue("Only a character has a search distance.", new SetSearchRadiusRequest { Character = _gone, Value = 5f });
            Queue("Only a character has an auto-loot setting.", new SetAutoActionRequest { Character = _gone, Kind = AutoActionKind.Loot });
            Queue(RosterRefusals.NotACharacter, new SetAppearanceRequest { Character = _gone });
            Queue("Only a character can learn skills.", new LearnSkillRequest { Character = _gone, SkillId = skill });
            Queue("Only a character can raise skills.", new RaiseSkillLevelRequest { Character = _gone, SkillId = skill });
            Queue("Only a character can switch skills.", new SwitchToggleRequest { Character = _gone, SkillId = skill, IsOn = true });
            Queue(noContainer, new MoveItemRequest { From = bag, ItemId = sword, To = stash, ToSlot = 3 });
            Queue(noContainer, new MoveItemRequest { From = stash, ItemId = potion, To = bag, ToSlot = 3 });
            Queue("Only a filled slot can be locked or unlocked.", new SetItemLockRequest { Container = bag, ItemId = sword, IsLocked = true });
            Queue("Only a character can unload its inventory.", new UnloadInventoryRequest { Character = _gone });
            Queue(noContainer, new EnhanceItemRequest { Container = bag, ItemId = sword, ScrollContainer = bag, ScrollSlot = 1, ScrollItemId = new ContentId("weapon_scroll") });
            Queue("The character doesn't exist.", new GiveItemRequest { Character = _gone, ItemId = potion, Count = 1 });
            Queue("The character doesn't exist.", new GiveXpRequest { Character = _gone, Amount = 100 });
            _sim.Queue(new BuyRequest { DealId = 1, ShopId = new ContentId("general_store"), Target = bag }, new BuyRequestLine { ItemId = new ContentId("weapon_scroll"), Count = 1 });
            expected.Add(ShopRefusals.NotIntoHubInventory);

            Dismiss();

            Assert.That(Entities.Exists(_gone), Is.False);
            string[] reasons = _sim.RejectionReasons();
            Assert.That(reasons, Is.EquivalentTo(expected), string.Join("\n", reasons));
            Assert.That((_sim.CountOf(_sim.Stash, "iron_sword"), _sim.CountOf(_sim.Stash, "weapon_scroll"), _sim.CountOf(_sim.Stash, "heal_potion")), Is.EqualTo((1, 1, 5)));
            _sim.Tick();
            Assert.That(_sim.RejectionReasons(), Is.Empty, "nothing is left waiting");
        }

        private void Dismiss()
        {
            _sim.Queue(new DismissCharacterRequest { Character = _gone });
            _sim.Tick();
        }

        private void AssertGone(params string[] reasons)
        {
            Assert.That(_sim.RejectionReasons(), Is.EqualTo(reasons));
            Assert.That((Entities.Exists(_first), Entities.Exists(_gone)), Is.EqualTo((true, false)));
        }

        private void AssertStays()
        {
            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.DismissAway }));
            Assert.That(Entities.Exists(_gone), Is.True);
        }

        private void AssertMembers(Entity group, params Entity[] members)
        {
            Assert.That(Entities.GetBuffer<GroupMemberEntry>(group, true).AsNativeArray().ToArray().Select(entry => entry.Character), Is.EqualTo(members));
        }
    }
}
