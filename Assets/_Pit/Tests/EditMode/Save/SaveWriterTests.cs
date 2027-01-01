using System;
using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Save
{
    public sealed class SaveWriterTests
    {
        private readonly SaveWriter _writer = new SaveWriter();
        private readonly SaveSerializer _serializer = new SaveSerializer();
        private readonly SaveStates _states = new SaveStates();

        [Test]
        public void Write_CapturesRosterAndItems()
        {
            using var sim = _states.CreateFullState(out var a, out var b, out var equippedSword, out var soldSword);

            var save = _writer.Write(sim.World);

            Assert.That(save.Version, Is.EqualTo(1));
            Assert.That(save.Tick, Is.EqualTo(sim.CurrentTick));
            Assert.That(save.NextPersistentId, Is.EqualTo(sim.GetSingleton<PersistentIdAllocator>().NextValue));
            Assert.That(save.RandomState, Is.EqualTo(sim.GetSingleton<SimRandom>().Value.state));
            Assert.That((save.Gold, save.FreeHires, save.HiredCount), Is.EqualTo((120L, (int?)2, (int?)7)));
            Assert.That(save.ActiveCharacterLimit, Is.EqualTo(5));

            Assert.That(save.Characters.Select(character => character.Id), Is.EqualTo(new[] { IdOf(sim, a), IdOf(sim, b) }));
            var hero = save.Characters[0];
            Assert.That(hero.Name, Is.EqualTo("a"));
            Assert.That(hero.ClassId, Is.EqualTo(Id("warrior")));
            Assert.That(hero.Level, Is.EqualTo(2));
            Assert.That(hero.Xp, Is.EqualTo(30));
            Assert.That(hero.Control, Is.EqualTo(ControlMode.Auto));
            Assert.That(hero.HealThresholdPercent, Is.EqualTo(35));
            Assert.That(hero.ManaThresholdPercent, Is.EqualTo(45));
            Assert.That(save.Characters.Select(character => character.AutoAttacks), Is.EqualTo(new bool?[] { false, true }));
            Assert.That(save.Characters.Select(character => character.AutoLoots), Is.EqualTo(new bool?[] { false, true }));
            Assert.That(hero.LearnedSkills, Is.EqualTo(new[] { Id("pack_mule") }));
            Assert.That(hero.Inventory.Select(Describe), Is.EqualTo(new[] { (25, Id("rat_tail"), 5, 0UL, true) }));
            Assert.That(
                hero.Equipment.Select(slot => (slot.Slot, slot.ItemId, slot.InstanceId)),
                Is.EqualTo(new[] { (0, Id("iron_sword"), IdOf(sim, equippedSword)), (7, Id("copper_ring"), 0UL) }));
            Assert.That(hero.SkillBar.Select(Describe), Is.EqualTo(new[] { (0, Id("battle_cry"), 0, true) }));

            var group = save.Groups.Single();
            Assert.That(group.Members, Is.EqualTo(new[] { IdOf(sim, a), IdOf(sim, b) }));
            Assert.That(group.LocationId, Is.EqualTo(0));

            Assert.That(save.Stash.Select(Describe), Is.EqualTo(new[] { (0, Id("heal_potion"), 2, 0UL, false), (2, Id("crystal"), 4, 0UL, false) }));
            Assert.That(
                save.Instances.Select(instance => (instance.Id, instance.ItemId, instance.EnhancementLevel)),
                Is.EqualTo(new[] { (IdOf(sim, equippedSword), Id("iron_sword"), 2), (IdOf(sim, soldSword), Id("iron_sword"), 1) }));
            Assert.That(
                save.Buyback.Select(entry => (entry.ItemId, entry.Count, entry.InstanceId, entry.Price)),
                Is.EqualTo(new[] { (Id("iron_sword"), 1, IdOf(sim, soldSword), 375L), (Id("rat_tail"), 4, 0UL, 4L) }));

            Assert.That(save.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(new[] { Id("rat_hunt"), Id("tail_collector") }));
            Assert.That(save.ActiveQuests[0].Progress, Is.EqualTo(new[] { 1 }));
            Assert.That(save.ActiveQuests[1].Progress, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(save.CompletedQuests, Is.EqualTo(new[] { Id("rat_hunt") }));
        }

        [Test]
        public void Write_SkipsEmptySlots()
        {
            using var sim = new SimTestWorld();
            sim.Hire("a", "warrior");

            var hero = _writer.Write(sim.World).Characters.Single();

            Assert.That(hero.Inventory, Is.Empty);
            Assert.That(hero.Equipment, Is.Empty);
            Assert.That(hero.LearnedSkills, Is.Empty, "class skills come back from the class");
            Assert.That(hero.SkillBar.Select(Describe), Is.EqualTo(new[] { (0, Id("battle_cry"), 0, true) }));
        }

        [Test]
        public void Write_GroupInLocation_StoresLocationId()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.SendGroup(group, "field");

            var save = _writer.Write(sim.World);

            Assert.That(save.Groups.Single().LocationId, Is.EqualTo(Id("field")));
        }

        /// <summary>
        /// A quit right after a load, before a field group got back in: its reentry (first tick) or its send request
        /// (second tick) is written as the location, so the group isn't brought home by the save.
        /// </summary>
        [Test]
        public void Write_GroupOnItsWayIn_StoresTheLocation([Values(false, true)] bool sendRequested)
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            if (sendRequested)
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SendGroupRequest { Group = group, LocationId = new ContentId("field") });
            }
            else
            {
                sim.EntityManager.AddComponentData(group, new ReenterLocation { LocationId = new ContentId("field") });
            }

            var save = _writer.Write(sim.World);

            Assert.That(save.Groups.Single().LocationId, Is.EqualTo(Id("field")));
        }

        /// <summary>
        /// A send to a closed location will be refused, so it is no place to come back to (the load would open it); another
        /// send of the same group still counts.
        /// </summary>
        [Test]
        public void Write_PendingSendToAClosedLocation_NotThePlace([Values(false, true)] bool hasOpenOne)
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.CloseLocation("field");
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SendGroupRequest { Group = group, LocationId = new ContentId("field") });
            if (hasOpenOne)
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SendGroupRequest { Group = group, LocationId = new ContentId("arena") });
            }

            var save = _writer.Write(sim.World);

            Assert.That(save.Groups.Single().LocationId, Is.EqualTo(hasOpenOne ? Id("arena") : 0));
        }

        [Test]
        public void Write_GroupWithoutMembers_Skipped()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(hero);
            sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Clear();
            sim.EntityManager.SetComponentData(hero, new GroupMember { Group = Entity.Null });

            Assert.That(_writer.Write(sim.World).Groups, Is.Empty);
        }

        [Test]
        public void Write_GroupWithoutTactics_WrittenAsDefend()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.EntityManager.RemoveComponent<GroupTactics>(group);

            var record = _writer.Write(sim.World).Groups.Single();

            Assert.That(record.TargetMode, Is.EqualTo(GroupTargetMode.Defend));
        }

        [Test]
        public void Write_WatchedGroup_StoresItsId()
        {
            using var sim = new SimTestWorld();
            sim.CreateGroup(sim.Hire("a", "warrior"));
            var watched = sim.CreateGroup(sim.Hire("b", "warrior"));
            sim.Observe(watched);

            Assert.That(_writer.Write(sim.World).ObservedGroupId, Is.EqualTo(IdOf(sim, watched)));
        }

        /// <summary>
        /// A quit right after a load, before the observe request is handled: the group ObserveGroupSystem leaves watched
        /// once it handles the pending requests (a gone group, a group, the hub view and another group) is written.
        /// </summary>
        [Test]
        public void Write_WatchRequested_StoresTheGroupThatWouldBeWatched()
        {
            using var sim = new SimTestWorld();
            var first = sim.CreateGroup(sim.Hire("a", "warrior"));
            var second = sim.CreateGroup(sim.Hire("b", "warrior"));
            var gone = sim.CreateGroup(sim.Hire("c", "warrior"));
            sim.Disband(gone);
            foreach (var group in new[] { gone, second, Entity.Null, first })
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new ObserveGroupRequest { Group = group });
            }

            ulong written = _writer.Write(sim.World).ObservedGroupId;
            sim.Tick();

            var watched = sim.GetSingleton<ObservedGroup>().Group;
            Assert.That(watched, Is.Not.EqualTo(Entity.Null), "the case is not the hub view");
            Assert.That(written, Is.EqualTo(IdOf(sim, watched)));
        }

        [Test]
        public void Write_WatchedGroupWithoutMembers_StoresNone()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(hero);
            sim.Observe(group);
            sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Clear();
            sim.EntityManager.SetComponentData(hero, new GroupMember { Group = Entity.Null });

            Assert.That(_writer.Write(sim.World).ObservedGroupId, Is.Zero);
        }

        [Test]
        public void Write_PendingInstance_Skipped()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var linked = _states.CreateInstance(sim, "iron_sword", 1);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "iron_sword", 1, instance: linked);
            var pending = _states.CreateInstance(sim, "long_sword", 1);
            sim.EntityManager.AddComponentData(pending, new PendingItemInstance());

            var save = _writer.Write(sim.World);

            Assert.That(save.Instances.Select(instance => instance.Id), Is.EqualTo(new[] { IdOf(sim, linked) }));
        }

        [Test]
        public void Serializer_RoundTrip()
        {
            using var sim = _states.CreateFullState(out _, out _, out _, out _);
            string json = _serializer.Serialize(_writer.Write(sim.World));

            string again = _serializer.Serialize(_serializer.Deserialize(json));

            Assert.That(again, Is.EqualTo(json));
            Assert.That(json, Does.Contain("\"Control\": \"Auto\""), "enums are written as names");
        }

        [Test]
        public void Serializer_NewerVersion_Throws()
        {
            string json = _serializer.Serialize(new SaveGame { Version = SaveGame.CurrentVersion + 1 });

            Assert.Throws<NotSupportedException>(() => _serializer.Deserialize(json));
        }

        [Test]
        public void Serializer_InvalidJson_Throws()
        {
            Assert.Throws<FormatException>(() => _serializer.Deserialize("{ \"Version\": "));
            Assert.Throws<FormatException>(() => _serializer.Deserialize("null"));
            Assert.Throws<FormatException>(() => _serializer.Deserialize("{ \"Version\": 0 }"));
        }

        [Test]
        public void Serializer_MissingVersion_Throws()
        {
            Assert.Throws<FormatException>(() => _serializer.Deserialize("{}"));
        }

        [Test]
        public void Serializer_EnumAsNumber_Throws()
        {
            Assert.Throws<FormatException>(() => _serializer.Deserialize("{ \"Version\": 1, \"Characters\": [ { \"Control\": 3 } ] }"));
        }

        [Test]
        public void Serializer_MissingOrNullLists_AreEmpty()
        {
            var save = _serializer.Deserialize("{ \"Version\": 1, \"Characters\": null }");

            Assert.That(save.Characters, Is.Not.Null.And.Empty);
            Assert.That(save.Stash, Is.Not.Null.And.Empty);
        }

        private ulong IdOf(SimTestWorld sim, Entity entity)
        {
            return sim.EntityManager.GetComponentData<PersistentId>(entity).Value;
        }

        private int Id(string key)
        {
            return new ContentId(key).Value;
        }

        private (int Slot, int ItemId, int Count, ulong InstanceId, bool IsLocked) Describe(ItemSlotRecord slot)
        {
            return (slot.Slot, slot.ItemId, slot.Count, slot.InstanceId, slot.IsLocked);
        }

        private (int Slot, int SkillId, int ItemId, bool IsLooped) Describe(SkillBarSlotRecord slot)
        {
            return (slot.Slot, slot.SkillId, slot.ItemId, slot.IsLooped);
        }
    }
}
