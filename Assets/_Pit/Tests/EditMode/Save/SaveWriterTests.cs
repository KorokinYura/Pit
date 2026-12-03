using System;
using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Save
{
    public sealed class SaveWriterTests
    {
        private readonly SaveWriter _writer = new SaveWriter();
        private readonly SaveSerializer _serializer = new SaveSerializer();

        [Test]
        public void Write_CapturesRosterAndItems()
        {
            using var sim = CreateFullState(out var a, out var b, out var equippedSword, out var soldSword);

            var save = _writer.Write(sim.World);

            Assert.That(save.Version, Is.EqualTo(1));
            Assert.That(save.Tick, Is.EqualTo(sim.CurrentTick));
            Assert.That(save.NextPersistentId, Is.EqualTo(sim.GetSingleton<PersistentIdAllocator>().NextValue));
            Assert.That(save.RandomState, Is.EqualTo(sim.GetSingleton<SimRandom>().Value.state));
            Assert.That(save.Gold, Is.EqualTo(120));
            Assert.That(save.ActiveCharacterLimit, Is.EqualTo(5));

            Assert.That(save.Characters.Select(character => character.Id), Is.EqualTo(new[] { IdOf(sim, a), IdOf(sim, b) }));
            var hero = save.Characters[0];
            Assert.That(hero.Name, Is.EqualTo("a"));
            Assert.That(hero.ClassId, Is.EqualTo(Id("warrior")));
            Assert.That(hero.Level, Is.EqualTo(2));
            Assert.That(hero.Xp, Is.EqualTo(30));
            Assert.That(hero.Control, Is.EqualTo(ControlMode.Auto));
            Assert.That(hero.HealThresholdPercent, Is.EqualTo(35));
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
        public void Write_PendingInstance_Skipped()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var linked = CreateInstance(sim, "iron_sword", 1);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "iron_sword", 1, instance: linked);
            var pending = CreateInstance(sim, "long_sword", 1);
            sim.EntityManager.AddComponentData(pending, new PendingItemInstance());

            var save = _writer.Write(sim.World);

            Assert.That(save.Instances.Select(instance => instance.Id), Is.EqualTo(new[] { IdOf(sim, linked) }));
        }

        [Test]
        public void Serializer_RoundTrip()
        {
            using var sim = CreateFullState(out _, out _, out _, out _);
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

        /// <summary>
        /// Gold 120 and an active character limit of 5; hero "a" at level 2 with 30 XP, a heal threshold of 35 and the
        /// learned pack_mule, 5 locked rat tails in inventory slot 25, a +2 iron sword in the main hand and a copper ring
        /// in the second ring slot; hero "b" in a hub group with "a"; heal potions ×2 in stash slot 0 and crystals ×4 in
        /// slot 2; rat_hunt (progress 1) and tail_collector (progress 2 and 1) taken, rat_hunt completed before; a +1
        /// iron sword and 4 rat tails sold.
        /// </summary>
        private SimTestWorld CreateFullState(out Entity a, out Entity b, out Entity equippedSword, out Entity soldSword)
        {
            var sim = new SimTestWorld();
            a = sim.Hire("a", "warrior");
            b = sim.Hire("b", "warrior");
            sim.Gold = 500;
            sim.Learn(a, "pack_mule");
            sim.SetLevel(a, 2);
            sim.SetHealThreshold(a, 35);
            sim.Put(sim.InventoryOf(a), 25, "rat_tail", 5, isLocked: true);
            equippedSword = CreateInstance(sim, "iron_sword", 2);
            sim.Put(sim.EquipmentOf(a), 0, "iron_sword", 1, instance: equippedSword);
            sim.Equip(a, "copper_ring", 7);
            sim.CreateGroup(a, b);

            var stash = sim.InventoryOf(sim.Stash);
            soldSword = CreateInstance(sim, "iron_sword", 1);
            sim.Put(stash, 0, "heal_potion", 2);
            sim.Put(stash, 1, "iron_sword", 1, instance: soldSword);
            sim.Put(stash, 2, "crystal", 4);
            sim.Put(stash, 3, "rat_tail", 4);
            sim.Sell(1, "iron_sword");
            sim.Sell(3, "rat_tail");

            sim.TakeQuest("rat_hunt");
            sim.TakeQuest("tail_collector");

            // Direct writes after the last tick, so no system recalculates them.
            var data = sim.EntityManager.GetComponentData<Character>(a);
            data.Xp = 30;
            sim.EntityManager.SetComponentData(a, data);
            sim.Gold = 120;
            sim.ActiveCharacterLimit = 5;
            var quests = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
            quests[0] = new ActiveQuest { QuestId = quests[0].QuestId, Progress = new int4(1, 0, 0, 0) };
            quests[1] = new ActiveQuest { QuestId = quests[1].QuestId, Progress = new int4(2, 1, 0, 0) };
            sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId("rat_hunt") });
            return sim;
        }

        private Entity CreateInstance(SimTestWorld sim, string itemKey, int level)
        {
            var ids = sim.GetSingleton<PersistentIdAllocator>();
            ulong id = ids.Allocate();
            sim.SetSingleton(ids);
            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new ItemInstance { ItemId = new ContentId(itemKey) });
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = level });
            sim.EntityManager.AddComponentData(instance, new PersistentId { Value = id });
            return instance;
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
