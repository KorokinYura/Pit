using NUnit.Framework;
using Pit.Commands;
using Pit.DevTools;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.DevTools
{
    public sealed class GroupDraftTests
    {
        private SimTestWorld _sim = null!;
        private DevToolsConfig _config = null!;
        private DebugSnapshotReader _reader = null!;
        private SimCommandSender _commands = null!;
        private GroupDraft _draft = null!;
        private Entity _a;
        private Entity _b;
        private Entity _c;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _config = ScriptableObject.CreateInstance<DevToolsConfig>();
            _config.RefreshPerSecond = 4;
            _config.RejectionCount = 10;
            _reader = new DebugSnapshotReader(_sim.World, new ContentKeys(_sim.World), _config);
            _commands = new SimCommandSender(new SimRequestWriter(_sim.World));
            _draft = new GroupDraft();
            _a = _sim.Hire("a", "warrior");
            _b = _sim.Hire("b", "warrior");
            _c = _sim.Hire("c", "warrior");
            _draft.Sync(_reader.Read());
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void Take_ReturnsTickedPoolCharactersInOrderAndClears()
        {
            _draft.Toggle(_c);
            _draft.Toggle(_a);
            _draft.Toggle(_b);
            _draft.Toggle(_b);
            Assert.That(_draft.Contains(_a), Is.True);
            Assert.That(_draft.Contains(_b), Is.False, "ticked twice is unticked");
            Assert.That(_draft.Count, Is.EqualTo(2));

            var taken = _draft.Take();

            Assert.That(taken, Is.EqualTo(new[] { _a, _c }));
            Assert.That(_draft.Count, Is.EqualTo(0));
            Assert.That(_draft.Contains(_a), Is.False);
            Assert.That(_draft.Take(), Is.Empty);
        }

        [Test]
        public void Sync_DropsCharactersThatLeftThePool()
        {
            _draft.Toggle(_a);
            _commands.CreateGroup(new[] { _a }, GroupTargetMode.Defend, string.Empty);
            _sim.Tick();

            _draft.Sync(_reader.Read());

            Assert.That(_draft.Contains(_a), Is.False);
            Assert.That(_draft.Take(), Is.Empty);
        }

        [Test]
        public void DraftedGroup_CanBeSent()
        {
            _draft.Toggle(_b);
            _draft.Toggle(_a);

            _commands.CreateGroup(_draft.Take(), GroupTargetMode.Defend, string.Empty);
            _sim.Tick();

            var group = _sim.EntityManager.GetComponentData<GroupMember>(_a).Group;
            Assert.That(group, Is.Not.EqualTo(Entity.Null));
            Assert.That(_sim.EntityManager.GetComponentData<GroupMember>(_b).Group, Is.EqualTo(group));
            Assert.That(_sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "in the hub");
            Assert.That(_sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(2));
        }
    }
}
