using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Roster
{
    /// <summary>
    /// A character in the hub joins a group that is out in a location: it arrives as a rejoined member does, and what happens
    /// when the join meets another command of its tick. The groups go to the arena, whose entry is (1.5, 1.5) and which has
    /// no enemies.
    /// </summary>
    public sealed class JoinInLocationTests
    {
        private const string Arena = PassageContent.Arena;
        private const string Cellar = PassageContent.Cellar;
        private static readonly float2 Entry = new float2(1.5f, 1.5f);
        private static readonly float2 Far = new float2(8.5f, 8.5f);

        private readonly PassageContent _passages = new PassageContent();

        private SimTestWorld _sim = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(_passages.Create(), ticks: 1);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void Join_ArrivesAtEntry_Whole_Last_OnItsWay([Values] bool isFromGroup)
        {
            var (leader, joining, left) = (Hire("leader"), Hire("joining"), Hire("left"));
            var from = isFromGroup ? _sim.CreateGroup(joining, left) : Entity.Null;
            var group = SendOut(leader);

            _sim.MoveMember(joining, group);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            AssertMembers(group, leader, joining);
            AssertArrived(joining);
            Assert.That(math.distance(_sim.LocalPosition(joining), Entry), Is.LessThan(0.3f));
            Assert.That(_sim.EntityManager.GetComponentData<HomePosition>(joining).Value, Is.EqualTo(_sim.ToWorld(Arena, Entry)));
            Assert.That(_sim.EntityManager.HealthOf(joining), Is.EqualTo(100));
            Assert.That(_sim.EntityManager.GetComponentData<Mana>(joining).Current, Is.EqualTo(_sim.EntityManager.GetComponentData<FinalStats>(joining).Value.MaxMana));
            if (isFromGroup)
            {
                AssertMembers(from, left);
            }
        }

        [Test]
        public void Join_LastOfItsGroup_GroupGone_HubViewKept()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var from = _sim.CreateGroup(joining);
            var group = SendOut(leader);
            _sim.Observe(from);

            _sim.MoveMember(joining, group);

            Assert.That(_sim.EntityManager.Exists(from), Is.False);
            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
            AssertMembers(group, leader, joining);
        }

        /// <summary>It is put first at once, and still the other one leads until it is there.</summary>
        [Test]
        public void Join_WalksToTheGroup_LeadsOnlyThere()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var group = SendOut(leader);
            _sim.MoveMember(joining, group);

            _sim.Reorder(group, joining, leader);

            Assert.That(IsRejoining(joining), Is.True, "precondition: on its way");
            Assert.That(IsWalking(leader), Is.False, "leads and stands");
            Assert.That(IsWalking(joining), Is.True);
            Assert.That(_sim.EntityManager.GetComponentData<MoveIntent>(joining).TargetPosition, Is.EqualTo(_sim.ToWorld(Arena, _sim.LocalPosition(leader))));
            for (int i = 0; i < 200 && IsRejoining(joining); i++)
            {
                _sim.Tick();
            }

            Assert.That(IsRejoining(joining), Is.False, "there");
            _sim.Teleport(leader, Entry);
            _sim.Tick();
            Assert.That(IsWalking(joining), Is.False, "leads");
            Assert.That(IsWalking(leader), Is.True);
        }

        [Test]
        public void Join_NobodyAlive_LeadsAtOnce()
        {
            var (dead, joining) = (Hire("dead"), Hire("joining"));
            var group = SendOut(dead);
            Kill(dead);

            _sim.MoveMember(joining, group);

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            AssertMembers(group, dead, joining);
            Assert.That(IsInLocation(joining), Is.True);
            Assert.That(IsRejoining(joining), Is.False);
            _sim.AssertNoBodyLeaks();
        }

        /// <summary>As after a Rejoin (Yura, 2026-12-25): manual control walks nowhere by itself.</summary>
        [Test]
        public void Join_Manual_StandsAtTheEntry_TakesOrders()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var group = SendOut(leader);
            _sim.SetControlMode(joining, ControlMode.Manual);

            _sim.MoveMember(joining, group);
            _sim.Tick(5);

            Assert.That(IsRejoining(joining), Is.True);
            Assert.That(IsWalking(joining), Is.False);
            _sim.Observe(group);
            _sim.OrderManualFollow(joining, leader);
            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(IsWalking(joining), Is.True);
        }

        [Test]
        public void Join_HubClosed_Refused()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var group = SendOut(leader);
            _sim.CloseLocation(PassageContent.Hub);

            _sim.MoveMember(joining, group);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.HubClosed }));
            AssertMembers(group, leader);
            Assert.That(IsInLocation(joining), Is.False);
        }

        [Test]
        public void TwoJoinOneTick_SpotsApart_InHireOrder([Values] bool reversed)
        {
            var (leader, a, b) = (Hire("leader"), Hire("a"), Hire("b"));
            var group = SendOut(leader);
            _sim.DisableDecisions();

            QueueInOrder(reversed, () => QueueMove(a, group), () => QueueMove(b, group));
            _sim.Tick();

            AssertMembers(group, leader, a, b);
            Assert.That(math.distance(_sim.LocalPosition(a), Entry), Is.LessThan(0.01f));
            Assert.That(math.distance(_sim.LocalPosition(a), _sim.LocalPosition(b)), Is.GreaterThan(0.6f), "they don't overlap");
        }

        /// <summary>A drag moves one character, so those who join one after another take the same spot; physics pushes them apart with nobody ordering them to move.</summary>
        [Test]
        public void TwoManualJoinOneAfterAnother_StandApart()
        {
            var (leader, a, b) = (Hire("leader"), Hire("a"), Hire("b"));
            var group = SendOut(leader);
            _sim.SetControlMode(a, ControlMode.Manual);
            _sim.SetControlMode(b, ControlMode.Manual);

            _sim.MoveMember(a, group);
            _sim.MoveMember(b, group);

            float bodies = _sim.EntityManager.GetComponentData<BodyRadius>(a).Value + _sim.EntityManager.GetComponentData<BodyRadius>(b).Value;
            Assert.That(math.distance(_sim.LocalPosition(a), _sim.LocalPosition(b)), Is.LessThan(bodies), "precondition: inside each other");
            _sim.Tick(20);
            Assert.That(math.distance(_sim.LocalPosition(a), _sim.LocalPosition(b)), Is.GreaterThanOrEqualTo(bodies - 0.02f), "they stand apart");
        }

        [Test]
        public void TwoJoinOneTick_DifferentGroups_EachInItsLocation()
        {
            var (first, second, a, b) = (Hire("first"), Hire("second"), Hire("a"), Hire("b"));
            var arena = SendOut(first);
            var cellar = _sim.CreateGroup(second);
            _sim.SendGroup(cellar, Cellar);

            QueueMove(a, arena);
            QueueMove(b, cellar);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That((LocationIndexOf(a), LocationIndexOf(b)), Is.EqualTo((LocationIndexOf(first), LocationIndexOf(second))));
        }

        /// <summary>From the pool each one counts; from another group nobody is added.</summary>
        [Test]
        public void TwoJoinOneTick_SecondPastTheLimit_Refused()
        {
            var (leader, a, b, grouped) = (Hire("leader"), Hire("a"), Hire("b"), Hire("grouped"));
            var group = SendOut(leader);
            _sim.CreateGroup(grouped);
            _sim.ActiveCharacterLimit = 3;

            QueueMove(a, group);
            QueueMove(b, group);
            QueueMove(grouped, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { "Too many active characters." }));
            AssertMembers(group, leader, a, grouped);
            Assert.That(IsInLocation(b), Is.False);
        }

        /// <summary>The older group is first by content; the other move finds the character moved.</summary>
        [Test]
        public void JoinAndMoveOfOneCharacterOneTick_FirstByContentWins([Values] bool reversed)
        {
            var (leader, other, joining) = (Hire("leader"), Hire("other"), Hire("joining"));
            var group = SendOut(leader);
            var hubGroup = _sim.CreateGroup(other);

            QueueInOrder(reversed, () => QueueMove(joining, group), () => QueueMove(joining, hubGroup));
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { "The character already moved." }));
            AssertMembers(group, leader, joining);
            AssertMembers(hubGroup, other);
        }

        [Test]
        public void JoinAndRecallOneTick_ComesBackWithTheGroup()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var group = SendOut(leader);

            _sim.Queue(new RecallGroupRequest { Group = group });
            QueueMove(joining, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            AssertMembers(group, leader, joining);
            Assert.That(new[] { leader, joining }.Select(IsInLocation), Has.All.False);
            Assert.That(IsRejoining(joining), Is.False);
            _sim.SendGroup(group, Arena);
            Assert.That(IsInLocation(joining), Is.True, "and goes out again");
        }

        [Test]
        public void JoinAndPassageOneTick_GoesThroughWithTheGroup()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var group = SendOut(leader);

            _sim.Queue(new UsePassageRequest { Group = group, Passage = _passages.Find(_sim, Cellar) });
            QueueMove(joining, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(_sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(_sim.GetLocation(Cellar)));
            Assert.That(LocationIndexOf(joining), Is.EqualTo(LocationIndexOf(leader)));
            Assert.That(math.distance(_sim.LocalPosition(joining), _sim.LocalPosition(leader)), Is.GreaterThan(0.6f), "one formation");
        }

        /// <summary>A passage needs somebody alive: the one who joins is, and the dead go along.</summary>
        [Test]
        public void JoinAndPassageOfAWipedGroupOneTick_GoesThrough_BodyToo()
        {
            var (dead, joining) = (Hire("dead"), Hire("joining"));
            var group = SendOut(dead);
            Kill(dead);

            _sim.Queue(new UsePassageRequest { Group = group, Passage = _passages.Find(_sim, Cellar) });
            QueueMove(joining, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(_sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(_sim.GetLocation(Cellar)));
            int cellar = _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(Cellar)).Index;
            Assert.That(LocationIndexOf(joining), Is.EqualTo(cellar));
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "still dead");
            Assert.That(LocationIndexOf(_sim.EntityManager.GetComponentData<Fallen>(dead).Body), Is.EqualTo(cellar), "its body");
            _sim.AssertNoBodyLeaks();
        }

        [Test]
        public void JoinAndRejoinOneTick_BothOnTheirWay()
        {
            var (leader, dead, joining) = (Hire("leader"), Hire("dead"), Hire("joining"));
            var group = SendOut(leader, dead);
            _sim.Teleport(leader, Far);
            Kill(dead);

            _sim.Queue(new RejoinGroupRequest { Group = group });
            QueueMove(joining, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            AssertMembers(group, leader, dead, joining);
            AssertArrived(dead);
            AssertArrived(joining);
            _sim.AssertNoBodyLeaks();
        }

        [Test]
        public void JoinAndSendOfItsOldGroupOneTick_TheRestGoes()
        {
            var (leader, joining, left) = (Hire("leader"), Hire("joining"), Hire("left"));
            var from = _sim.CreateGroup(joining, left);
            var group = SendOut(leader);

            _sim.Queue(new SendGroupRequest { Group = from, LocationId = new ContentId(Cellar) });
            QueueMove(joining, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.Empty);
            Assert.That(LocationIndexOf(joining), Is.EqualTo(LocationIndexOf(leader)));
            Assert.That(LocationIndexOf(left), Is.Not.EqualTo(LocationIndexOf(leader)));
        }

        [Test]
        public void JoinAndSendOfTheGroupItEmptiedOneTick_SendRefused()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var from = _sim.CreateGroup(joining);
            var group = SendOut(leader);

            _sim.Queue(new SendGroupRequest { Group = from, LocationId = new ContentId(Cellar) });
            QueueMove(joining, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { "Group does not exist." }));
            AssertMembers(group, leader, joining);
            AssertArrived(joining);
        }

        [Test]
        public void JoinAndDisbandOneTick_DisbandRefused()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var group = SendOut(leader);

            _sim.Queue(new DisbandGroupRequest { Group = group });
            QueueMove(joining, group);
            _sim.Tick();

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { "Recall the group before disbanding it." }));
            AssertMembers(group, leader, joining);
            AssertArrived(joining);
        }

        /// <summary>Its own commands come after it arrived: an order is taken, and the stash is out of its reach.</summary>
        [Test]
        public void JoinAndOwnCommandsOneTick_HandledInTheLocation()
        {
            var (leader, joining) = (Hire("leader"), Hire("joining"));
            var group = SendOut(leader);
            _sim.Observe(group);
            _sim.SetControlMode(joining, ControlMode.Manual);
            _sim.Put(_sim.InventoryOf(_sim.Stash), 0, "rat_tail", 3);
            var place = _sim.ToWorld(Arena, new float2(4.5f, 1.5f));

            _sim.Queue(new ManualMoveRequest { Character = joining, Position = place });
            QueueMove(joining, group);
            _sim.MoveItem(_sim.InventoryOf(_sim.Stash), 0, _sim.InventoryOf(joining), 0);

            Assert.That(_sim.RejectionReasons(), Is.EqualTo(new[] { ItemRefusals.NotHere }), "the stash's item alone");
            Assert.That(_sim.SeenStack(_sim.InventoryOf(joining), 0).IsEmpty, Is.True);
            Assert.That(IsWalking(joining), Is.True);
            Assert.That(_sim.EntityManager.GetComponentData<MoveIntent>(joining).TargetPosition, Is.EqualTo(place));
        }

        [Test]
        public void SameRequests_SameState_InAnyOrder()
        {
            Assert.That(HashAfterJoins(reversed: true), Is.EqualTo(HashAfterJoins(reversed: false)));
        }

        private ulong HashAfterJoins(bool reversed)
        {
            using var sim = new SimTestWorld(_passages.Create(), seed: 5, ticks: 1);
            var (leader, a, b) = (sim.Hire("leader", "warrior"), sim.Hire("a", "warrior"), sim.Hire("b", "warrior"));
            var group = sim.CreateGroup(leader);
            sim.SendGroup(group, Arena);
            QueueInOrder(
                reversed,
                () => sim.Queue(new MoveMemberRequest { Character = a, ToGroup = group }),
                () => sim.Queue(new MoveMemberRequest { Character = b, ToGroup = group }),
                () => sim.Queue(new UsePassageRequest { Group = group, Passage = _passages.Find(sim, Cellar) }));
            sim.Tick(50);
            return new SimStateHasher().Hash(sim);
        }

        private Entity Hire(string name)
        {
            return _sim.Hire(name, "warrior");
        }

        /// <summary>A group of these out in the arena, its first member far from the entry.</summary>
        private Entity SendOut(params Entity[] members)
        {
            var group = _sim.CreateGroup(members);
            _sim.SendGroup(group, Arena);
            _sim.Teleport(members[0], Far);
            return group;
        }

        private void Kill(Entity character)
        {
            _sim.RequestDamage(character, 100000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.True, "precondition: dead");
        }

        private void QueueMove(Entity character, Entity group)
        {
            _sim.Queue(new MoveMemberRequest { Character = character, ToGroup = group });
        }

        private void QueueInOrder(bool reversed, params Action[] requests)
        {
            foreach (var request in reversed ? requests.Reverse() : requests)
            {
                request();
            }
        }

        private void AssertMembers(Entity group, params Entity[] expected)
        {
            var members = _sim.EntityManager.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray().Select(member => member.Character);
            Assert.That(members, Is.EqualTo(expected));
            Assert.That(expected.Select(member => _sim.EntityManager.GetComponentData<GroupMember>(member).Group), Is.All.EqualTo(group));
        }

        private void AssertArrived(Entity character)
        {
            Assert.That(IsInLocation(character), Is.True);
            Assert.That(IsRejoining(character), Is.True, "on its way to its group");
        }

        private bool IsInLocation(Entity character)
        {
            return _sim.EntityManager.HasComponent<LocalTransform>(character);
        }

        private bool IsRejoining(Entity character)
        {
            return _sim.EntityManager.IsComponentEnabled<Rejoining>(character);
        }

        private bool IsWalking(Entity character)
        {
            return _sim.EntityManager.IsComponentEnabled<MoveIntent>(character);
        }

        private int LocationIndexOf(Entity unit)
        {
            return _sim.EntityManager.GetSharedComponent<LocationId>(unit).Index;
        }
    }
}
