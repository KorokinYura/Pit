using System;
using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Roster
{
    /// <summary>
    /// Who is in a group, in which order, its first mode and its name: MoveMemberSystem, ReorderGroupSystem,
    /// RenameGroupSystem and what CreateGroupSystem takes from its request.
    /// </summary>
    public sealed class GroupMembershipTests
    {
        private const string AlreadyMoved = "The character already moved.";
        private const string NoGroup = "Group does not exist.";
        private const string NotInHub = "Only in the hub.";
        private const string Reentering = "The group is going back to its location.";
        private const string TooMany = "Too many active characters.";

        private SimTestWorld _sim = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(ticks: 1);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void Move_PoolToHubGroup_AppendedLast()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(c, b);

            _sim.MoveMember(a, group);

            AssertMembers(group, c, b, a);
            Assert.That(Reasons(), Is.Empty);
        }

        [Test]
        public void Move_HubGroupToPool_OthersKeepOrder()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(c, a, b);

            _sim.MoveMember(a, Entity.Null);

            AssertMembers(group, c, b);
            AssertInPool(a);
            Assert.That(Reasons(), Is.Empty);
        }

        [Test]
        public void Move_HubGroupToHubGroup()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var from = _sim.CreateGroup(a, b);
            var to = _sim.CreateGroup(c);

            _sim.MoveMember(a, to);

            AssertMembers(from, b);
            AssertMembers(to, c, a);
            Assert.That(Reasons(), Is.Empty);
        }

        [Test]
        public void Move_FromGroupInLocation_Refused()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var from = _sim.CreateGroup(a, b);
            var to = _sim.CreateGroup(c);
            _sim.SendGroup(from, "arena");

            _sim.Queue(Move(a, to));
            _sim.Queue(Move(b, Entity.Null));
            _sim.Tick();

            Assert.That(Reasons(), Is.EqualTo(new[] { NotInHub, NotInHub }));
            AssertMembers(from, a, b);
            AssertMembers(to, c);
        }

        [Test]
        public void Move_IntoGroupInLocation_Refused()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var group = _sim.CreateGroup(a);
            _sim.SendGroup(group, "arena");

            _sim.MoveMember(b, group);

            Assert.That(Reasons(), Is.EqualTo(new[] { NotInHub }));
            AssertMembers(group, a);
            AssertInPool(b);
        }

        /// <summary>A dead character is in the hub only in the tick a loaded group's send back is handled, after the moves.</summary>
        [Test]
        public void Move_Fallen_Refused()
        {
            using var sim = LoadWithDeadMember();
            sim.DisableDecisions();
            var dead = sim.FindCharacter("a");
            var group = sim.EntityManager.GetComponentData<GroupMember>(dead).Group;
            sim.Tick();
            Assert.That(sim.EntityManager.HasComponent<ReenterLocation>(group), Is.False, "precondition: the send is requested");
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "precondition: still in the hub");

            sim.MoveMember(dead, Entity.Null);

            Assert.That(Reasons(sim), Is.EqualTo(new[] { "A dead character can't change groups." }));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(dead).Group, Is.EqualTo(group));
            Assert.That(sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(2));
        }

        [Test]
        public void Move_IntoOwnGroup_Refused()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(a, b);

            _sim.Queue(Move(a, group));
            _sim.Queue(Move(c, Entity.Null));
            _sim.Tick();

            Assert.That(Reasons(), Is.EqualTo(new[] { "Already in that group.", "Already in that group." }));
            AssertMembers(group, a, b);
            AssertInPool(c);
        }

        [Test]
        public void Move_PoolToGroup_PastLimit_Refused()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            _sim.ActiveCharacterLimit = 2;
            var group = _sim.CreateGroup(a);

            _sim.Queue(Move(b, group));
            _sim.Queue(Move(c, group));
            _sim.Tick();

            Assert.That(Reasons(), Is.EqualTo(new[] { TooMany }), "the count runs through the tick");
            AssertMembers(group, a, b);
            AssertInPool(c);
        }

        [Test]
        public void Move_GroupToGroup_AtLimit_Allowed()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            _sim.ActiveCharacterLimit = 3;
            var from = _sim.CreateGroup(a, b);
            var to = _sim.CreateGroup(c);

            _sim.MoveMember(a, to);

            Assert.That(Reasons(), Is.Empty);
            AssertMembers(from, b);
            AssertMembers(to, c, a);
        }

        [Test]
        public void Move_LastMember_RemovesGroup([Values(false, true)] bool toPool)
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var from = _sim.CreateGroup(a);
            var to = _sim.CreateGroup(b);

            _sim.MoveMember(a, toPool ? Entity.Null : to);

            Assert.That(Reasons(), Is.Empty);
            Assert.That(_sim.EntityManager.Exists(from), Is.False);
            AssertMembers(to, toPool ? new[] { b } : new[] { b, a });
            Assert.That(GroupOf(a), Is.EqualTo(toPool ? Entity.Null : to));
        }

        [Test]
        public void Move_LastMemberOfWatchedHubGroup_HubViewKept()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var from = _sim.CreateGroup(a);
            var to = _sim.CreateGroup(b);
            _sim.Observe(from);

            _sim.MoveMember(a, to);

            Assert.That(_sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
            Assert.That(Reasons(), Is.Empty);
        }

        [Test]
        public void Move_IntoGroupEmptiedSameTick_Refused()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var first = _sim.CreateGroup(a);
            var second = _sim.CreateGroup(b);

            _sim.Queue(Move(b, first));
            _sim.Queue(Move(a, second));
            _sim.Tick();

            Assert.That(Reasons(), Is.EqualTo(new[] { NoGroup }), "a, hired first, emptied the first group");
            Assert.That(_sim.EntityManager.Exists(first), Is.False);
            AssertMembers(second, b, a);
        }

        [Test]
        public void Move_TwiceSameTick_FirstValidByIdOrderWins([Values(false, true)] bool reversed)
        {
            var (a, b, c, d) = (Hire("a"), Hire("b"), Hire("c"), Hire("d"));
            var away = _sim.CreateGroup(b);
            var first = _sim.CreateGroup(c);
            var second = _sim.CreateGroup(d);
            _sim.SendGroup(away, "arena");

            QueueInOrder(reversed, Move(a, away), Move(a, first), Move(a, second));
            _sim.Tick();

            AssertMembers(first, c, a);
            AssertMembers(second, d);
            Assert.That(Reasons(), Is.EqualTo(new[] { NotInHub, AlreadyMoved }), "the refused first request blocks nothing");

            QueueInOrder(reversed, Move(a, second), Move(a, Entity.Null));
            _sim.Tick();

            AssertInPool(a);
            Assert.That(Reasons(), Is.EqualTo(new[] { AlreadyMoved }), "the pool comes before any group");
        }

        [Test]
        public void Move_ToPoolFreesLimit_ForLaterMoveSameTick([Values(false, true)] bool reversed)
        {
            var (early, a, b, late) = (Hire("early"), Hire("a"), Hire("b"), Hire("late"));
            _sim.ActiveCharacterLimit = 2;
            var group = _sim.CreateGroup(a, b);

            QueueInOrder(reversed, Move(early, group), Move(a, Entity.Null), Move(late, group));
            _sim.Tick();

            Assert.That(Reasons(), Is.EqualTo(new[] { TooMany }), "early comes before a in the content order, late after it");
            AssertMembers(group, b, late);
            AssertInPool(early);
            AssertInPool(a);
        }

        [Test]
        public void Move_IntoOrOutOfReenteringGroup_Refused()
        {
            using var sim = LoadWithDeadMember();
            sim.DisableDecisions();
            var (dead, living, pooled) = (sim.FindCharacter("a"), sim.FindCharacter("b"), sim.FindCharacter("c"));
            var group = sim.EntityManager.GetComponentData<GroupMember>(dead).Group;
            Assert.That(sim.EntityManager.HasComponent<ReenterLocation>(group), Is.True, "precondition");

            sim.Queue(Move(living, Entity.Null));
            sim.Queue(Move(pooled, group));
            sim.Tick();

            Assert.That(Reasons(sim), Is.EqualTo(new[] { Reentering, Reentering }));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(living).Group, Is.EqualTo(group));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(pooled).Group, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Move_WithRecallSameTick_Refused()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var group = _sim.CreateGroup(a, b);
            _sim.SendGroup(group, "arena");

            _sim.Queue(new RecallGroupRequest { Group = group });
            _sim.Queue(Move(a, Entity.Null));
            _sim.Tick();

            Assert.That(Reasons(), Is.EqualTo(new[] { NotInHub }), "recalls run after moves");
            AssertMembers(group, a, b);
            Assert.That(_sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "recalled");
        }

        [Test]
        public void Create_ThenMoveSameCharacterSameTick()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var existing = _sim.CreateGroup(a);

            QueueCreate(GroupTargetMode.Defend, string.Empty, b, c);
            _sim.Queue(Move(b, existing));
            _sim.Tick();

            Assert.That(Reasons(), Is.Empty);
            AssertMembers(existing, a, b);
            AssertMembers(GroupOf(c), c);
        }

        [Test]
        public void Move_MissingCharacterOrGroup_Refused()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var gone = _sim.CreateGroup(b);
            _sim.Disband(gone);

            _sim.MoveMember(_sim.Stash, Entity.Null);
            Assert.That(Reasons(), Is.EqualTo(new[] { "Character does not exist." }));

            _sim.MoveMember(a, gone);
            Assert.That(Reasons(), Is.EqualTo(new[] { NoGroup }));

            _sim.MoveMember(a, b);
            Assert.That(Reasons(), Is.EqualTo(new[] { NoGroup }), "a character is no group");
            AssertInPool(a);
        }

        [Test]
        public void Move_ThenSendSameTick_SendsNewMembers()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(a, b);

            _sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId("arena") });
            _sim.Queue(Move(b, Entity.Null));
            _sim.Queue(Move(c, group));
            _sim.Tick();

            Assert.That(Reasons(), Is.Empty);
            AssertMembers(group, a, c);
            Assert.That(new[] { a, b, c }.Select(IsInLocation), Is.EqualTo(new[] { true, false, true }));
        }

        [Test]
        public void Reorder_InHub_Applies()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(a, b, c);

            _sim.Reorder(group, c, a, b);

            AssertMembers(group, c, a, b);
            Assert.That(Reasons(), Is.Empty);
        }

        [Test]
        public void Reorder_InLocation_ChangesLeaderAtOnce()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var group = _sim.CreateGroup(a, b);
            _sim.SendGroup(group, "arena");
            _sim.Teleport(a, new float2(8.5f, 8.5f));
            _sim.Teleport(b, new float2(1.5f, 1.5f));
            _sim.Tick();
            Assert.That(IsWalking(a), Is.False, "precondition: a leads and stands");
            var leader = Position(b);

            _sim.Reorder(group, b, a);

            Assert.That(IsWalking(b), Is.False, "b leads and stands");
            Assert.That(MoveTarget(a), Is.EqualTo(leader), "a walks to b");
        }

        [Test]
        public void Reorder_KeepsDeadMembers()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var group = _sim.CreateGroup(a, b);
            _sim.SendGroup(group, "arena");
            _sim.RequestDamage(a, 100000);
            _sim.Tick();

            _sim.Reorder(group, b, a);

            AssertMembers(group, b, a);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(a), Is.True);
            _sim.AssertNoBodyLeaks();
        }

        [Test]
        public void Reorder_NotExactlyMembers_Refused()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(a, b);

            foreach (var listed in new[] { new[] { b }, new[] { b, a, c }, new[] { b, b }, new[] { b, c }, new Entity[0] })
            {
                _sim.Reorder(group, listed);

                Assert.That(Reasons(), Is.EqualTo(new[] { "The group changed." }));
                AssertMembers(group, a, b);
            }

            _sim.Reorder(_sim.Stash, a, b);
            Assert.That(Reasons(), Is.EqualTo(new[] { NoGroup }));
        }

        [Test]
        public void Reorder_TwiceSameTick_SecondByContentOrderRefused([Values(false, true)] bool reversed)
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(a, b, c);
            // The stale list sorts first (a alone) and, refused, blocks nothing; [b, c, a] comes before [c, b, a].
            var orders = new[] { new[] { a }, new[] { b, c, a }, new[] { c, b, a } };

            foreach (var order in reversed ? orders.Reverse() : orders)
            {
                _sim.QueueReorder(group, order);
            }

            _sim.Tick();

            AssertMembers(group, b, c, a);
            Assert.That(Reasons(), Is.EqualTo(new[] { "The group changed.", "The group was already reordered." }));
        }

        [Test]
        public void Reorder_ReturningMemberFirst_LeadsOnlyWhenBack()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(b, c, a);
            _sim.SendGroup(group, "arena");
            _sim.Teleport(b, new float2(8.5f, 8.5f));
            _sim.Teleport(c, new float2(7.5f, 8.5f));
            _sim.RequestDamage(a, 100000);
            _sim.Tick();
            _sim.Rejoin(group);
            var leader = Position(b);

            _sim.Reorder(group, a, b, c);

            AssertMembers(group, a, b, c);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Rejoining>(a), Is.True, "precondition: a is on its way");
            Assert.That(IsWalking(b), Is.False, "b still leads");
            Assert.That(MoveTarget(a), Is.EqualTo(leader), "a walks to b");

            for (int i = 0; i < 200 && _sim.EntityManager.IsComponentEnabled<Rejoining>(a); i++)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.IsComponentEnabled<Rejoining>(a), Is.False, "a is back");
            _sim.Teleport(c, new float2(1.5f, 1.5f));
            leader = Position(a);
            _sim.Tick();
            Assert.That(IsWalking(a), Is.False, "a leads");
            Assert.That(MoveTarget(c), Is.EqualTo(leader), "c walks to a");
        }

        [Test]
        public void Reorder_AfterMoveSameTick_StaleListRefused()
        {
            var (a, b, c) = (Hire("a"), Hire("b"), Hire("c"));
            var group = _sim.CreateGroup(a, b);

            _sim.QueueReorder(group, b, a);
            _sim.Queue(Move(c, group));
            _sim.Tick();

            AssertMembers(group, a, b, c);
            Assert.That(Reasons(), Is.EqualTo(new[] { "The group changed." }));
        }

        [Test]
        public void Create_WithMode_SetsTactics()
        {
            var a = Hire("a");

            QueueCreate(GroupTargetMode.Spread, string.Empty, a);
            _sim.Tick();

            Assert.That(_sim.EntityManager.GetComponentData<GroupTactics>(GroupOf(a)).Mode, Is.EqualTo(GroupTargetMode.Spread));
        }

        [Test]
        public void Create_UnknownMode_Refused()
        {
            var a = Hire("a");

            QueueCreate((GroupTargetMode)7, string.Empty, a);
            _sim.Tick();

            Assert.That(Reasons(), Is.EqualTo(new[] { "Unknown target mode." }));
            AssertInPool(a);
            Assert.That(_sim.CountEntitiesWith<Group>(), Is.Zero);
        }

        [Test]
        public void Create_SameMembersDifferentModes_ByContent([Values(false, true)] bool reversed)
        {
            var a = Hire("a");
            var modes = new[] { GroupTargetMode.Focus, GroupTargetMode.Spread };

            foreach (var mode in reversed ? modes.Reverse() : modes)
            {
                QueueCreate(mode, string.Empty, a);
            }

            _sim.Tick();

            Assert.That(_sim.EntityManager.GetComponentData<GroupTactics>(GroupOf(a)).Mode, Is.EqualTo(GroupTargetMode.Focus), "the smaller mode first");
            Assert.That(Reasons(), Is.EqualTo(new[] { "Character is already in a group." }));
        }

        [Test]
        public void Create_SameMembersDifferentNames_ByContent([Values(false, true)] bool reversed)
        {
            var a = Hire("a");
            var names = new[] { "Bears", "Wolves" };

            foreach (string name in reversed ? names.Reverse() : names)
            {
                QueueCreate(GroupTargetMode.Defend, name, a);
            }

            _sim.Tick();

            Assert.That(NameOf(GroupOf(a)), Is.EqualTo("Bears"));
        }

        [Test]
        public void Create_EmptyName_LowestFreeDefault()
        {
            var (a, b, c, d) = (Hire("a"), Hire("b"), Hire("c"), Hire("d"));
            _sim.CreateGroup(a);
            var second = _sim.CreateGroup(b);
            var third = _sim.CreateGroup(c);
            Assert.That(NameOf(third), Is.EqualTo("Group 3"), "precondition");
            _sim.Disband(second);

            var group = _sim.CreateGroup(d);

            Assert.That(NameOf(group), Is.EqualTo("Group 2"));
        }

        [Test]
        public void Create_TwoSameTick_DistinctDefaults()
        {
            var (a, b) = (Hire("a"), Hire("b"));

            QueueCreate(GroupTargetMode.Defend, string.Empty, b);
            QueueCreate(GroupTargetMode.Defend, string.Empty, a);
            _sim.Tick();

            Assert.That((NameOf(GroupOf(a)), NameOf(GroupOf(b))), Is.EqualTo(("Group 1", "Group 2")));
        }

        [TestCase("  Wolf pack ", "Wolf pack")]
        [TestCase("   ", "Group 1")]
        public void Create_Name_Trimmed(string requested, string expected)
        {
            var a = Hire("a");

            QueueCreate(GroupTargetMode.Defend, requested, a);
            _sim.Tick();

            Assert.That(NameOf(GroupOf(a)), Is.EqualTo(expected));
        }

        [Test]
        public void Rename_Anywhere_Applies()
        {
            var (a, b) = (Hire("a"), Hire("b"));
            var hub = _sim.CreateGroup(a);
            var field = _sim.CreateGroup(b);
            _sim.SendGroup(field, "field");

            _sim.Rename(hub, " Wolves ");
            _sim.Rename(field, "Wolves");

            Assert.That((NameOf(hub), NameOf(field)), Is.EqualTo(("Wolves", "Wolves")), "trimmed, and not unique");
            Assert.That(Reasons(), Is.Empty);
        }

        [TestCase("")]
        [TestCase("   ")]
        public void Rename_Blank_Refused(string name)
        {
            var group = _sim.CreateGroup(Hire("a"));

            _sim.Rename(group, name);

            Assert.That(Reasons(), Is.EqualTo(new[] { "A group needs a name." }));
            Assert.That(NameOf(group), Is.EqualTo("Group 1"));
        }

        [Test]
        public void Rename_TwiceSameTick_FirstByContentWins([Values(false, true)] bool reversed)
        {
            var group = _sim.CreateGroup(Hire("a"));

            foreach (string name in reversed ? new[] { "Wolves", "Bears", "" } : new[] { "", "Bears", "Wolves" })
            {
                _sim.Queue(new RenameGroupRequest { Group = group, Name = name });
            }

            _sim.Tick();

            Assert.That(NameOf(group), Is.EqualTo("Bears"));
            Assert.That(Reasons(), Is.EqualTo(new[] { "A group needs a name.", "The group was already renamed." }));
        }

        [Test]
        public void Rename_MissingGroup_Refused()
        {
            var a = Hire("a");
            var group = _sim.CreateGroup(a);
            _sim.Disband(group);

            _sim.Rename(group, "Wolves");

            Assert.That(Reasons(), Is.EqualTo(new[] { NoGroup }));
        }

        /// <summary>The same requests give the same state, in whichever order the player's requests were made.</summary>
        [Test]
        public void SameSeed_SameResult_WithMovesAndReorders()
        {
            Assert.That(HashAfterMoves(reversed: false), Is.EqualTo(HashAfterMoves(reversed: false)));
            Assert.That(HashAfterMoves(reversed: true), Is.EqualTo(HashAfterMoves(reversed: false)), "another order of requests");
        }

        private ulong HashAfterMoves(bool reversed)
        {
            using var sim = new SimTestWorld(seed: 5, ticks: 1);
            var (a, b, c, d) = (sim.Hire("a", "warrior"), sim.Hire("b", "warrior"), sim.Hire("c", "warrior"), sim.Hire("d", "warrior"));
            var first = sim.CreateGroup(a, b);
            var second = sim.CreateGroup(c);
            var actions = new Action[]
            {
                () => sim.Queue(Move(a, second)),
                () => sim.Queue(Move(d, first)),
                () => sim.Queue(Move(d, second)),
                () => sim.QueueReorder(second, a, c),
                () => sim.QueueReorder(second, c, a),
                () => sim.Queue(new RenameGroupRequest { Group = second, Name = "Wolves" }),
                () => sim.Queue(new RenameGroupRequest { Group = second, Name = "Bears" }),
                () => sim.Queue(new SendGroupRequest { Group = second, LocationId = new ContentId("field") }),
            };
            foreach (var action in reversed ? actions.Reverse() : actions)
            {
                action();
            }

            sim.Tick();
            // Of two requests for one subject the one first by content is applied.
            AssertMembers(sim, first, b, d);
            AssertMembers(sim, second, a, c);
            Assert.That(sim.EntityManager.GetComponentData<GroupName>(second).Value.ToString(), Is.EqualTo("Bears"));
            sim.Reorder(second, c, a);
            AssertMembers(sim, second, c, a);
            sim.Tick(100);
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>A save of "a", dead, and "b" in the arena and "c" in the pool, loaded into a fresh world.</summary>
        private SimTestWorld LoadWithDeadMember()
        {
            _sim.CreateDeadMember();
            Hire("c");
            var save = new SaveWriter().Write(_sim.World);
            var loaded = new SimTestWorld(ticks: 1);
            try
            {
                new SaveLoader().Load(loaded.World, save);
            }
            catch
            {
                loaded.Dispose();
                throw;
            }

            return loaded;
        }

        private Entity Hire(string name)
        {
            return _sim.Hire(name, "warrior");
        }

        private MoveMemberRequest Move(Entity character, Entity toGroup)
        {
            return new MoveMemberRequest { Character = character, ToGroup = toGroup };
        }

        private void QueueInOrder(bool reversed, params MoveMemberRequest[] moves)
        {
            foreach (var move in reversed ? moves.Reverse() : moves)
            {
                _sim.Queue(move);
            }
        }

        private void QueueCreate(GroupTargetMode mode, string name, params Entity[] characters)
        {
            var request = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(request, new CreateGroupRequest { Mode = mode, Name = name });
            var members = _sim.EntityManager.AddBuffer<CreateGroupRequestMember>(request);
            foreach (var character in characters)
            {
                members.Add(new CreateGroupRequestMember { Character = character });
            }
        }

        /// <summary>The group's members are these, in this order, and each one names the group.</summary>
        private void AssertMembers(Entity group, params Entity[] expected)
        {
            AssertMembers(_sim, group, expected);
        }

        private void AssertMembers(SimTestWorld sim, Entity group, params Entity[] expected)
        {
            var members = sim.EntityManager.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray().Select(member => member.Character);
            Assert.That(members, Is.EqualTo(expected));
            Assert.That(expected.Select(member => sim.EntityManager.GetComponentData<GroupMember>(member).Group), Is.All.EqualTo(group));
        }

        private void AssertInPool(Entity character)
        {
            Assert.That(GroupOf(character), Is.EqualTo(Entity.Null));
        }

        private Entity GroupOf(Entity character)
        {
            return _sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private string NameOf(Entity group)
        {
            return _sim.EntityManager.GetComponentData<GroupName>(group).Value.ToString();
        }

        private bool IsInLocation(Entity character)
        {
            return _sim.EntityManager.HasComponent<LocalTransform>(character);
        }

        private bool IsWalking(Entity character)
        {
            return _sim.EntityManager.IsComponentEnabled<MoveIntent>(character);
        }

        private float2 MoveTarget(Entity character)
        {
            Assert.That(IsWalking(character), Is.True, "it walks");
            return _sim.EntityManager.GetComponentData<MoveIntent>(character).TargetPosition;
        }

        private float2 Position(Entity unit)
        {
            return _sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;
        }

        /// <summary>The refusals of the last tick, in the order they were made.</summary>
        private string[] Reasons(SimTestWorld? sim = null)
        {
            using var query = (sim ?? _sim).EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }
    }
}
