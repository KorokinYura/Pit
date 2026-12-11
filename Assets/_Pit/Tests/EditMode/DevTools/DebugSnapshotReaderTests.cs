using NUnit.Framework;
using Pit.DevTools;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.DevTools
{
    public sealed class DebugSnapshotReaderTests
    {
        private SimTestWorld _sim = null!;
        private DevToolsConfig _config = null!;
        private DebugSnapshotReader _reader = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _config = ScriptableObject.CreateInstance<DevToolsConfig>();
            _config.RefreshPerSecond = 4;
            _config.RejectionCount = 10;
            _reader = new DebugSnapshotReader(_sim.World, new ContentKeys(_sim.World), _config);
            _sim.Tick();
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void Read_GoldTickAndLimit()
        {
            _sim.Gold = 1234;
            _sim.ActiveCharacterLimit = 3;
            _sim.Tick();

            var snapshot = _reader.Read();

            Assert.That(snapshot.Tick, Is.EqualTo(_sim.CurrentTick));
            Assert.That(snapshot.Gold, Is.EqualTo(1234));
            Assert.That(snapshot.ActiveCharacterLimit, Is.EqualTo(3));
        }

        [Test]
        public void Read_CharacterInPool_PlaceAndNoHealth()
        {
            var a = _sim.Hire("a", "warrior");

            var characters = _reader.Read().Characters;

            Assert.That(characters.Count, Is.EqualTo(1));
            var row = characters[0];
            Assert.That(row.Entity, Is.EqualTo(a));
            Assert.That(row.Name, Is.EqualTo("a"));
            Assert.That(row.ClassKey, Is.EqualTo("warrior"));
            Assert.That(row.Level, Is.EqualTo(1));
            Assert.That(row.Xp, Is.EqualTo(0));
            Assert.That(row.XpToNext, Is.EqualTo(_sim.GetSingleton<LevelingRules>().CalculateXpToNextLevel(1)));
            Assert.That(row.Place, Is.EqualTo("pool"));
            Assert.That(row.Health, Is.EqualTo(0));
            Assert.That(row.MaxHealth, Is.EqualTo(0));
            Assert.That(row.Group, Is.EqualTo(Entity.Null));
            Assert.That(row.Mode, Is.EqualTo(ControlMode.Auto));
            Assert.That(row.Inventory, Is.Empty);
        }

        [Test]
        public void Read_CharacterInField_HealthPlaceAndInventory()
        {
            var a = _sim.Hire("a", "warrior");
            var group = _sim.CreateGroup(a);
            _sim.Give(a, "rat_tail", 3);
            _sim.SetItemLock(_sim.InventoryOf(a), 0, true);
            _sim.SendGroup(group, "field");

            var row = _reader.Read().Characters[0];

            Assert.That(row.Place, Is.EqualTo("field"));
            Assert.That(row.Group, Is.EqualTo(group));
            Assert.That(row.MaxHealth, Is.EqualTo(_sim.EntityManager.GetComponentData<FinalStats>(a).Value.MaxHp));
            Assert.That(row.MaxHealth, Is.GreaterThan(0));
            Assert.That(row.Health, Is.EqualTo(row.MaxHealth));
            Assert.That(row.Inventory, Is.EqualTo(new[] { "rat_tail ×3 (locked)" }));
        }

        [Test]
        public void Read_CharacterInHub_PlaceHub()
        {
            var a = _sim.Hire("a", "warrior");
            _sim.CreateGroup(a);

            var row = _reader.Read().Characters[0];

            Assert.That(row.Place, Is.EqualTo("hub"));
            Assert.That(row.MaxHealth, Is.EqualTo(0));
        }

        /// <summary>A dead member lies in its group's location: that is its place, and its group lists it as dead.</summary>
        [Test]
        public void Snapshot_DeadMember_PlaceIsLocation_SuffixDead()
        {
            var a = _sim.Hire("a", "warrior");
            var b = _sim.Hire("b", "warrior");
            var group = _sim.CreateGroup(a, b);
            _sim.SendGroup(group, "field");
            _sim.RequestDamage(a, 100000);
            _sim.Tick();

            var snapshot = _reader.Read();

            var dead = snapshot.Characters[0];
            Assert.That(dead.Entity, Is.EqualTo(a));
            Assert.That(dead.IsDead, Is.True);
            Assert.That(dead.Place, Is.EqualTo("field"));
            Assert.That(dead.Group, Is.EqualTo(group));
            Assert.That(dead.MaxHealth, Is.EqualTo(0));
            Assert.That(snapshot.Characters[1].IsDead, Is.False);
            Assert.That(snapshot.Characters[1].Place, Is.EqualTo("field"));
            var row = snapshot.Groups[0];
            Assert.That(row.MemberNames, Is.EqualTo(new[] { "a (dead)", "b" }));
            Assert.That(row.HasDead, Is.True);
            Assert.That(row.IsInLocation, Is.True);
            Assert.That(row.Place, Is.EqualTo("field"));
        }

        [Test]
        public void Read_GroupInHub_NotInALocationNoDead()
        {
            _sim.CreateGroup(_sim.Hire("a", "warrior"));

            var row = _reader.Read().Groups[0];

            Assert.That(row.Name, Is.EqualTo("Group 1"));
            Assert.That(row.IsInLocation, Is.False);
            Assert.That(row.HasDead, Is.False);
        }

        [Test]
        public void Read_GroupWithoutTactics_ListedAsDefend()
        {
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.EntityManager.RemoveComponent<GroupTactics>(group);

            var groups = _reader.Read().Groups;

            Assert.That(groups.Count, Is.EqualTo(1));
            Assert.That(groups[0].TargetMode, Is.EqualTo(GroupTargetMode.Defend));
        }

        [Test]
        public void Read_Groups_WatchedFlag()
        {
            var a = _sim.Hire("a", "warrior");
            var b = _sim.Hire("b", "warrior");
            var first = _sim.CreateGroup(a);
            var second = _sim.CreateGroup(b);
            _sim.SendGroup(second, "field");
            _sim.Observe(second);

            var groups = _reader.Read().Groups;

            Assert.That(groups.Count, Is.EqualTo(2));
            Assert.That(groups[0].Entity, Is.EqualTo(first), "sorted by PersistentId");
            Assert.That(groups[0].MemberNames, Is.EqualTo(new[] { "a" }));
            Assert.That(groups[0].Place, Is.EqualTo("hub"));
            Assert.That(groups[0].IsWatched, Is.False);
            Assert.That(groups[1].Entity, Is.EqualTo(second));
            Assert.That(groups[1].MemberNames, Is.EqualTo(new[] { "b" }));
            Assert.That(groups[1].Place, Is.EqualTo("field"));
            Assert.That(groups[1].IsWatched, Is.True);
        }

        [Test]
        public void Read_CharactersSortedByPersistentId()
        {
            var a = _sim.Hire("a", "warrior");
            var b = _sim.Hire("b", "warrior");
            _sim.CreateGroup(b);

            var characters = _reader.Read().Characters;

            Assert.That(characters[0].Entity, Is.EqualTo(a));
            Assert.That(characters[1].Entity, Is.EqualTo(b));
        }

        [Test]
        public void Read_RejectionsNewestFirst()
        {
            Request(new HireCharacterRequest { Name = "x", ClassId = new ContentId("nobody") });
            _reader.CollectRejections();
            _reader.CollectRejections();
            Request(new DisbandGroupRequest { Group = Entity.Null });
            _reader.CollectRejections();
            _reader.CollectRejections();

            var rejections = _reader.Read().Rejections;

            Assert.That(rejections, Is.EqualTo(new[] { "Group does not exist.", "Unknown character class." }));
        }

        [Test]
        public void Read_RejectionsCappedAtCount()
        {
            _config.RejectionCount = 2;
            for (int i = 0; i < 3; i++)
            {
                Request(new DisbandGroupRequest { Group = Entity.Null });
                _reader.CollectRejections();
            }

            Request(new HireCharacterRequest { Name = "x", ClassId = new ContentId("nobody") });
            _reader.CollectRejections();

            var rejections = _reader.Read().Rejections;

            Assert.That(rejections, Is.EqualTo(new[] { "Unknown character class.", "Group does not exist." }));
        }

        [Test]
        public void Read_StarterClassesFirst()
        {
            Assert.That(_reader.Read().ClassKeys, Is.EqualTo(new[] { "warrior", "cleric" }));

            // The same with the flags swapped, so the order can't come from the blob's id order alone.
            var content = new TestContent().Create();
            foreach (var characterClass in content.Classes)
            {
                characterClass.IsStarter = !characterClass.IsStarter;
            }

            using var sim = new SimTestWorld(content);
            var reader = new DebugSnapshotReader(sim.World, new ContentKeys(sim.World), _config);
            sim.Tick();
            Assert.That(reader.Read().ClassKeys, Is.EqualTo(new[] { "cleric", "warrior" }));
        }

        [Test]
        public void Read_LocationKeysWithoutHub()
        {
            Assert.That(_reader.Read().LocationKeys, Is.EqualTo(new[] { "field", "cellar", "arena" }));
        }

        [Test]
        public void ContentKeys_UnknownId_QuestionMark()
        {
            var keys = new ContentKeys(_sim.World);

            Assert.That(keys.OfItem(new ContentId("rat_tail")), Is.EqualTo("rat_tail"));
            Assert.That(keys.OfEnemy(new ContentId("rat")), Is.EqualTo("rat"));
            Assert.That(keys.OfItem(new ContentId("nothing")), Is.EqualTo("?"));
        }

        /// <summary>
        /// Each kind is looked up in its own keys: an id of another kind reads "?" (a skin tone is no item, an item is no
        /// class, a class is no location), and a hairstyle and an item that share a key both read it.
        /// </summary>
        [Test]
        public void ContentKeys_EachKindHasItsOwnKeys()
        {
            var keys = new ContentKeys(_sim.World);
            var definitions = new TestContent().Create();
            definitions.Items.Add(new ItemDefinition { Key = "hair_short", Kind = ItemKind.Resource, MaxStack = 1, Price = 1 });
            using var blob = new ContentBlobBuilder().Build(definitions);
            _sim.EntityManager.DestroyEntity(ContentQuery().GetSingletonEntity());
            var content = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(content, new ContentDatabase { Blob = blob });
            try
            {
                Assert.That(keys.OfItem(new ContentId("hair_short")), Is.EqualTo("hair_short"), "an item");
                Assert.That(keys.OfAppearance(new ContentId("hair_short")), Is.EqualTo("hair_short"), "a hairstyle of an equal key");
                Assert.That(keys.OfAppearance(new ContentId("skin_tan")), Is.EqualTo("skin_tan"));
                Assert.That(keys.OfItem(new ContentId("skin_tan")), Is.EqualTo("?"), "a skin tone is no item");
                Assert.That(keys.OfClass(new ContentId("rat_tail")), Is.EqualTo("?"), "an item is no class");
                Assert.That(keys.OfLocation(new ContentId("warrior")), Is.EqualTo("?"), "a class is no location");
                Assert.That(keys.OfEnemy(new ContentId("rat")), Is.EqualTo("rat"));
            }
            finally
            {
                // The test blob is disposed before the world; nothing may read it after this test.
                _sim.EntityManager.DestroyEntity(content);
            }
        }

        [Test]
        public void ContentGone_ReadsWithoutContent()
        {
            var keys = new ContentKeys(_sim.World);
            var reader = new DebugSnapshotReader(_sim.World, keys, _config);
            _sim.Hire("a", "warrior");
            Assert.That(keys.OfClass(new ContentId("warrior")), Is.EqualTo("warrior"), "precondition: keys loaded");

            _sim.EntityManager.DestroyEntity(ContentQuery().GetSingletonEntity());
            DebugSnapshot? snapshot = null;
            Assert.DoesNotThrow(() => snapshot = reader.Read());

            Assert.That(snapshot!.ClassKeys, Is.Empty);
            Assert.That(snapshot.LocationKeys, Is.Empty);
            Assert.That(snapshot.Characters[0].ClassKey, Is.EqualTo("?"), "no keys outlive their content");
        }

        [Test]
        public void ContentKeys_ContentReplaced_ReadsTheNewContent()
        {
            var keys = new ContentKeys(_sim.World);
            Assert.That(keys.OfItem(new ContentId("new_item")), Is.EqualTo("?"), "precondition: keys loaded without the new item");
            var definitions = new TestContent().Create();
            definitions.Items.Add(new ItemDefinition { Key = "new_item", Kind = ItemKind.Resource, MaxStack = 1, Price = 1 });
            using var blob = new ContentBlobBuilder().Build(definitions);

            // A re-bake: the old content entity goes and one with the new blob comes.
            _sim.EntityManager.DestroyEntity(ContentQuery().GetSingletonEntity());
            var content = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(content, new ContentDatabase { Blob = blob });

            Assert.That(keys.OfItem(new ContentId("new_item")), Is.EqualTo("new_item"));
            // The test blob is disposed before the world; nothing may read it after this test.
            _sim.EntityManager.DestroyEntity(content);
        }

        private EntityQuery ContentQuery()
        {
            return _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        private void Request<T>(T request) where T : unmanaged, IComponentData
        {
            var entity = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(entity, request);
            _sim.Tick();
        }
    }
}
