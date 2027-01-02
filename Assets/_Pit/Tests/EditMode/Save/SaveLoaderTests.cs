using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Save
{
    public sealed class SaveLoaderTests
    {
        private readonly SaveWriter _writer = new SaveWriter();
        private readonly SaveSerializer _serializer = new SaveSerializer();
        private readonly SaveLoader _loader = new SaveLoader();
        private readonly SaveStates _states = new SaveStates();

        [Test]
        public void RoundTrip_HubState_SameRecords()
        {
            string json;
            using (var original = _states.CreateFullState(out _, out _, out _, out _))
            {
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedWorld(json, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var saved = _serializer.Deserialize(json);
            var reloaded = _writer.Write(sim.World);
            Assert.That(reloaded.NextPersistentId, Is.GreaterThanOrEqualTo(saved.NextPersistentId), "enemies of the first tick get ids after the loaded ones");
            reloaded.NextPersistentId = saved.NextPersistentId;
            Assert.That(_serializer.Serialize(reloaded), Is.EqualTo(json));
        }

        [Test]
        public void Load_AppliesEquipmentStats()
        {
            string json;
            using (var original = new SimTestWorld())
            {
                var hero = original.Hire("a", "warrior");
                original.Put(original.EquipmentOf(hero), 0, "iron_sword", 1, instance: _states.CreateInstance(original, "iron_sword", 2));
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedWorld(json, out _);
            sim.Tick();

            Assert.That(sim.EntityManager.StatsInPoints(sim.FindCharacter("a")).Attack, Is.EqualTo(18 + 2));
        }

        /// <summary>The shipped cloth set with its gloves and boots for any armor: a load leaves every piece worn, and the set counts all four.</summary>
        [Test]
        public void Load_WornClothSet_StaysWornAndCountsFour()
        {
            var shipped = new ShippedContent();
            var content = shipped.Create();
            shipped.UseTestMaps(content);
            var layout = default(EquipmentLayout);
            var pieces = new[]
            {
                (Slot: layout.SlotOf(EquipmentSlotKind.Helmet), Item: "cloth_hood"), (Slot: layout.SlotOf(EquipmentSlotKind.Armor), Item: "cloth_armor"),
                (Slot: layout.SlotOf(EquipmentSlotKind.Gloves), Item: "cloth_gloves"), (Slot: layout.SlotOf(EquipmentSlotKind.Boots), Item: "cloth_boots"),
            };
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                foreach (var (slot, item) in pieces)
                {
                    world.Equip(hero, item, slot);
                }
            }, content);

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var database = sim.GetSingleton<ContentDatabase>();
            ref var baked = ref database.Blob.Value;
            var worn = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"), true).AsNativeArray();
            foreach (var (slot, item) in pieces)
            {
                Assert.That(worn[slot].ItemId, Is.EqualTo(new ContentId(item)), item);
            }

            Assert.That(default(SetPieces).CountWorn(ref baked.Sets[baked.FindSet(new ContentId("cloth_set"))], worn), Is.EqualTo(4));
        }

        /// <summary>Before its first tick a loaded character shows its own level's stats with bare hands, the level's percent of both attacks and both defenses too.</summary>
        [Test]
        public void Load_BeforeTheFirstTick_StatsOfItsLevel()
        {
            string json = _serializer.Serialize(SaveOf(world => world.SetLevel(world.Hire("a", "warrior"), 11)));

            using var sim = LoadedWorld(json, out _);

            var stats = sim.EntityManager.GetComponentData<FinalStats>(sim.FindCharacter("a")).Value;
            Assert.That((stats.Attack, stats.Defense, stats.MaxHp), Is.EqualTo((1320, 33000, 20000)), "12 and 300 × 1.1, 100 + 10 × 10");
        }

        /// <summary>
        /// A save holds no stats, so one from before the base stats loads with them counted the new way: the level, the class's
        /// base stats and the weapon in its hand.
        /// </summary>
        [Test]
        public void Load_HeldWeaponsAndFinalStats_CountedAnew()
        {
            var content = new TestContent().Create();
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.CharacterStats.Strength, warrior.CharacterStats.Vitality) = (40, 40);
            string json;
            StatBlock before;
            using (var original = new SimTestWorld(content))
            {
                var hero = original.Hire("a", "warrior");
                original.SetLevel(hero, 11);
                original.Put(original.EquipmentOf(hero), 0, "iron_sword", 1, instance: _states.CreateInstance(original, "iron_sword", 2));
                original.Equip(hero, "wooden_shield", 1);
                original.Tick();
                before = original.EntityManager.GetComponentData<FinalStats>(hero).Value;
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            Assert.That((json.Contains("Strength"), json.Contains("Held")), Is.EqualTo((false, false)), "nothing of them is saved");
            using var sim = new SimTestWorld(content);
            sim.Tick();
            _loader.Load(sim.World, _serializer.Deserialize(json));
            sim.Tick();

            var loaded = sim.FindCharacter("a");
            var held = sim.EntityManager.GetComponentData<HeldWeapons>(loaded);
            Assert.That((held.MainHand.Attack, held.MainHand.AttackSpeed, held.OffHand.IsWeapon), Is.EqualTo((20, 100, false)));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(loaded).Value, Is.EqualTo(before));
            Assert.That((before.Attack, before.MaxHp), Is.EqualTo((2860, 26000)), "20 × 1.1 × 1.3, 200 × 1.3");
        }

        /// <summary>Starting gear dresses new hires only; a saved character keeps exactly its saved equipment (Yura, 2026-12-08).</summary>
        [Test]
        public void Load_ClassWithStartingGear_SavedCharacterKeepsItsEquipment()
        {
            string json;
            using (var original = new SimTestWorld())
            {
                original.Hire("a", "warrior");
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            var content = new TestContent().Create();
            content.Classes.Find(characterClass => characterClass.Key == "warrior").StartingGear.Add("cloth_armor");
            using var sim = new SimTestWorld(content);
            sim.Tick();
            _loader.Load(sim.World, _serializer.Deserialize(json));
            sim.Tick();

            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"));
            Assert.That(Enumerable.Range(0, equipment.Length).All(slot => equipment[slot].IsEmpty), Is.True, "no armor added on load");
        }

        /// <summary>An archer (Plan 06 M5) comes back as it was: its class, level, skills, bar and what it holds, on the shipped content.</summary>
        [Test]
        public void Archer_RoundTrip()
        {
            var content = new ShippedContent().Create();
            string json = _serializer.Serialize(SaveOf(
                world =>
                {
                    var hired = world.HireAfterStarter("a", ArcherContent.Archer);
                    world.SetLevel(hired, 4);
                    world.Gold = 1500;
                    world.Learn(hired, ArcherContent.SerratedArrow);
                    world.Learn(hired, ArcherContent.EagleEye);
                    world.Raise(hired, ArcherContent.PowerShot);
                    world.SetSkillBarSlot(hired, 3, ArcherContent.SerratedArrow, null, isLooped: true);
                    world.Equip(hired, BowContent.RuneBow, 0);
                },
                content));

            using var sim = LoadedWorld(json, content, out var report);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            var archer = sim.FindCharacter("a");
            var character = sim.EntityManager.GetComponentData<Character>(archer);
            Assert.That((character.ClassId, character.Level), Is.EqualTo((new ContentId(ArcherContent.Archer), 4)));
            Assert.That((sim.KnownLevel(archer, ArcherContent.PowerShot), sim.KnownLevel(archer, ArcherContent.SerratedArrow), sim.KnownLevel(archer, ArcherContent.EagleEye)), Is.EqualTo((2, 1, 1)));
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(archer);
            Assert.That((bar[0].SkillId, bar[0].IsLooped), Is.EqualTo((new ContentId(ArcherContent.PowerShot), true)));
            Assert.That((bar[3].SkillId, bar[3].IsLooped), Is.EqualTo((new ContentId(ArcherContent.SerratedArrow), true)));
            Assert.That(sim.SeenItem(sim.EquipmentOf(archer), 0), Is.EqualTo(new ContentId(BowContent.RuneBow)));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(archer).Value.ShotRange, Is.EqualTo(10), "Eagle eye works after the load");
        }

        /// <summary>A save from before the archer shipped loads as before, and the new class can then be hired. A class is saved by its key, not by its place.</summary>
        [Test]
        public void OldSave_WithoutArcher_Loads()
        {
            var old = new ShippedContent().Create();
            Assert.That(old.Classes.RemoveAll(characterClass => characterClass.Key == ArcherContent.Archer), Is.EqualTo(1), "precondition");
            string json = _serializer.Serialize(SaveOf(world => world.Hire("a", "warrior"), old));
            var content = new ShippedContent().Create();
            content.Classes.Reverse();

            using var sim = LoadedWorld(json, content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Character>(sim.FindCharacter("a")).ClassId, Is.EqualTo(new ContentId("warrior")));
            sim.Gold = 1_000_000;
            Assert.That(sim.Hire("b", ArcherContent.Archer), Is.Not.EqualTo(Entity.Null), "the hired count came with the save");
        }

        [Test]
        public void Load_GroupInLocation_ReentersWithFullHealth()
        {
            string json;
            using (var original = new SimTestWorld())
            {
                var hero = original.Hire("a", "warrior");
                original.Equip(hero, "leather_cap", 2);
                original.SendGroup(original.CreateGroup(hero), "field");
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedWorld(json, out _);
            var loaded = sim.FindCharacter("a");
            var group = sim.EntityManager.GetComponentData<GroupMember>(loaded).Group;
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "the group waits one tick for its stats");

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("field")));
            Assert.That(sim.EntityManager.HealthOf(loaded), Is.EqualTo(105), "100 + the cap's 5");
            Assert.That(math.distance(sim.LocalPosition(loaded), new float2(1.5f, 1.5f)), Is.LessThan(0.5f));
        }

        /// <summary>
        /// A group in the arena with "a" fallen 3 ticks before the save: a save written right after the load is the same;
        /// "b" goes back in and "a" stays dead in the group, lying in the arena with its fall 3 ticks before the saved
        /// clock, and bodies match the fallen in every tick; a save written then still has "a" dead out there.
        /// </summary>
        [Test]
        public void SaveLoad_DeadMember_RoundTrips()
        {
            var save = SaveWithFallenMember();
            var fallen = save.Characters.Single(character => character.Name == "a");
            Assert.That(fallen.IsFallen, Is.True);
            Assert.That(fallen.FallenTicks, Is.EqualTo(3));
            Assert.That(save.Characters.Single(character => character.Name == "b").IsFallen, Is.False);
            string json = _serializer.Serialize(save);

            using var sim = LoadedWorld(json, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var reloaded = _writer.Write(sim.World);
            reloaded.NextPersistentId = save.NextPersistentId;
            Assert.That(_serializer.Serialize(reloaded), Is.EqualTo(json));
            sim.DisableDecisions();
            sim.AssertNoBodyLeaks();
            sim.Tick();
            sim.AssertNoBodyLeaks();
            sim.Tick();
            sim.AssertNoBodyLeaks();
            var a = sim.FindCharacter("a");
            var b = sim.FindCharacter("b");
            var group = GroupOf(sim, "b");
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(b), Is.True);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(a), Is.False, "a stays dead: not a unit");
            Assert.That(GroupOf(sim, "a"), Is.EqualTo(group));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(a), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(a).Tick, Is.EqualTo(save.Tick - 3));
            Assert.That(sim.EntityManager.Exists(sim.EntityManager.GetComponentData<Fallen>(a).Body), Is.True, "a body after the load");

            var again = _writer.Write(sim.World);
            var record = again.Characters.Single(character => character.Name == "a");
            Assert.That(record.IsFallen, Is.True);
            Assert.That(record.FallenTicks, Is.EqualTo(3 + 2));
            Assert.That(again.Groups.Single().LocationId, Is.EqualTo(Id("arena")));
        }

        /// <summary>
        /// Review Focus 4: after a load the dead member's body lies in the location within the formation around the entry,
        /// one body per fallen member, on its own spot next to the living member placed at the entry.
        /// </summary>
        [Test]
        public void Load_FallenMember_BodyAtEntry()
        {
            using var sim = LoadedWorld(_serializer.Serialize(SaveWithFallenMember()), out _);
            sim.DisableDecisions();

            sim.Tick(2);

            var a = sim.FindCharacter("a");
            var b = sim.FindCharacter("b");
            var bodies = sim.Bodies();
            Assert.That(bodies.Length, Is.EqualTo(1));
            var body = bodies[0];
            Assert.That(sim.EntityManager.GetComponentData<FallenBody>(body).Character, Is.EqualTo(a));
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(a).Body, Is.EqualTo(body));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(body).Index, Is.EqualTo(sim.EntityManager.GetComponentData<Location>(sim.GetLocation("arena")).Index));
            var entry = sim.ToWorld("arena", new float2(1.5f, 1.5f));
            var position = sim.EntityManager.GetComponentData<LocalTransform>(body).Position.xy;
            float spacing = 2f * sim.EntityManager.GetComponentData<BodyRadius>(b).Value + sim.GetSingleton<MovementRules>().FormationGap;
            Assert.That(math.distance(sim.LocalPosition(b), new float2(1.5f, 1.5f)), Is.LessThan(0.01f), "the living member stands on the entry spot");
            Assert.That(math.distance(position, entry), Is.InRange(spacing - 0.001f, spacing * math.SQRT2 + 0.001f), "the first ring of the formation");
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// The body keeps the fall's tick: "a" fell 3 ticks before the save and rejoins once RejoinDelayTicks (6) have passed
        /// since then, counting the ticks before the save, not from the send that placed its body.
        /// </summary>
        [Test]
        public void Load_FallenMember_WaitKept_RejoinAfterRest()
        {
            var save = SaveWithFallenMember();
            using var sim = LoadedWorld(_serializer.Serialize(save), out _);
            sim.DisableDecisions();
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 6;
            sim.SetSingleton(config);
            var a = sim.FindCharacter("a");
            var group = GroupOf(sim, "a");
            sim.Tick();

            sim.Rejoin(group);

            Assert.That(sim.CurrentTick - save.Tick, Is.EqualTo(2));
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo("No fallen member is ready to rejoin yet."), "5 ticks since the fall");
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(a).Tick, Is.EqualTo(save.Tick - 3));
            var body = sim.EntityManager.GetComponentData<Fallen>(a).Body;
            Assert.That(sim.EntityManager.Exists(body), Is.True, "the send placed the body");

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0), "6 ticks since the fall");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(a), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(a), Is.True);
            Assert.That(sim.EntityManager.Exists(body), Is.False, "the body is gone");
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// Controller ruling (Death Task 4): in the first tick after a load the dead member's group still waits in the hub
        /// for its send, and a dead character takes no hub actions: a buy into its inventory, an enhance of its gear and a
        /// skill to learn, all asked for in that tick, are refused and change nothing.
        /// </summary>
        [Test]
        public void Load_DeadMemberBeforeSend_HubActionsRefused()
        {
            using var sim = LoadedWorld(_serializer.Serialize(SaveWithFallenMember()), out _);
            sim.DisableDecisions();
            var dead = sim.FindCharacter("a");
            int mainHand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            sim.Equip(dead, "iron_sword", mainHand);
            sim.Give(sim.Stash, "weapon_scroll", 1);
            sim.Gold = 1000;
            var inventory = sim.EntityManager.GetBuffer<InventorySlot>(dead).AsNativeArray().ToArray();
            sim.Queue(new BuyRequest { ShopId = new ContentId("general_store"), Target = sim.InventoryOf(dead) }, new BuyRequestLine { ItemId = new ContentId("rusty_sword"), Count = 1 });
            sim.Queue(new EnhanceItemRequest
            {
                Container = sim.EquipmentOf(dead),
                Slot = mainHand,
                ItemId = new ContentId("iron_sword"),
                ScrollContainer = sim.InventoryOf(sim.Stash),
                ScrollSlot = 0,
                ScrollItemId = new ContentId("weapon_scroll"),
            });
            sim.Queue(new LearnSkillRequest { Character = dead, SkillId = new ContentId("pack_mule") });

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, "a")).Location, Is.EqualTo(Entity.Null), "the group's send comes in the next tick");
            Assert.That(RejectionReasons(sim), Is.EquivalentTo(new[]
            {
                "Items can only be bought into an inventory in the village.",
                "A dead character takes no item orders.",
                "A dead character can't learn skills.",
            }));
            Assert.That(sim.Gold, Is.EqualTo(1000));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(dead).AsNativeArray().ToArray(), Is.EqualTo(inventory));
            Assert.That(sim.SeenStack(sim.EquipmentOf(dead), mainHand).Instance, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
            Assert.That(sim.SeenItem(sim.InventoryOf(sim.Stash), 0), Is.EqualTo(new ContentId("weapon_scroll")));
            var known = sim.EntityManager.GetBuffer<KnownSkill>(dead).AsNativeArray().ToArray().Select(skill => skill.SkillId);
            Assert.That(known, Has.No.Member(new ContentId("pack_mule")));
        }

        /// <summary>
        /// A group loaded with a dead member waits in the hub for its re-send (ReenterLocation on the group). Disbanding it
        /// in the first tick raises the dead member into the pool (Fallen disabled, no group, no body) and destroys the group;
        /// the pending re-send is then rejected as a send for a group that does not exist, and nothing else happens.
        /// </summary>
        [Test]
        public void Load_DeadMember_DisbandBeforeSend_RaisedInPool()
        {
            using var sim = LoadedWorld(_serializer.Serialize(SaveWithFallenMember()), out _);
            sim.DisableDecisions();
            var dead = sim.FindCharacter("a");
            var group = GroupOf(sim, "a");
            Assert.That(sim.EntityManager.HasComponent<ReenterLocation>(group), Is.True, "precondition: the re-send is pending");

            sim.Disband(group);

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.False, "raised");
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(dead).Group, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.Exists(group), Is.False, "the group is gone");
            Assert.That(sim.Bodies().Length, Is.EqualTo(0), "no body for the raised member");
            Assert.That(RejectionReasons(sim), Is.EqualTo(new[] { "Group does not exist." }), "the pending re-send finds no group");
            sim.AssertNoBodyLeaks();
            sim.Tick(2);
            Assert.That(sim.Bodies().Length, Is.EqualTo(0));
            sim.AssertNoBodyLeaks();
        }

        /// <summary>What a quest gave is there after the load; a save from before it reads as none, and a broken one gives none.</summary>
        [TestCase(2, 2, 0)]
        [TestCase(null, 0, 0)]
        [TestCase(-3, 0, 1)]
        public void Load_FreeHires(int? saved, int expected, int warnings)
        {
            var json = JObject.Parse(_serializer.Serialize(SaveOf(world =>
            {
                world.Hire("a", "warrior");
                (world.Gold, world.FreeHires) = (70, 1);
            })));
            Assert.That((int)json[nameof(SaveGame.FreeHires)]!, Is.EqualTo(1), "precondition: written");
            json[nameof(SaveGame.FreeHires)] = saved;
            if (saved == null)
            {
                json.Remove(nameof(SaveGame.FreeHires));
            }

            using var sim = LoadedWorld(json.ToString(), out var report);

            Assert.That((sim.FreeHires, sim.Gold), Is.EqualTo((expected, 70L)));
            Assert.That(report.Warnings, Has.Count.EqualTo(warnings));
        }

        /// <summary>
        /// How many were ever hired is loaded as saved, and never fewer than the characters there are: a save from before it has as
        /// many as its characters, and a broken one no fewer.
        /// </summary>
        [TestCase(5, 5)]
        [TestCase(null, 2)]
        [TestCase(1, 2)]
        [TestCase(-3, 2)]
        public void Load_HiredCount(int? saved, int expected)
        {
            var json = JObject.Parse(_serializer.Serialize(SaveOf(world =>
            {
                world.Hire("a", "warrior");
                world.Hire("b", "warrior");
            })));
            Assert.That((int)json[nameof(SaveGame.HiredCount)]!, Is.EqualTo(2), "precondition: written");
            json[nameof(SaveGame.HiredCount)] = saved;
            if (saved == null)
            {
                json.Remove(nameof(SaveGame.HiredCount));
            }

            using var sim = LoadedWorld(json.ToString(), out var report);

            Assert.That(sim.HiredCount, Is.EqualTo(expected));
            Assert.That(report.Warnings, Is.Empty);
        }

        /// <summary>A save none of whose characters loads begins a new game, whose first character is free again.</summary>
        [Test]
        public void Load_NoCharacterLeft_HiredCountStartsAgain()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].ClassId = 12345;

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That((sim.CountEntitiesWith<Character>(), sim.HiredCount), Is.EqualTo((0, 0)));
            Assert.That(report.Warnings, Is.Not.Empty);
        }

        /// <summary>More characters than the limit all load; only hiring is refused.</summary>
        [Test]
        public void Load_MoreThanTheCharacterLimit_AllLoad_HireRefused()
        {
            var save = SaveOf(world =>
            {
                for (int i = 0; i < 4; i++)
                {
                    world.Hire($"hero{i}", "warrior");
                }
            });
            using var sim = new SimTestWorld(ticks: 1);
            sim.CharacterLimit = 3;
            var report = new SaveLoader().Load(sim.World, save);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(4));
            sim.Hire("one more", "warrior");
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.TooMany }));
            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(4));
        }

        /// <summary>
        /// Yura, 2026-12-06: cooldowns survive save and load. Slash is 40 ticks from ready at the save and still is after
        /// the load (the clock is restored); battle cry, ready before the save, is not written and stays ready.
        /// </summary>
        [Test]
        public void RoundTrip_Cooldowns_StillWaitingAfterLoad()
        {
            var save = SaveOf(world =>
            {
                world.Tick(5);
                var cooldowns = world.EntityManager.GetBuffer<SkillCooldown>(world.Hire("a", "warrior"));
                cooldowns.Add(new SkillCooldown { SkillId = new ContentId("slash"), ReadyTick = world.CurrentTick + 40 });
                cooldowns.Add(new SkillCooldown { SkillId = new ContentId("battle_cry"), ReadyTick = world.CurrentTick - 2 });
            });
            var record = save.Characters.Single();
            Assert.That(record.Cooldowns.Select(cooldown => (cooldown.SkillId, cooldown.RemainingTicks)), Is.EqualTo(new[] { (Id("slash"), 40u) }));
            string json = _serializer.Serialize(save);

            using var sim = LoadedWorld(json, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var editor = new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter("a")));
            Assert.That(editor.GetReadyTick(new ContentId("slash")), Is.EqualTo(save.Tick + 40));
            Assert.That(editor.IsReady(new ContentId("battle_cry"), save.Tick), Is.True);
            var reloaded = _writer.Write(sim.World);
            reloaded.NextPersistentId = save.NextPersistentId;
            Assert.That(_serializer.Serialize(reloaded), Is.EqualTo(json));
        }

        /// <summary>A save between two hits of a use keeps the cooldown, not the swing: whoever is loaded starts anew.</summary>
        [Test]
        public void SaveBetweenHits_SecondHitLost_CooldownKept()
        {
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                world.SendGroup(world.CreateGroup(hero), "field");
                world.EntityManager.GetBuffer<SkillCooldown>(hero).Add(new SkillCooldown { SkillId = new ContentId("slash"), ReadyTick = world.CurrentTick + 40 });
                world.EntityManager.SetComponentData(hero, new Swing { SkillId = new ContentId("slash"), StartTick = world.CurrentTick, ImpactTick = world.CurrentTick + 3, HitIndex = 1 });
                world.EntityManager.SetComponentEnabled<Swing>(hero, true);
            });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var loaded = sim.FindCharacter("a");
            sim.Tick(2);
            Assert.That(sim.EntityManager.HasComponent<Swing>(loaded), Is.True, "precondition: back in the field");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(loaded), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(loaded).HitIndex, Is.Zero);
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(loaded)).GetReadyTick(new ContentId("slash")), Is.EqualTo(save.Tick + 40));
        }

        /// <summary>The chances are counted anew from the swords and the passive; a counter that waited isn't saved.</summary>
        [Test]
        public void SaveBetweenAParryAndItsCounter_CounterGone()
        {
            string json;
            using (var original = new SimTestWorld(decisions: false))
            {
                var hero = original.HireInArena();
                original.SetKnownLevel(hero, "dual_wield", 1);
                original.SetKnownLevel(hero, TestContent.Parry, 1);
                original.Equip(hero, "iron_sword", 0);
                original.Equip(hero, "iron_sword", 1);
                original.Tick();
                original.EntityManager.SetComponentData(hero, new Counter { Target = hero, StartTick = original.CurrentTick });
                original.EntityManager.SetComponentEnabled<Counter>(hero, true);
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedWorld(json, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var loaded = sim.FindCharacter("a");
            sim.Tick(2);
            Assert.That((sim.EntityManager.IsComponentEnabled<Counter>(loaded), sim.EntityManager.GetComponentData<Counter>(loaded)), Is.EqualTo((false, default(Counter))));
            Assert.That(sim.EntityManager.GetComponentData<Parry>(loaded), Is.EqualTo(new Parry { ChancePermille = 150, CounterPermille = 500 }));
        }

        /// <summary>
        /// A pair's basic attack at the slowest attack speed, saved between its two blows: its cooldown, longer than any with one
        /// weapon, loads as it was, and the second blow is lost.
        /// </summary>
        [Test]
        public void SaveBetweenAPairsBlows_LongestCooldownKept_SecondBlowLost()
        {
            SaveGame save;
            uint remaining;
            using (var original = new SimTestWorld(decisions: false, enemyDecisions: false))
            {
                var hero = original.HireInArena();
                original.EntityManager.GetBuffer<KnownSkill>(hero).Add(new KnownSkill { SkillId = new ContentId("dual_wield"), Level = 1 });
                original.Equip(hero, "rusty_sword", 0);
                original.Equip(hero, "iron_sword", 1);
                original.AddModifier(hero, StatType.AttackSpeed, -1000);
                original.Tick();
                var rat = original.SpawnEnemy("rat_king", "arena", original.LocalPosition(hero) + new float2(0.8f, 0f));
                original.Tick();
                original.OrderSkill(hero, "slash", rat);
                original.Tick();
                var swing = original.EntityManager.GetComponentData<Swing>(hero);
                Assert.That((original.EntityManager.IsComponentEnabled<Swing>(hero), swing.IsDual, swing.HitIndex), Is.EqualTo((true, true, 1)), "precondition: between the blows");
                remaining = new SkillCooldownEditor(original.EntityManager.GetBuffer<SkillCooldown>(hero)).GetReadyTick(new ContentId("slash")) - original.CurrentTick;
                Assert.That(remaining, Is.EqualTo(125), "precondition: longer than one weapon's 100");
                save = _writer.Write(original.World);
            }

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(ReadyTickOf(sim, "a", "slash"), Is.EqualTo(save.Tick + remaining));
            var loaded = sim.FindCharacter("a");
            sim.Tick(2);
            Assert.That(sim.EntityManager.HasComponent<Swing>(loaded), Is.True, "precondition: back in the arena");
            Assert.That((sim.EntityManager.IsComponentEnabled<Swing>(loaded), sim.EntityManager.GetComponentData<Swing>(loaded).IsDual), Is.EqualTo((false, false)));
        }

        /// <summary>
        /// Skill levels survive a save (Plan 06 M3): a starting skill's (battle_cry, a class skill) and a learned one's
        /// (strike); only levels above 1 are written.
        /// </summary>
        [Test]
        public void SkillLevels_RoundTrip()
        {
            var content = new LevelledContent().Create();
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                world.SetKnownLevel(hero, "battle_cry", 3);
                world.SetKnownLevel(hero, LevelledContent.Strike, 2);
                world.SetKnownLevel(hero, "second_wind", 1);
            }, content);
            var record = save.Characters.Single();
            Assert.That(record.SkillLevels.Select(level => (level.Skill, level.Level)), Is.EqualTo(new[] { (Id("battle_cry"), 3), (Id(LevelledContent.Strike), 2) }));
            string json = _serializer.Serialize(save);

            using var sim = LoadedWorld(json, content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var hero = sim.FindCharacter("a");
            Assert.That((sim.KnownLevel(hero, "battle_cry"), sim.KnownLevel(hero, LevelledContent.Strike), sim.KnownLevel(hero, "second_wind")), Is.EqualTo((3, 2, 1)));
            var reloaded = _writer.Write(sim.World);
            reloaded.NextPersistentId = save.NextPersistentId;
            Assert.That(_serializer.Serialize(reloaded), Is.EqualTo(json));
        }

        /// <summary>A save from before skill levels loads every known skill at level 1, silently.</summary>
        [Test]
        public void OldSave_NoSkillLevels_AllAtLevelOne()
        {
            var content = new LevelledContent().Create();
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                world.SetKnownLevel(hero, "battle_cry", 3);
                world.SetKnownLevel(hero, LevelledContent.Strike, 2);
            }, content);
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            foreach (var character in olderJson[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                Assert.That(character.Remove(nameof(CharacterRecord.SkillLevels)), Is.True);
            }

            using var sim = LoadedWorld(olderJson.ToString(), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var hero = sim.FindCharacter("a");
            Assert.That((sim.KnownLevel(hero, "battle_cry"), sim.KnownLevel(hero, LevelledContent.Strike)), Is.EqualTo((1, 1)));
        }

        /// <summary>A saved level above the skill's maximum (content lost levels since) is cut to it, with a warning.</summary>
        [Test]
        public void Save_LevelAboveMax_CutWithWarning()
        {
            var content = new LevelledContent().Create();
            var save = SaveOf(world => world.Hire("a", "warrior"), content);
            save.Characters.Single().SkillLevels.Add(new SkillLevelRecord { Skill = Id("battle_cry"), Level = 9 });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(sim.KnownLevel(sim.FindCharacter("a"), "battle_cry"), Is.EqualTo(3));
            Assert.That(report.Warnings, Is.EqualTo(new[] { $"Character 'a' knows skill {Id("battle_cry")} at level 9, above its maximum of 3; it is loaded at level 3." }));
        }

        /// <summary>
        /// A level of a skill the character doesn't know (or that no longer exists), a repeated one and one below 1 are
        /// skipped, each with a warning; the skill stays at level 1.
        /// </summary>
        [Test]
        public void Load_LevelOfUnknownOrRepeatedSkill_SkippedWithWarning()
        {
            var content = new LevelledContent().Create();
            var save = SaveOf(world => world.Hire("a", "warrior"), content);
            var levels = save.Characters.Single().SkillLevels;
            levels.Add(new SkillLevelRecord { Skill = Id("battle_cry"), Level = 2 });
            levels.Add(new SkillLevelRecord { Skill = Id("battle_cry"), Level = 3 });
            levels.Add(new SkillLevelRecord { Skill = Id(LevelledContent.Strike), Level = 2 });
            levels.Add(new SkillLevelRecord { Skill = Id("no_such_skill"), Level = 2 });
            levels.Add(null!);

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(sim.KnownLevel(sim.FindCharacter("a"), "battle_cry"), Is.EqualTo(2), "the first of the repeated ones");
            Assert.That(sim.KnownLevel(sim.FindCharacter("a"), LevelledContent.Strike), Is.Zero, "a level doesn't teach a skill");
            Assert.That(report.Warnings.Count, Is.EqualTo(4));
            Assert.That(report.Warnings[0], Is.EqualTo($"Character 'a' has a level of skill {Id("battle_cry")} that it doesn't know or that repeats; it is skipped."));
        }

        /// <summary>
        /// The saved cooldown is cut by the longest cooldown on the levels up to the known one, since a cooldown may have
        /// started before a raise: battle_cry waits 150, 180 and 100 ticks on levels 1 to 3 here, so at level 3 a saved 400
        /// loads as 180, with a warning, and at level 1 a saved 170 as 150.
        /// </summary>
        [Test]
        public void Save_CooldownCutByKnownLevel()
        {
            var content = new LevelledContent().Create();
            content.Skills.Find(skill => skill.Key == "battle_cry").Raises[0].CooldownTicks = 180;
            var save = SaveOf(world =>
            {
                world.SetKnownLevel(world.Hire("a", "warrior"), "battle_cry", 3);
                world.Hire("b", "warrior");
            }, content);
            save.Characters.Single(character => character.Name == "a").Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("battle_cry"), RemainingTicks = 400 });
            save.Characters.Single(character => character.Name == "b").Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("battle_cry"), RemainingTicks = 170 });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(ReadyTickOf(sim, "a", "battle_cry"), Is.EqualTo(save.Tick + 180));
            Assert.That(ReadyTickOf(sim, "b", "battle_cry"), Is.EqualTo(save.Tick + 150));
            Assert.That(report.Warnings, Is.EqualTo(new[]
            {
                $"Character 'a' has a cooldown of 400 ticks for skill {Id("battle_cry")}, longer than the skill's longest of 180; it is loaded as 180.",
                $"Character 'b' has a cooldown of 170 ticks for skill {Id("battle_cry")}, longer than the skill's longest of 150; it is loaded as 150.",
            }));
        }

        /// <summary>
        /// A cooldown that started at level 1 (140 of battle_cry's 150 ticks) and was saved after a raise to level 3 (100
        /// ticks, LevelledContent) is no repair: it loads as it was, without a warning.
        /// </summary>
        [Test]
        public void Save_CooldownStartedBeforeRaise_KeptWithoutWarning()
        {
            var content = new LevelledContent().Create();
            var save = SaveOf(world => world.SetKnownLevel(world.Hire("a", "warrior"), "battle_cry", 3), content);
            save.Characters.Single().Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("battle_cry"), RemainingTicks = 140 });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(ReadyTickOf(sim, "a", "battle_cry"), Is.EqualTo(save.Tick + 140));
        }

        /// <summary>
        /// The whole path of a raise (Plan 06 M3): raised through its request, cast at its new level, saved during the
        /// cooldown and loaded. battle_cry waits 150 ticks on level 1 and 120 on level 2 (LevelledContent), so the 110 left
        /// are under the load's cap (the longest up to the known level, 150) and load as they were, without a warning.
        /// </summary>
        [Test]
        public void Raise_Cast_SaveMidCooldown_Load_KeepsLevelAndCooldown()
        {
            var content = new LevelledContent().Create();
            SaveGame save;
            uint remaining;
            using (var original = new SimTestWorld(content, decisions: false))
            {
                var hero = original.Hire("a", "warrior");
                original.SetLevel(hero, 2);
                original.Gold = 100;
                original.Raise(hero, "battle_cry");
                Assert.That(original.KnownLevel(hero, "battle_cry"), Is.EqualTo(2), "precondition: raised by its request");
                original.SendGroup(original.CreateGroup(hero), "arena");
                original.OrderSkill(hero, "battle_cry", hero);
                original.Tick();
                uint readyTick = new SkillCooldownEditor(original.EntityManager.GetBuffer<SkillCooldown>(hero)).GetReadyTick(new ContentId("battle_cry"));
                Assert.That(readyTick, Is.EqualTo(original.CurrentTick + 120), "precondition: cast at level 2");
                original.Tick(10);
                remaining = readyTick - original.CurrentTick;
                save = _writer.Write(original.World);
            }

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.KnownLevel(sim.FindCharacter("a"), "battle_cry"), Is.EqualTo(2));
            Assert.That(ReadyTickOf(sim, "a", "battle_cry"), Is.EqualTo(save.Tick + remaining));
        }

        /// <summary>
        /// A passive raised through its request gives its level's modifiers after a load too: toughness gives 15% max HP on
        /// level 2 (LevelledContent), on a level 3 warrior's 120.
        /// </summary>
        [Test]
        public void RaisedPassive_SaveLoad_ModifiersOfItsLevel()
        {
            var content = new LevelledContent().Create();
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                world.SetLevel(hero, 3);
                world.Gold = 500;
                world.Learn(hero, "toughness");
                world.Raise(hero, "toughness");
                Assert.That(world.EntityManager.MaxHealthOf(hero), Is.EqualTo(138), "precondition: raised, +15%");
            }, content);

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            var hero = sim.FindCharacter("a");
            Assert.That(sim.KnownLevel(hero, "toughness"), Is.EqualTo(2));
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(138));
        }

        /// <summary>A learned skill gone from content is one repair, even with a saved level: the level is not warned about again.</summary>
        [Test]
        public void Load_LearnedSkillGoneWithItsLevel_OneWarning()
        {
            var content = new LevelledContent().Create();
            var save = SaveOf(world => world.SetKnownLevel(world.Hire("a", "warrior"), LevelledContent.Strike, 2), content);
            Assert.That(save.Characters.Single().SkillLevels.Select(level => level.Skill), Is.EqualTo(new[] { Id(LevelledContent.Strike) }), "precondition: the level is saved");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.EqualTo(new[] { $"Character 'a' knew an unknown skill {Id(LevelledContent.Strike)}; it is forgotten." }));
        }

        /// <summary>A worn item keeps its lock through a save (Yura, 2026-12-12).</summary>
        [Test]
        public void RoundTrip_LockedWornItem_StaysLocked()
        {
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                world.Put(world.EquipmentOf(hero), 0, "iron_sword", 1, isLocked: true);
                world.Put(world.EquipmentOf(hero), 2, "leather_cap", 1);
            });
            Assert.That(save.Characters[0].Equipment.Select(slot => (slot.Slot, slot.IsLocked)), Is.EqualTo(new[] { (0, true), (2, false) }));

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"));
            Assert.That((equipment[0].ItemId, equipment[0].IsLocked), Is.EqualTo((new ContentId("iron_sword"), true)));
            Assert.That((equipment[2].ItemId, equipment[2].IsLocked), Is.EqualTo((new ContentId("leather_cap"), false)));
        }

        /// <summary>A save from before worn items had a lock loads them unlocked, without a warning.</summary>
        [Test]
        public void Load_OlderSaveWithoutWornLock_Unlocked()
        {
            var save = SaveOf(world => world.Put(world.EquipmentOf(world.Hire("a", "warrior")), 0, "iron_sword", 1, isLocked: true));
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            foreach (var character in olderJson[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                foreach (var slot in character[nameof(CharacterRecord.Equipment)]!.Children<JObject>())
                {
                    Assert.That(slot.Remove(nameof(EquipmentSlotRecord.IsLocked)), Is.True);
                }
            }

            using var sim = LoadedWorld(olderJson.ToString(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var worn = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"))[0];
            Assert.That((worn.ItemId, worn.IsLocked), Is.EqualTo((new ContentId("iron_sword"), false)));
        }

        [Test]
        public void Load_OlderSaveWithoutCooldowns_EverySkillReady()
        {
            var save = SaveOf(world =>
            {
                world.EntityManager.GetBuffer<SkillCooldown>(world.Hire("a", "warrior")).Add(new SkillCooldown { SkillId = new ContentId("slash"), ReadyTick = 40 });
            });
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            foreach (var character in olderJson[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                Assert.That(character.Remove(nameof(CharacterRecord.Cooldowns)), Is.True);
            }

            using var sim = LoadedWorld(olderJson.ToString(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter("a")).Length, Is.EqualTo(0));
        }

        [Test]
        public void Load_CooldownOfUnknownOrRepeatedSkill_SkippedWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var record = save.Characters.Single();
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("slash"), RemainingTicks = 7 });
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("slash"), RemainingTicks = 9 });
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("no_such_skill"), RemainingTicks = 5 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings.Count, Is.EqualTo(2));
            var cooldowns = sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter("a"));
            Assert.That(cooldowns.Length, Is.EqualTo(1));
            Assert.That(cooldowns[0].ReadyTick, Is.EqualTo(save.Tick + 7));
        }

        /// <summary>
        /// Yura, 2026-12-12: a cooldown no skill can have (hours long) is cut to the skill's longest one: the basic attack
        /// slash (base 10) at the slowest attack speed (MinSpeedPercent 10) with a pair of weapons (DualWieldSpeedPercent 80) waits
        /// 125 ticks, battle cry its base 150.
        /// </summary>
        [Test]
        public void Load_CooldownLongerThanSkillAllows_ClampedWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var record = save.Characters.Single();
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("slash"), RemainingTicks = 400_000 });
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("battle_cry"), RemainingTicks = 400_000 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var editor = new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter("a")));
            Assert.That(editor.GetReadyTick(new ContentId("slash")), Is.EqualTo(save.Tick + 125));
            Assert.That(editor.GetReadyTick(new ContentId("battle_cry")), Is.EqualTo(save.Tick + 150));
            Assert.That(report.Warnings, Is.EqualTo(new[]
            {
                $"Character 'a' has a cooldown of 400000 ticks for skill {Id("slash")}, longer than the skill's longest of 125; it is loaded as 125.",
                $"Character 'a' has a cooldown of 400000 ticks for skill {Id("battle_cry")}, longer than the skill's longest of 150; it is loaded as 150.",
            }));
        }

        /// <summary>
        /// The basic attacks' shared cooldown survives a save under its weapon's skill (Plan 06 M5): a bow just shot from
        /// still holds back the class's slash after the load, whatever the character holds by then.
        /// </summary>
        [Test]
        public void BowCooldown_RoundTrip()
        {
            var save = SaveOf(
                world =>
                {
                    var hero = world.Hire("a", "warrior");
                    world.Equip(hero, BowContent.ShortBow, 0);
                    world.EntityManager.GetBuffer<SkillCooldown>(hero).Add(new SkillCooldown { SkillId = new ContentId(BowContent.Shot), ReadyTick = world.CurrentTick + 40 });
                },
                new BowContent().Create());
            string json = _serializer.Serialize(save);

            using var sim = LoadedWorld(json, new BowContent().Create(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var loaded = sim.FindCharacter("a");
            Assert.That(sim.SeenItem(sim.EquipmentOf(loaded), 0), Is.EqualTo(new ContentId(BowContent.ShortBow)));
            Assert.That(ReadyTickOf(sim, "a", BowContent.Shot), Is.EqualTo(save.Tick + 40));
            Assert.That(CheckAt(sim, loaded, "slash", save.Tick + 39), Is.EqualTo(SkillUseResult.OnCooldown));
            Assert.That(CheckAt(sim, loaded, "slash", save.Tick + 40), Is.EqualTo(SkillUseResult.None));
        }

        /// <summary>
        /// A saved cooldown of any basic attack is cut at its own longest, at the slowest attack speed (MinSpeedPercent 10):
        /// the shot's base 30 at 300 ticks (nobody shoots with a pair of weapons), slash's 10 above 100;
        /// a save from before the bows, with slash's cooldown on a character that now holds a bow, holds the shot back.
        /// </summary>
        [Test]
        public void Load_BasicAttackCooldowns_EachCutAtItsLongest()
        {
            var save = SaveOf(world => world.Equip(world.Hire("a", "warrior"), BowContent.ShortBow, 0), new BowContent().Create());
            var record = save.Characters.Single();
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("slash"), RemainingTicks = 100 });
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id(BowContent.Shot), RemainingTicks = 300 });
            using (var kept = LoadedWorld(_serializer.Serialize(save), new BowContent().Create(), out var untouched))
            {
                Assert.That(untouched.Warnings, Is.Empty);
                Assert.That(ReadyTickOf(kept, "a", BowContent.Shot), Is.EqualTo(save.Tick + 300));
            }

            record.Cooldowns[1].RemainingTicks = 400_000;
            using (var cut = LoadedWorld(_serializer.Serialize(save), new BowContent().Create(), out var report))
            {
                Assert.That(ReadyTickOf(cut, "a", BowContent.Shot), Is.EqualTo(save.Tick + 300));
                Assert.That(report.Warnings, Is.EqualTo(new[] { $"Character 'a' has a cooldown of 400000 ticks for skill {Id(BowContent.Shot)}, longer than the skill's longest of 300; it is loaded as 300." }));
            }

            record.Cooldowns.RemoveAt(1);
            using var old = LoadedWorld(_serializer.Serialize(save), new BowContent().Create(), out _);
            Assert.That(CheckAt(old, old.FindCharacter("a"), BowContent.Shot, save.Tick + 99), Is.EqualTo(SkillUseResult.OnCooldown));
            Assert.That(CheckAt(old, old.FindCharacter("a"), BowContent.Shot, save.Tick + 100), Is.EqualTo(SkillUseResult.None));
        }

        /// <summary>
        /// A learned skill that is a basic attack in today's content, anyone's, is not known after the load, so no slot holds
        /// it: a basic attack is nobody's skill.
        /// </summary>
        [Test]
        public void Load_LearnedSkillNowBasicAttack_ForgottenWithOneWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var record = save.Characters.Single();
            record.LearnedSkills.Add(Id(BowContent.Shot));
            record.LearnedSkills.Add(Id("slash"));
            record.SkillLevels.Add(new SkillLevelRecord { Skill = Id(BowContent.Shot), Level = 2 });

            using var sim = LoadedWorld(_serializer.Serialize(save), new BowContent().Create(), out var report);

            Assert.That(sim.KnownLevel(sim.FindCharacter("a"), BowContent.Shot), Is.Zero);
            Assert.That(report.Warnings, Has.Count.EqualTo(1), "not again for its level, and none for the class's own basic attack");
            Assert.That(report.Warnings[0], Does.Contain("'a'").And.Contain($"{Id(BowContent.Shot)}").And.Contain("basic attack"));
        }

        [Test]
        public void Load_CooldownAtSkillsLongest_KeptExactly()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var record = save.Characters.Single();
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("slash"), RemainingTicks = 125 });
            record.Cooldowns.Add(new SkillCooldownRecord { SkillId = Id("battle_cry"), RemainingTicks = 150 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var editor = new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter("a")));
            Assert.That(editor.GetReadyTick(new ContentId("slash")), Is.EqualTo(save.Tick + 125));
            Assert.That(editor.GetReadyTick(new ContentId("battle_cry")), Is.EqualTo(save.Tick + 150));
        }

        /// <summary>
        /// The shape of Yura's save of 2026-12-12 21:02 as JSON: two characters of a group in a location carry cooldowns of
        /// about 400,000 ticks (11 hours) for every skill they used, a third waits in the hub without any. After the load
        /// the field characters' skills are ready within their own cooldowns, so they fight again.
        /// </summary>
        [Test]
        public void Load_SaveWithHoursLongCooldownsInFieldGroup_SkillsReadyWithinOwnCooldown()
        {
            var save = SaveOf(world =>
            {
                world.Hire("Hero", "warrior");
                world.SendGroup(world.CreateGroup(world.Hire("Hero 3", "warrior"), world.Hire("Hero 5", "warrior")), "field");
            });
            var json = JObject.Parse(_serializer.Serialize(save));
            foreach (var character in json[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                if ((string)character[nameof(CharacterRecord.Name)]! != "Hero")
                {
                    character[nameof(CharacterRecord.Cooldowns)] = JArray.Parse($"[{{\"SkillId\":{Id("slash")},\"RemainingTicks\":399805}},{{\"SkillId\":{Id("battle_cry")},\"RemainingTicks\":405855}}]");
                }
            }

            using var sim = LoadedWorld(json.ToString(), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(4));
            foreach (string name in new[] { "Hero 3", "Hero 5" })
            {
                var editor = new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter(name)));
                Assert.That(editor.IsReady(new ContentId("slash"), save.Tick + 125), Is.True, name);
                Assert.That(editor.IsReady(new ContentId("battle_cry"), save.Tick + 150), Is.True, name);
            }

            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter("Hero")).Length, Is.Zero);
        }

        [Test]
        public void SearchRadius_SavedAndLoaded()
        {
            var save = SaveOf(world => world.SetSearchRadius(world.Hire("a", "warrior"), 12.5f));
            Assert.That(save.Characters.Single().SearchRadius, Is.EqualTo(12.5f));

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<SearchRadius>(sim.FindCharacter("a")).Value, Is.EqualTo(12.5f));
        }

        [Test]
        public void OldSave_WithoutSearchRadius_LoadsDefault()
        {
            var save = SaveOf(world => world.SetSearchRadius(world.Hire("a", "warrior"), 12.5f));
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            foreach (var character in olderJson[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                Assert.That(character.Remove(nameof(CharacterRecord.SearchRadius)), Is.True);
            }

            using var sim = LoadedWorld(olderJson.ToString(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            float expected = sim.GetSingleton<DecisionRules>().DefaultSearchRadius;
            Assert.That(sim.EntityManager.GetComponentData<SearchRadius>(sim.FindCharacter("a")).Value, Is.EqualTo(expected));
        }

        /// <summary>A saved value is the player's; a save from before the setting takes the class's.</summary>
        [Test]
        public void AutoAttack_RoundTrip_OldSaveTakesItsClassValue([Values] bool isOn, [Values] bool isOldSave)
        {
            var content = new TestContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").AutoAttacks = isOldSave == isOn;
            var save = SaveOf(world => world.SetAutoAttack(world.Hire("a", "warrior"), isOldSave ? !isOn : isOn), content);
            Assert.That(save.Characters.Single().AutoAttacks, Is.EqualTo(isOldSave ? !isOn : isOn));
            var json = JObject.Parse(_serializer.Serialize(save));
            if (isOldSave)
            {
                Assert.That(((JObject)json[nameof(SaveGame.Characters)]!.Single()).Remove(nameof(CharacterRecord.AutoAttacks)), Is.True);
            }

            using var sim = LoadedWorld(json.ToString(), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<AutoAttack>(sim.FindCharacter("a")).IsOn, Is.EqualTo(isOn));
        }

        /// <summary>A saved value is the player's; a save from before the setting loads it on, silently.</summary>
        [Test]
        public void AutoLoot_RoundTrip_OldSaveLoadsOn([Values] bool isOn, [Values] bool isOldSave)
        {
            var save = SaveOf(world => world.SetAutoLoot(world.Hire("a", "warrior"), isOn));
            Assert.That(save.Characters.Single().AutoLoots, Is.EqualTo(isOn));
            var json = JObject.Parse(_serializer.Serialize(save));
            if (isOldSave)
            {
                Assert.That(((JObject)json[nameof(SaveGame.Characters)]!.Single()).Remove(nameof(CharacterRecord.AutoLoots)), Is.True);
            }

            using var sim = LoadedWorld(json.ToString(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<AutoLoot>(sim.FindCharacter("a")).IsOn, Is.EqualTo(isOn || isOldSave));
        }

        /// <summary>
        /// A save from before one check box served both control modes (Plan 07 M2): where the two differ, or only the older one, the
        /// autobattle's, was kept, that one counts.
        /// </summary>
        [Test]
        public void OldSave_BasicAttackHeldBack_DecidesAutoAttack([Values] bool isHeldBack, [Values(true, false, null)] bool? autoAttacks)
        {
            var content = new TestContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").AutoAttacks = isHeldBack;
            var json = JObject.Parse(_serializer.Serialize(SaveOf(world => world.Hire("a", "warrior"), content)));
            var character = (JObject)json[nameof(SaveGame.Characters)]!.Single();
            Assert.That(character.ContainsKey("HoldsBackBasicAttack"), Is.False, "written no more");
            character["HoldsBackBasicAttack"] = isHeldBack;
            character.Remove(nameof(CharacterRecord.AutoAttacks));
            if (autoAttacks.HasValue)
            {
                character[nameof(CharacterRecord.AutoAttacks)] = autoAttacks.Value;
            }

            using var sim = LoadedWorld(json.ToString(), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<AutoAttack>(sim.FindCharacter("a")).IsOn, Is.EqualTo(!isHeldBack));
        }

        /// <summary>0 is a value of its own ("never"), so it comes back as 0, not as the default.</summary>
        [TestCase(45)]
        [TestCase(0)]
        public void ManaThreshold_RoundTrip(int percent)
        {
            var save = SaveOf(world => world.SetManaThreshold(world.Hire("a", "warrior"), percent));
            Assert.That(save.Characters.Single().ManaThresholdPercent, Is.EqualTo(percent));

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<ManaThreshold>(sim.FindCharacter("a")).Percent, Is.EqualTo(percent));
        }

        /// <summary>
        /// A save from before mana (Plan 06 M4) has no mana threshold and no toggles: it loads the config's threshold and every
        /// toggle off without a warning, and the rest of the character, its skill bar with a potion too, as it was.
        /// </summary>
        [Test]
        public void OldSave_NoManaFields_Defaults()
        {
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                world.SetHealThreshold(hero, 35);
                world.SetManaThreshold(hero, 45);
                world.SetSkillBarSlot(hero, 3, null, "heal_potion", true);
                world.SendGroup(world.CreateGroup(hero), "arena");
            });
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            foreach (var character in olderJson[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                Assert.That(character.Remove(nameof(CharacterRecord.ManaThresholdPercent)), Is.True);
                Assert.That(character.Remove(nameof(CharacterRecord.Toggles)), Is.True);
            }

            using var sim = LoadedWorld(olderJson.ToString(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var loaded = sim.FindCharacter("a");
            int expected = sim.GetSingleton<SimConfig>().DefaultManaThresholdPercent;
            Assert.That(expected, Is.EqualTo(30), "precondition");
            Assert.That(sim.EntityManager.GetComponentData<ManaThreshold>(loaded).Percent, Is.EqualTo(expected));
            Assert.That(sim.EntityManager.GetComponentData<HealThreshold>(loaded).Percent, Is.EqualTo(35));
            Assert.That(sim.EntityManager.GetBuffer<ActiveToggle>(loaded).Length, Is.Zero, "no toggle on");
            Assert.That(sim.EntityManager.GetBuffer<SkillBarSlot>(loaded)[3], Is.EqualTo(new SkillBarSlot { ItemId = new ContentId("heal_potion"), IsLooped = true }));
            sim.Tick(2);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(loaded).Current, Is.EqualTo(100), "back in its location with full mana");
        }

        /// <summary>The switches are saved, in their order, and nothing of the sleep: the loaded group arrives with full mana.</summary>
        [Test]
        public void Toggles_RoundTrip()
        {
            var content = new ToggleContent().Create();
            var save = SaveOf(world =>
            {
                var hero = HireWithToggles(world);
                world.Equip(hero, "rusty_sword", 0);
                world.SendGroup(world.CreateGroup(hero), "arena");
                world.DisableDecisions();
                world.SwitchToggle(hero, ToggleContent.Guard, true);
                world.SwitchToggle(hero, ToggleContent.BladeFocus, true);
                world.SetMana(hero, 0);
                world.Tick(10);
                Assert.That(TogglesOf(world, hero), Is.EqualTo(new[] { (ToggleContent.Guard, true), (ToggleContent.BladeFocus, true) }), "precondition: asleep");
            }, content);
            Assert.That(save.Characters.Single().Toggles, Is.EqualTo(new[] { Id(ToggleContent.Guard), Id(ToggleContent.BladeFocus) }));

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var loaded = sim.FindCharacter("a");
            Assert.That(TogglesOf(sim, loaded), Is.EqualTo(new[] { (ToggleContent.Guard, false), (ToggleContent.BladeFocus, false) }));
            sim.DisableDecisions();
            sim.Tick(2);
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(loaded).Length, Is.EqualTo(2), "back in its location, both work");
        }

        /// <summary>A healing over time that runs is not saved, as no effect is: its group comes back at full health, and its skills with their levels.</summary>
        [Test]
        public void HealOverTime_Running_SkillsKept_EffectGone()
        {
            var content = new RenewalContent().Add(new TestContent().Create());
            var save = SaveOf(world =>
            {
                var hero = world.Hire("a", "warrior");
                world.SetKnownLevel(hero, RenewalContent.Renewal, 2);
                world.SetKnownLevel(hero, RenewalContent.Mending, 1);
                world.SendGroup(world.CreateGroup(hero), "arena");
                world.EntityManager.SetHealth(hero, 20);
                world.LandEffect(hero, RenewalContent.RenewalEffect);
                Assert.That(world.EntityManager.GetBuffer<ActiveEffect>(hero).AsNativeArray().ToArray().Any(effect => effect.EffectId == new ContentId(RenewalContent.RenewalEffect)), Is.True, "precondition");
            }, content);

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);
            sim.DisableDecisions();
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            var loaded = sim.FindCharacter("a");
            Assert.That((sim.KnownLevel(loaded, RenewalContent.Renewal), sim.KnownLevel(loaded, RenewalContent.Mending)), Is.EqualTo((2, 1)));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(loaded).Length, Is.Zero);
            Assert.That(sim.EntityManager.HealthOf(loaded), Is.EqualTo(sim.EntityManager.MaxHealthOf(loaded)));
        }

        /// <summary>Dropped, each with a warning: one gone from content, one the character doesn't know, one that is no toggle, a repeat.</summary>
        [Test]
        public void Toggles_UnknownDropped()
        {
            var content = new ToggleContent().Create();
            var save = SaveOf(
                world =>
                {
                    var hero = world.Hire("a", "warrior");
                    world.SetKnownLevel(hero, ToggleContent.Guard, 1);
                    world.PutOnBar(hero, 10, ToggleContent.Guard);
                },
                content);
            save.Characters.Single().Toggles.AddRange(new[] { Id("no_such_skill"), Id(ToggleContent.BladeFocus), Id("battle_cry"), Id(ToggleContent.Guard), Id(ToggleContent.Guard) });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(TogglesOf(sim, sim.FindCharacter("a")), Is.EqualTo(new[] { (ToggleContent.Guard, false) }));
            var dropped = new[] { "no_such_skill", ToggleContent.BladeFocus, "battle_cry", ToggleContent.Guard };
            Assert.That(report.Warnings, Is.EqualTo(dropped.Select(key => $"Character 'a' has skill {Id(key)} switched on, which it doesn't know, is no toggle or repeats; it is switched off.")));
        }

        [Test]
        public void Toggles_TwoOfGroup_FirstKept()
        {
            var content = new ToggleContent().Create();
            var save = SaveOf(world => HireWithToggles(world), content);
            save.Characters.Single().Toggles.AddRange(new[] { Id(ToggleContent.Guard), Id(ToggleContent.BladeFocus), Id(ToggleContent.Berserker) });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(TogglesOf(sim, sim.FindCharacter("a")), Is.EqualTo(new[] { (ToggleContent.Guard, false), (ToggleContent.BladeFocus, false) }));
            Assert.That(report.Warnings, Is.EqualTo(new[] { $"Character 'a' has skill {Id(ToggleContent.Berserker)} switched on beside another toggle of its group; it is switched off." }));
        }

        /// <summary>
        /// Dropped with a warning: one on no slot, which the player couldn't switch off, and one whose slot is cleared by this
        /// very load. A dropped one excludes nothing: the other of its group stays.
        /// </summary>
        [Test]
        public void Toggles_OffTheBar_Dropped()
        {
            var content = new ToggleContent().Create();
            var save = SaveOf(world => HireWithToggles(world), content);
            var record = save.Characters.Single();
            record.SkillBar.RemoveAll(slot => slot.SkillId == Id(ToggleContent.Berserker));
            record.SkillBar.Single(slot => slot.SkillId == Id(ToggleContent.BladeFocus)).Slot = 99;
            record.Toggles.AddRange(new[] { Id(ToggleContent.Berserker), Id(ToggleContent.BladeFocus), Id(ToggleContent.Guard) });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(TogglesOf(sim, sim.FindCharacter("a")), Is.EqualTo(new[] { (ToggleContent.Guard, false) }));
            var dropped = new[] { ToggleContent.Berserker, ToggleContent.BladeFocus };
            Assert.That(report.Warnings.Skip(1), Is.EqualTo(dropped.Select(key => $"Character 'a' has skill {Id(key)} switched on, which is on no slot of its skill bar; it is switched off.")), "after the bar's own warning");
        }

        /// <summary>A toggle is never looped: a slot saved looped (the skill became a toggle since) stays on the bar, unlooped.</summary>
        [Test]
        public void LoopedToggle_LoadsUnlooped()
        {
            var content = new ToggleContent().Create();
            var save = SaveOf(world => world.SetSkillBarSlot(HireWithToggles(world), 4, ToggleContent.Guard, null, false), content);
            save.Characters.Single().SkillBar.Single(slot => slot.Slot == 4).IsLooped = true;

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(sim.EntityManager.GetBuffer<SkillBarSlot>(sim.FindCharacter("a"))[4], Is.EqualTo(new SkillBarSlot { SkillId = new ContentId(ToggleContent.Guard) }));
            Assert.That(report.Warnings, Is.EqualTo(new[] { "Character 'a' skill bar slot 4 loops a toggle; it is loaded unlooped." }));
        }

        [TestCase(-5, 0)]
        [TestCase(150, 100)]
        public void Load_ManaThresholdOutOfRange_ClampedWithWarning(int saved, int loaded)
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters.Single().ManaThresholdPercent = saved;

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.EqualTo(new[] { $"Character 'a' has a mana threshold of {saved}%; it is loaded as {loaded}%." }));
            Assert.That(sim.EntityManager.GetComponentData<ManaThreshold>(sim.FindCharacter("a")).Percent, Is.EqualTo(loaded));
        }

        [Test]
        public void Appearance_SavedAndLoaded()
        {
            var look = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_topknot"), Beard = new ContentId("beard_mustache"), Skin = new ContentId("skin_tan") };
            var save = SaveOf(world =>
            {
                world.Hire("a", "warrior", look);
            });
            var record = save.Characters.Single();
            Assert.That(record.Body, Is.EqualTo(BodyType.Male));
            Assert.That(record.Hair, Is.EqualTo(Id("hair_topknot")));
            Assert.That(record.Beard, Is.EqualTo(Id("beard_mustache")));
            Assert.That(record.Skin, Is.EqualTo(Id("skin_tan")));
            Assert.That(_serializer.Serialize(save), Does.Contain("\"Male\""), "the body is written as a name");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("a")), Is.EqualTo(look));
        }

        /// <summary>A save written before appearance was kept: the male body, the first hairstyle and skin tone, no beard, no warning.</summary>
        [Test]
        public void OldSave_NoAppearance_LoadsFirstOptions()
        {
            var save = SaveOf(world =>
            {
                world.Hire("a", "warrior", new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_dark") });
            });
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            foreach (var character in olderJson[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                Assert.That(character.Remove(nameof(CharacterRecord.Body)), Is.True);
                Assert.That(character.Remove(nameof(CharacterRecord.Hair)), Is.True);
                Assert.That(character.Remove(nameof(CharacterRecord.Beard)), Is.True);
                Assert.That(character.Remove(nameof(CharacterRecord.Skin)), Is.True);
            }

            using var sim = LoadedWorld(olderJson.ToString(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var expected = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") };
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("a")), Is.EqualTo(expected));
        }

        /// <summary>An unknown body or an option that no longer exists loads as that part's default (no beard for a beard), with a warning each.</summary>
        [Test]
        public void Load_UnknownAppearanceOption_DefaultWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var record = save.Characters.Single();
            record.Body = (BodyType)7;
            record.Hair = Id("hair_gone");
            record.Beard = Id("beard_gone");
            record.Skin = Id("skin_gone");

            // Not through JSON: the serializer refuses an undefined body name; the loader takes any SaveGame.
            using var sim = new SimTestWorld(ticks: 1);
            var report = _loader.Load(sim.World, save);

            Assert.That(report.Warnings.Count, Is.EqualTo(4));
            var expected = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") };
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("a")), Is.EqualTo(expected));
        }

        [Test]
        public void Load_FemaleWithBeard_NoBeardWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var record = save.Characters.Single();
            record.Body = BodyType.Female;
            record.Hair = Id("hair_long");
            record.Beard = Id("beard_full");
            record.Skin = Id("skin_fair");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            var expected = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_fair") };
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("a")), Is.EqualTo(expected));
        }

        /// <summary>
        /// Decision 57, Review Focus 1 (M5b2): a saved hairstyle of the other body (a save from before M5b2) loads as the
        /// body's first, with a warning naming the character and the hairstyle.
        /// </summary>
        [TestCase(BodyType.Female, "hair_short", "hair_long")]
        [TestCase(BodyType.Male, "hair_tail", "hair_short")]
        public void Load_HairOfOtherBody_BodyFirstWarned(BodyType body, string savedHair, string loadedHair)
        {
            var save = SaveOf(world => world.Hire("Ann", "warrior"));
            var record = save.Characters.Single();
            record.Body = body;
            record.Hair = Id(savedHair);
            record.Beard = 0;
            record.Skin = Id("skin_fair");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            Assert.That(report.Warnings[0], Does.Contain("'Ann'").And.Contain(Id(savedHair).ToString()).And.Contain("not one of its body's"));
            var expected = new Appearance { Body = body, Hair = new ContentId(loadedHair), Skin = new ContentId("skin_fair") };
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("Ann")), Is.EqualTo(expected));
        }

        [Test]
        public void Load_UnknownHair_BodyFirstWarned()
        {
            var save = SaveOf(world => world.Hire("Ann", "warrior"));
            var record = save.Characters.Single();
            record.Body = BodyType.Female;
            record.Hair = Id("hair_gone");
            record.Beard = 0;
            record.Skin = Id("skin_fair");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            Assert.That(report.Warnings[0], Does.Contain("'Ann'").And.Contain("unknown hairstyle"));
            var expected = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_fair") };
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("Ann")), Is.EqualTo(expected), "the women's first");
        }

        /// <summary>Review Focus 1 (M5b2): a female character saved with no hairstyle gets the women's first, silently.</summary>
        [Test]
        public void Load_NoHair_FemaleBody_WomensFirst_NoWarning()
        {
            var save = SaveOf(world => world.Hire("Ann", "warrior"));
            var record = save.Characters.Single();
            record.Body = BodyType.Female;
            record.Hair = 0;
            record.Beard = 0;
            record.Skin = Id("skin_fair");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var expected = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_fair") };
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("Ann")), Is.EqualTo(expected));
        }

        /// <summary>Decision 57: an unknown body loads as the male body, so a women's hairstyle then gets the other-body warning.</summary>
        [Test]
        public void Load_UnknownBody_FemaleHair_MaleFirstWarned()
        {
            var save = SaveOf(world => world.Hire("Ann", "warrior"));
            var record = save.Characters.Single();
            record.Body = (BodyType)7;
            record.Hair = Id("hair_braids");
            record.Beard = 0;
            record.Skin = Id("skin_fair");

            // Not through JSON: the serializer refuses an undefined body name; the loader takes any SaveGame.
            using var sim = new SimTestWorld(ticks: 1);
            var report = _loader.Load(sim.World, save);

            Assert.That(report.Warnings.Count, Is.EqualTo(2));
            Assert.That(report.Warnings[0], Does.Contain("unknown body"));
            Assert.That(report.Warnings[1], Does.Contain("'Ann'").And.Contain("not one of its body's"));
            var expected = new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_fair") };
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(sim.FindCharacter("Ann")), Is.EqualTo(expected));
        }

        [Test]
        public void TargetMode_SavedAndLoaded()
        {
            var save = SaveOf(world => world.SetGroupTargetMode(world.CreateGroup(world.Hire("a", "warrior")), GroupTargetMode.Spread));
            Assert.That(save.Groups.Single().TargetMode, Is.EqualTo(GroupTargetMode.Spread));
            Assert.That(_serializer.Serialize(save), Does.Contain("\"Spread\""), "written as a name");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<GroupTactics>(GroupOf(sim, "a")).Mode, Is.EqualTo(GroupTargetMode.Spread));
        }

        [Test]
        public void OldSave_WithoutTargetMode_LoadsDefend()
        {
            var save = SaveOf(world => world.SetGroupTargetMode(world.CreateGroup(world.Hire("a", "warrior")), GroupTargetMode.Focus));
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            foreach (var group in olderJson[nameof(SaveGame.Groups)]!.Children<JObject>())
            {
                Assert.That(group.Remove(nameof(GroupRecord.TargetMode)), Is.True);
            }

            using var sim = LoadedWorld(olderJson.ToString(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<GroupTactics>(GroupOf(sim, "a")).Mode, Is.EqualTo(GroupTargetMode.Defend));
        }

        [Test]
        public void ReorderedAndMovedMembers_RoundTripInOrder()
        {
            var save = SaveOf(world =>
            {
                var (a, b, c) = (world.Hire("a", "warrior"), world.Hire("b", "warrior"), world.Hire("c", "warrior"));
                var first = world.CreateGroup(a, b);
                var second = world.CreateGroup(c);
                world.MoveMember(a, second);
                world.Reorder(second, a, c);
                world.MoveMember(b, second);
            });
            Assert.That(save.Groups.Count, Is.EqualTo(1), "precondition: the first group emptied");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var members = sim.EntityManager.GetBuffer<GroupMemberEntry>(GroupOf(sim, "a")).AsNativeArray().ToArray().Select(member => member.Character);
            Assert.That(members, Is.EqualTo(new[] { sim.FindCharacter("a"), sim.FindCharacter("c"), sim.FindCharacter("b") }));
        }

        /// <summary>Saved on its way to its group; after the load nobody is on the way and it stands with the others.</summary>
        [Test]
        public void JoinedMemberOnItsWay_RoundTripWithItsGroup()
        {
            var save = SaveOf(world =>
            {
                world.DisableDecisions();
                var (a, b) = (world.Hire("a", "warrior"), world.Hire("b", "warrior"));
                var group = world.CreateGroup(b);
                world.SendGroup(group, "arena");
                world.Teleport(b, new float2(8.5f, 8.5f));
                world.MoveMember(a, group);
                Assert.That(world.EntityManager.IsComponentEnabled<Rejoining>(a), Is.True, "precondition: on its way");
            });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            var (joined, other) = (sim.FindCharacter("a"), sim.FindCharacter("b"));
            var members = sim.EntityManager.GetBuffer<GroupMemberEntry>(GroupOf(sim, "a")).AsNativeArray().ToArray().Select(member => member.Character);
            Assert.That(members, Is.EqualTo(new[] { other, joined }));
            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, "a")).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(joined), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(joined), Is.False);
        }

        [Test]
        public void GroupName_RoundTrip()
        {
            var save = SaveOf(world => world.Rename(world.CreateGroup(world.Hire("a", "warrior")), "Wolves"));
            Assert.That(save.Groups.Single().Name, Is.EqualTo("Wolves"));

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(NameOf(sim, "a"), Is.EqualTo("Wolves"));
        }

        /// <summary>Names are given in the save's group order; a name another group of the save has is not given again.</summary>
        [Test]
        public void OldSave_NoGroupNames_LoadsDefaultsInOrder()
        {
            var save = SaveOf(world =>
            {
                foreach (string name in new[] { "a", "b", "c" })
                {
                    world.CreateGroup(world.Hire(name, "warrior"));
                }
            });
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            var groups = olderJson[nameof(SaveGame.Groups)]!.Children<JObject>().ToArray();
            Assert.That(groups.All(group => group.Remove(nameof(GroupRecord.Name))), Is.True);

            using (var sim = LoadedWorld(olderJson.ToString(), out var report))
            {
                Assert.That(report.Warnings, Is.Empty);
                Assert.That((NameOf(sim, "a"), NameOf(sim, "b"), NameOf(sim, "c")), Is.EqualTo(("Group 1", "Group 2", "Group 3")));
            }

            groups[1][nameof(GroupRecord.Name)] = " ";
            groups[2][nameof(GroupRecord.Name)] = "Group 1";
            using (var sim = LoadedWorld(olderJson.ToString(), out var report))
            {
                Assert.That(report.Warnings, Is.Empty);
                Assert.That((NameOf(sim, "a"), NameOf(sim, "b"), NameOf(sim, "c")), Is.EqualTo(("Group 2", "Group 3", "Group 1")));
            }
        }

        /// <summary>A save from before the skill bar grew: its slots keep their places and the new ones are empty.</summary>
        [Test]
        public void OldSave_ShorterBar_LoadsPaddedToSlotCount()
        {
            var save = SaveOf(world => world.SetSkillBarSlot(world.Hire("a", "warrior"), 7, "battle_cry", null, isLooped: true));
            // A save holds only the filled slots, so one from an 8-slot bar is one with every index below 8.
            Assert.That(save.Characters.Single().SkillBar.Select(slot => slot.Slot), Is.Not.Empty.And.All.LessThan(8), "precondition: an 8-slot bar's save");
            using var sim = new SimTestWorld(ticks: 1);

            var report = _loader.Load(sim.World, save);

            Assert.That(report.Warnings, Is.Empty);
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(sim.FindCharacter("a"));
            Assert.That(bar.Length, Is.EqualTo(30));
            for (int i = 0; i < bar.Length; i++)
            {
                Assert.That(bar[i].SkillId, Is.EqualTo(i == 7 ? new ContentId("battle_cry") : default), $"slot {i}");
                Assert.That(bar[i].ItemId.IsNone, Is.True, $"slot {i}");
                Assert.That(bar[i].IsLooped, Is.EqualTo(i == 7), $"slot {i}");
            }
        }

        /// <summary>
        /// The serializer already refuses an integer or an unknown name in the JSON; the loader takes any SaveGame, so it
        /// checks the value itself.
        /// </summary>
        [Test]
        public void Load_UnknownTargetMode_DefendWithWarning()
        {
            var save = SaveOf(world => world.CreateGroup(world.Hire("a", "warrior")));
            save.Groups.Single().TargetMode = (GroupTargetMode)7;
            using var sim = new SimTestWorld();
            sim.Tick();

            var report = _loader.Load(sim.World, save);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<GroupTactics>(GroupOf(sim, "a")).Mode, Is.EqualTo(GroupTargetMode.Defend));
        }

        /// <summary>As for the target mode: the loader takes any SaveGame, so it checks the control mode itself.</summary>
        [Test]
        public void Load_UnknownControlMode_AutoWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters.Single().Control = (ControlMode)5;
            using var sim = new SimTestWorld();
            sim.Tick();

            var report = _loader.Load(sim.World, save);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<Control>(sim.FindCharacter("a")).Mode, Is.EqualTo(ControlMode.Auto));
        }

        /// <summary>A distance of 3, set while that was the minimum, in the game whose minimum is 5 now: no repair, so no warning.</summary>
        [Test]
        public void SearchRadius_BelowRaisedMinimum_SilentlyRaised()
        {
            var save = SaveOf(world => world.SetSearchRadius(world.Hire("a", "warrior"), 3f));
            Assert.That(save.Characters.Single().SearchRadius, Is.EqualTo(3f), "precondition");
            using var sim = new SimTestWorld(ticks: 1);
            var rules = sim.GetSingleton<DecisionRules>();
            rules.MinSearchRadius = 5f;
            sim.SetSingleton(rules);

            var report = _loader.Load(sim.World, _serializer.Deserialize(_serializer.Serialize(save)));

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<SearchRadius>(sim.FindCharacter("a")).Value, Is.EqualTo(5f));
            Assert.That(_writer.Write(sim.World).Characters.Single().SearchRadius, Is.EqualTo(5f), "the next save");
        }

        [Test]
        public void SearchRadius_Negative_ClampedWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters.Single().SearchRadius = -1f;

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            float expected = sim.GetSingleton<DecisionRules>().MinSearchRadius;
            Assert.That(sim.EntityManager.GetComponentData<SearchRadius>(sim.FindCharacter("a")).Value, Is.EqualTo(expected));
        }

        [Test]
        public void SearchRadius_AboveMaximum_ClampedWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters.Single().SearchRadius = 5000f;

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            float expected = sim.GetSingleton<DecisionRules>().MaxSearchRadius;
            Assert.That(sim.EntityManager.GetComponentData<SearchRadius>(sim.FindCharacter("a")).Value, Is.EqualTo(expected));
        }

        [Test]
        public void Load_OlderSaveWithoutFallen_NobodyFallen()
        {
            var olderJson = JObject.Parse(_serializer.Serialize(SaveWithFallenMember()));
            foreach (var character in olderJson[nameof(SaveGame.Characters)]!.Children<JObject>())
            {
                Assert.That(character.Remove(nameof(CharacterRecord.IsFallen)), Is.True);
                Assert.That(character.Remove(nameof(CharacterRecord.FallenTicks)), Is.True);
            }

            using var sim = LoadedWorld(olderJson.ToString(), out var report);
            sim.DisableDecisions();
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            foreach (string name in new[] { "a", "b" })
            {
                var character = sim.FindCharacter(name);
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.False);
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(character), Is.True, $"{name} went back in");
            }
        }

        /// <summary>
        /// A group saved with every member dead loads in its location like any other (Yura, 2026-12-08): no warning, both
        /// stay dead with their waits kept, and their bodies lie at the entry in the group's formation, in member order
        /// (a on the entry spot, b on the next); the group is watched again.
        /// </summary>
        [Test]
        public void Load_AllFallen_StaysInLocation_BodiesAtEntry()
        {
            var save = SaveWithFallenMember();
            var living = save.Characters.Single(character => character.Name == "b");
            living.IsFallen = true;
            living.FallenTicks = 1;

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);
            sim.DisableDecisions();
            sim.AssertNoBodyLeaks();
            sim.Tick();
            sim.AssertNoBodyLeaks();
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            var group = GroupOf(sim, "a");
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(group), "watched again");
            var a = sim.FindCharacter("a");
            var b = sim.FindCharacter("b");
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(a).Tick, Is.EqualTo(save.Tick - 3));
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(b).Tick, Is.EqualTo(save.Tick - 1));
            Assert.That(sim.Bodies().Length, Is.EqualTo(2));
            var entry = sim.ToWorld("arena", new float2(1.5f, 1.5f));
            var aBody = sim.EntityManager.GetComponentData<Fallen>(a).Body;
            var bBody = sim.EntityManager.GetComponentData<Fallen>(b).Body;
            Assert.That(math.distance(sim.EntityManager.GetComponentData<LocalTransform>(aBody).Position.xy, entry), Is.LessThan(0.01f), "a lies on the entry spot");
            float spacing = 2f * BodyRadiusOf(sim, "warrior") + sim.GetSingleton<MovementRules>().FormationGap;
            Assert.That(math.distance(sim.EntityManager.GetComponentData<LocalTransform>(bBody).Position.xy, entry), Is.InRange(spacing - 0.001f, spacing * math.SQRT2 + 0.001f), "b on the first ring");
            foreach (var character in new[] { a, b })
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.True);
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(character), Is.False, "no unit");
            }

            sim.AssertNoBodyLeaks();
            var again = _writer.Write(sim.World);
            Assert.That(again.Groups.Single().LocationId, Is.EqualTo(Id("arena")), "saved in its location again");
        }

        /// <summary>
        /// A group saved "in" the hub location (a pending send to the hub is written as is) is repaired like one saved in an
        /// unknown location: it stays in the hub, its dead member loads living, one warning for the group that names the
        /// member (it is not warned about again), and no body anywhere.
        /// </summary>
        [Test]
        public void Load_GroupSavedInHub_MembersLiving()
        {
            var save = SaveWithFallenMember();
            save.Groups.Single().LocationId = Id("hub");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);
            sim.Tick(2);

            Assert.That(report.Warnings.Count, Is.EqualTo(1), string.Join("; ", report.Warnings));
            Assert.That(report.Warnings[0], Does.Contain("the village"));
            Assert.That(report.Warnings[0], Does.Contain("'a'"), "the fallen member is named once, in the group's warning");
            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, "a")).Location, Is.EqualTo(Entity.Null));
            foreach (string name in new[] { "a", "b" })
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(sim.FindCharacter(name)), Is.False);
            }

            Assert.That(sim.Bodies(), Is.Empty);
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// A group saved in a location that no longer exists stays in the hub: its dead member loads living, one warning for
        /// the group names the location and the member (it is not warned about again), and no body anywhere.
        /// </summary>
        [Test]
        public void Load_GroupSavedInUnknownLocation_StaysInHubMembersLiving()
        {
            var save = SaveWithFallenMember();
            save.Groups.Single().LocationId = Id("removed_location");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);
            sim.Tick(2);

            Assert.That(report.Warnings.Count, Is.EqualTo(1), string.Join("; ", report.Warnings));
            Assert.That(report.Warnings[0], Does.Contain("unknown location"));
            Assert.That(report.Warnings[0], Does.Contain("'a'"), "the fallen member is named once, in the group's warning");
            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, "a")).Location, Is.EqualTo(Entity.Null));
            foreach (string name in new[] { "a", "b" })
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(sim.FindCharacter(name)), Is.False);
            }

            Assert.That(sim.Bodies(), Is.Empty);
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// Saved in the tick of its entry or later in the run: the key stays spent, and the group is in the village alive, a dead
        /// member too, without a warning. It is watched there, not sent in again.
        /// </summary>
        [Test]
        public void Load_GroupSavedInABossLocation_HomeAlive_KeySpent([Values] bool hasDead)
        {
            var content = new TestContent().CreateWithDen();
            var save = SaveOf(
                world =>
                {
                    EnterDen(world);
                    if (hasDead)
                    {
                        world.RequestDamage(world.FindCharacter("a"), 100_000);
                        world.Tick();
                    }
                },
                content);
            Assert.That((save.Groups.Single().LocationId, save.Characters.Count(character => character.IsFallen)), Is.EqualTo((Id(TestContent.Den), hasDead ? 1 : 0)), "precondition");

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            AssertHome(sim, "a", "b");
            Assert.That(sim.CountOf(sim.Stash, TestContent.DenKey), Is.EqualTo(1), "one of two spent");
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(GroupOf(sim, "a")));
            Assert.That(sim.GetSingleton<LastRunStart>().Tick, Is.Zero, "nobody went in");
            sim.AssertNoBodyLeaks();
        }

        /// <summary>A send that waits when the game is saved has taken no key yet.</summary>
        [Test]
        public void Load_GroupOnItsWayIntoABossLocation_Home_KeyKept()
        {
            var content = new TestContent().CreateWithDen();
            var save = SaveOf(
                world =>
                {
                    var group = world.CreateGroup(world.Hire("a", "warrior"));
                    world.Give(world.Stash, TestContent.DenKey, 1);
                    world.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId(TestContent.Den) });
                },
                content);
            Assert.That(save.Groups.Single().LocationId, Is.EqualTo(Id(TestContent.Den)), "precondition");

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            AssertHome(sim, "a");
            Assert.That(sim.CountOf(sim.Stash, TestContent.DenKey), Is.EqualTo(1));
        }

        /// <summary>The save from before an entry has both the group and the key.</summary>
        [Test]
        public void Load_SavedBeforeAnEntry_GroupAndKeyThere()
        {
            var content = new TestContent().CreateWithDen();
            var save = SaveOf(
                world =>
                {
                    world.CreateGroup(world.Hire("a", "warrior"));
                    world.Give(world.Stash, TestContent.DenKey, 1);
                },
                content);

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);
            sim.SendGroup(GroupOf(sim, "a"), TestContent.Den);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, "a")).Location, Is.EqualTo(sim.GetLocation(TestContent.Den)));
        }

        /// <summary>A group that is brought home stands in the village, so it is open, and nobody is told of a repair.</summary>
        [Test]
        public void Load_GroupSavedInABossLocation_HubClosed_OpenedWithoutAWarning()
        {
            var content = new TestContent().CreateWithDen();
            var save = SaveOf(EnterDen, content);
            save.OpenedLocations = new List<int> { Id(TestContent.Den) };

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.OpenOf("hub", "arena", TestContent.Den), Is.EqualTo(new[] { "hub", TestContent.Den }));
        }

        /// <summary>A quest that came to open a location after it was completed opens it at the load; one not completed doesn't.</summary>
        [Test]
        public void Load_CompletedQuestsLocations_Open_WithoutAWarning([Values] bool isCompleted)
        {
            var content = new TestContent().CreateWithDen();
            content.Quests[0].OpensLocations.Add(TestContent.Den);
            var save = SaveOf(world => world.Hire("a", "warrior"), content);
            save.OpenedLocations = new List<int> { Id("hub") };
            if (isCompleted)
            {
                save.CompletedQuests.Add(Id(content.Quests[0].Key));
            }

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.OpenOf("hub", "arena", TestContent.Den), Is.EqualTo(isCompleted ? new[] { "hub", TestContent.Den } : new[] { "hub" }));
        }

        [Test]
        public void Load_FallenInThePool_LoadedLivingWithWarning()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].IsFallen = true;

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings.Count, Is.EqualTo(1));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(sim.FindCharacter("a")), Is.False);
        }

        /// <summary>
        /// Two groups in the field, the second watched: it is watched again after a load, and a save written right after
        /// the load (before the observe request is handled) keeps it.
        /// </summary>
        [Test]
        public void RoundTrip_WatchedGroup_WatchedAgain()
        {
            string json;
            using (var original = new SimTestWorld())
            {
                original.SendGroup(original.CreateGroup(original.Hire("a", "warrior")), "field");
                var watched = original.CreateGroup(original.Hire("b", "warrior"));
                original.SendGroup(watched, "field");
                original.Observe(watched);
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedWorld(json, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var reloaded = _writer.Write(sim.World);
            reloaded.NextPersistentId = _serializer.Deserialize(json).NextPersistentId;
            Assert.That(_serializer.Serialize(reloaded), Is.EqualTo(json));
            sim.Tick();
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(GroupOf(sim, "b")));
        }

        /// <summary>
        /// A save from before the watched group was kept: the group with the lowest id among those out in a location is
        /// watched, whatever the order of the records; a hub group with an even lower id is passed over.
        /// </summary>
        [Test]
        public void Load_OlderSaveWithoutWatchedGroup_WatchesFirstGroupInALocation()
        {
            var save = SaveOf(world =>
            {
                world.CreateGroup(world.Hire("a", "warrior"));
                world.SendGroup(world.CreateGroup(world.Hire("b", "warrior")), "field");
                world.SendGroup(world.CreateGroup(world.Hire("c", "warrior")), "field");
            });
            save.Groups.Reverse();
            var olderJson = JObject.Parse(_serializer.Serialize(save));
            Assert.That(olderJson.Remove(nameof(SaveGame.ObservedGroupId)), Is.True);

            using var sim = LoadedWorld(olderJson.ToString(), out var report);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(GroupOf(sim, "b")));
        }

        [Test]
        public void Load_WatchedGroupNotLoaded_WatchesFirstGroupInALocationWithWarning()
        {
            var save = SaveOf(world => world.SendGroup(world.CreateGroup(world.Hire("a", "warrior")), "field"));
            save.ObservedGroupId = 999;

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);
            sim.Tick();

            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(GroupOf(sim, "a")));
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        /// <summary>The watched group is kept wherever it is: a group in the field doesn't take over from a watched hub group.</summary>
        [Test]
        public void Load_WatchedGroupInTheHub_StaysWatched()
        {
            var save = SaveOf(world =>
            {
                world.SendGroup(world.CreateGroup(world.Hire("a", "warrior")), "field");
                world.Observe(world.CreateGroup(world.Hire("b", "warrior")));
            });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(GroupOf(sim, "b")));
        }

        [Test]
        public void Load_NoGroupInALocation_WatchesNothing()
        {
            var save = SaveOf(world => world.CreateGroup(world.Hire("a", "warrior")));

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(sim.CountEntitiesWith<ObserveGroupRequest>(), Is.Zero);
            sim.Tick();
            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Load_AllocatorContinuesAfterLoadedIds()
        {
            string json;
            using (var original = _states.CreateFullState(out _, out _, out _, out _))
            {
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedWorld(json, out _);
            var hired = sim.Hire("c", "warrior");

            var ids = AllPersistentIds(sim);
            Assert.That(ids, Is.Unique);
            Assert.That(sim.EntityManager.GetComponentData<PersistentId>(hired).Value, Is.EqualTo(ids.Max()));
        }

        [Test]
        public void Load_UnknownContent_SkippedWithWarnings()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].Inventory.Add(new ItemSlotRecord { Slot = 0, ItemId = 999, Count = 1 });
            save.Characters.Add(new CharacterRecord { Id = 500, Name = "ghost", ClassId = 999, Level = 1 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.FindCharacter("a"))[0].IsEmpty, Is.True);
            Assert.That(report.Warnings.Count, Is.EqualTo(2));
        }

        /// <summary>
        /// A save that names an item by a former key, wherever a save names one, loads the item that took it over, with its
        /// count, its upgrades and its lock, and without a warning.
        /// </summary>
        [Test]
        public void Load_FormerKeys_LoadAsTheItemThatTookOver()
        {
            const ulong worn = 900;
            const ulong sold = 901;
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "iron_sword").FormerKeys.Add("old_sword");
            content.Items.Find(item => item.Key == "heal_potion").FormerKeys.Add("old_potion");
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var hero = save.Characters[0];
            hero.Equipment.Clear();
            hero.Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id("old_sword"), InstanceId = worn, IsLocked = true });
            hero.Inventory.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("old_potion"), Count = 3 });
            hero.SkillBar.Clear();
            hero.SkillBar.Add(new SkillBarSlotRecord { Slot = 5, ItemId = Id("old_potion"), IsLooped = true });
            save.Stash.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("old_sword"), Count = 1, IsLocked = true });
            save.Buyback.Add(new BuybackRecord { ItemId = Id("old_sword"), Count = 1, InstanceId = sold, Price = 7 });
            save.Instances.Add(new ItemInstanceRecord { Id = worn, ItemId = Id("old_sword"), EnhancementLevel = 3 });
            save.Instances.Add(new ItemInstanceRecord { Id = sold, ItemId = Id("old_sword"), EnhancementLevel = 2 });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var character = sim.FindCharacter("a");
            var sword = new ContentId("iron_sword");
            var potion = new ContentId("heal_potion");
            var held = sim.EntityManager.GetBuffer<EquipmentSlot>(character)[0];
            Assert.That((held.ItemId, held.IsLocked), Is.EqualTo((sword, true)));
            AssertInstance(sim, held.Instance, sword, 3);
            var carried = sim.EntityManager.GetBuffer<InventorySlot>(character)[0];
            Assert.That((carried.ItemId, carried.Count), Is.EqualTo((potion, 3)));
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character)[5];
            Assert.That((bar.ItemId, bar.IsLooped), Is.EqualTo((potion, true)));
            var stashed = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash)[0];
            Assert.That((stashed.ItemId, stashed.Count, stashed.IsLocked), Is.EqualTo((sword, 1, true)));
            var sale = sim.BuybackList.Single();
            Assert.That((sale.ItemId, sale.Price), Is.EqualTo((sword, 7L)));
            AssertInstance(sim, sale.Instance, sword, 2);
        }

        /// <summary>
        /// An item once on the bar stays there once: beside its successor a slot of a former key goes, wherever it stands, and of
        /// two former keys the first stays. No warning; a bar that repeats an item itself still warns.
        /// </summary>
        [Test]
        public void Load_FormerKeyBesideItsSuccessor_OnTheBarOnce([Values("heal_potion", "older_potion")] string other, [Values] bool isFormerFirst)
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "heal_potion").FormerKeys.AddRange(new[] { "old_potion", "older_potion" });
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var bar = save.Characters[0].SkillBar;
            bar.Clear();
            var (first, second) = isFormerFirst ? ("old_potion", other) : (other, "old_potion");
            bar.Add(new SkillBarSlotRecord { Slot = 5, ItemId = Id(first) });
            bar.Add(new SkillBarSlotRecord { Slot = 6, ItemId = Id(second) });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            int kept = isFormerFirst && other == "heal_potion" ? 6 : 5;
            var slots = sim.EntityManager.GetBuffer<SkillBarSlot>(sim.FindCharacter("a")).AsNativeArray().ToArray();
            Assert.That(slots.Select((slot, index) => (slot.ItemId, Index: index)).Where(slot => !slot.ItemId.IsNone), Is.EqualTo(new[] { (new ContentId("heal_potion"), kept) }));

            bar.Clear();
            bar.Add(new SkillBarSlotRecord { Slot = 5, ItemId = Id("heal_potion") });
            bar.Add(new SkillBarSlotRecord { Slot = 6, ItemId = Id("heal_potion") });
            using var repeated = LoadedWorld(_serializer.Serialize(save), content, out var repeatedReport);
            Assert.That(repeatedReport.Warnings.Count, Is.EqualTo(1));
        }

        /// <summary>A healer of a save from before the wands went (Yura, 2026-12-28) holds a Wooden staff, as do its bag and the stash, and still heals.</summary>
        [Test]
        public void OldSave_WoodenWand_IsAWoodenStaff_HealerHeals()
        {
            var content = new ShippedContent().CreateOnTestMaps(1000);
            var save = SaveOf(world =>
            {
                world.Tick();
                world.Gold = 1_000_000;
                world.Hire("a", "warrior");
                world.SendGroup(world.CreateGroup(world.Hire("healer", HealerContent.Healer), world.FindCharacter("a")), "arena");
            }, content);
            var saved = save.Characters.Single(character => character.Name == "healer");
            int mainHand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            saved.Equipment.RemoveAll(slot => slot.Slot == mainHand);
            saved.Equipment.Add(new EquipmentSlotRecord { Slot = mainHand, ItemId = Id("wooden_wand") });
            saved.Inventory.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("wooden_wand"), Count = 1 });
            save.Stash.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("wooden_wand"), Count = 1 });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var healer = sim.FindCharacter("healer");
            var staff = new ContentId("wooden_staff");
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(healer)[mainHand].ItemId, Is.EqualTo(staff));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(healer)[0].ItemId, Is.EqualTo(staff));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash)[0].ItemId, Is.EqualTo(staff));
            sim.Tick(2);
            sim.EntityManager.SetHealth(sim.FindCharacter("a"), 10);
            Assert.That(sim.SkillsSwung(healer, 30), Has.Member(new ContentId(HealerContent.Heal)));
        }

        /// <summary>The fang's shield gave way to the boarhide one: one in the stash, in a bag, in a hand or sold is the new one, and comes back for the price it was sold for.</summary>
        [Test]
        public void OldSave_FangShield_IsABoarhideShield()
        {
            const int soldFor = 777;
            var content = new ShippedContent().Create();
            var save = SaveOf(world => world.Hire("a", "warrior"), content);
            save.Gold = 1000;
            save.Stash.Clear();
            var hero = save.Characters[0];
            int offHand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand);
            hero.Equipment.RemoveAll(slot => slot.Slot == offHand);
            hero.Equipment.Add(new EquipmentSlotRecord { Slot = offHand, ItemId = Id("fang_shield") });
            hero.Inventory.Clear();
            hero.Inventory.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("fang_shield"), Count = 1 });
            save.Stash.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("fang_shield"), Count = 1 });
            save.Buyback.Add(new BuybackRecord { ItemId = Id("fang_shield"), Count = 1, Price = soldFor });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var character = sim.FindCharacter("a");
            var shield = new ContentId("boarhide_shield");
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(character)[offHand].ItemId, Is.EqualTo(shield), "in the hand");
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(character)[0].ItemId, Is.EqualTo(shield), "in the bag");
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash)[0].ItemId, Is.EqualTo(shield), "in the stash");
            Assert.That(sim.BuybackList.Select(sale => (sale.ItemId, sale.Price)), Is.EqualTo(new[] { (shield, (long)soldFor) }), "sold");

            sim.Buyback(0);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That((sim.Gold, sim.CountOf(sim.Stash, "boarhide_shield")), Is.EqualTo((1000L - soldFor, 2)));
        }

        [Test]
        public void Load_ItemsThatLostTheirSlot_MovedToStash()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var hero = save.Characters[0];
            hero.Equipment.Add(new EquipmentSlotRecord { Slot = 2, ItemId = new ContentId("iron_sword").Value, IsLocked = true });
            hero.Inventory.Add(new ItemSlotRecord { Slot = 99, ItemId = new ContentId("rat_tail").Value, Count = 3, IsLocked = true });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var stash = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray();
            Assert.That(stash.Select(slot => (slot.ItemId, slot.Count, slot.IsLocked)), Is.EqualTo(new[] { (new ContentId("rat_tail"), 3, true), (new ContentId("iron_sword"), 1, true) }), "each keeps its lock");
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"))[2].IsEmpty, Is.True);
            Assert.That(report.Warnings.Count, Is.EqualTo(2));
        }

        /// <summary>
        /// A save from before the cloak slot (eleven slots, indices 0–10) loads with every item where it was and the
        /// appended cloak slot empty, without a warning: slots are only appended, so no saved index moves.
        /// </summary>
        [Test]
        public void OldSave_ElevenSlots_LoadsWithEmptyCloak()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var hero = save.Characters[0];
            hero.Equipment.Clear();
            hero.Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id("rusty_sword") });
            hero.Equipment.Add(new EquipmentSlotRecord { Slot = 2, ItemId = Id("leather_cap") });
            hero.Equipment.Add(new EquipmentSlotRecord { Slot = 7, ItemId = Id("copper_ring") });
            Assert.That(hero.Equipment.Max(slot => slot.Slot), Is.LessThan(11), "precondition: only the old slots");

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var layout = default(EquipmentLayout);
            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a")).AsNativeArray().ToArray();
            Assert.That(equipment, Has.Length.EqualTo(12));
            Assert.That(equipment[0].ItemId, Is.EqualTo(new ContentId("rusty_sword")));
            Assert.That(equipment[2].ItemId, Is.EqualTo(new ContentId("leather_cap")));
            Assert.That(equipment[7].ItemId, Is.EqualTo(new ContentId("copper_ring")));
            int cloak = layout.SlotOf(EquipmentSlotKind.Cloak);
            Assert.That(equipment[cloak].Kind, Is.EqualTo(EquipmentSlotKind.Cloak));
            Assert.That(equipment[cloak].IsEmpty, Is.True, "the new cloak slot is empty");
            Assert.That(report.Warnings, Is.Empty);
        }

        [Test]
        public void Load_OversizeStack_RestMovedToStash()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].Inventory.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("heal_potion"), Count = 50 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.FindCharacter("a"))[0].Count, Is.EqualTo(20));
            Assert.That(StashCounts(sim), Is.EqualTo(new[] { 20, 10 }));
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void Load_CorruptHugeCount_OnlyBoundedStacksReachTheStash()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].Inventory.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("heal_potion"), Count = 2_000_000_000 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.FindCharacter("a"))[0].Count, Is.EqualTo(20));
            Assert.That(StashCounts(sim), Is.EqualTo(Enumerable.Repeat(20, 100)));
            Assert.That(report.Warnings.Single(), Does.Contain("corrupt"));
        }

        [Test]
        public void Load_OversizeBuybackEntry_ClampedToMaxStack()
        {
            var save = SaveOf(world => world.Tick());
            save.Buyback.Add(new BuybackRecord { ItemId = Id("heal_potion"), Count = 50, Price = 100 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(sim.BuybackList.Single().Count, Is.EqualTo(20));
            Assert.That(sim.BuybackList.Single().Price, Is.EqualTo(40), "the price of the 20 items that are left");
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void Load_TwoHandedWeapon_FreesOffHand()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id("great_axe") });
            save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 1, ItemId = Id("wooden_shield"), IsLocked = true });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"));
            Assert.That(equipment[0].ItemId, Is.EqualTo(new ContentId("great_axe")));
            Assert.That(equipment[1].IsEmpty, Is.True);
            Assert.That(equipment[1].IsLocked, Is.False, "the emptied slot keeps no lock");
            var stashed = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash)[0];
            Assert.That((stashed.ItemId, stashed.IsLocked), Is.EqualTo((new ContentId("wooden_shield"), true)), "the shield keeps its lock");
            Assert.That(report.Warnings, Is.EqualTo(new[] { "Character 'a' holds a two-handed weapon; its off-hand item is moved to the stash." }));
        }

        /// <summary>A weapon in the off hand of a character that knows no dual-wield skill goes to the stash, not the full bag.</summary>
        [Test]
        public void Load_OffHandWeaponWithoutSkill_MovedToStash_Warned()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id("rusty_sword") });
            save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 1, ItemId = Id("iron_sword") });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"));
            Assert.That(equipment[0].ItemId, Is.EqualTo(new ContentId("rusty_sword")));
            Assert.That(equipment[1].IsEmpty, Is.True);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash)[0].ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(report.Warnings, Is.EqualTo(new[] { "Character 'a' knows no skill for a weapon in the off hand (Dual wield); its off-hand weapon is moved to the stash." }));
        }

        [Test]
        public void Load_OffHandWeaponWithSkill_Kept()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            save.Characters[0].LearnedSkills.Add(Id("dual_wield"));
            save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id("rusty_sword") });
            save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 1, ItemId = Id("iron_sword") });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter("a"));
            Assert.That(equipment[0].ItemId, Is.EqualTo(new ContentId("rusty_sword")));
            Assert.That(equipment[1].ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.Zero);
            Assert.That(report.Warnings, Is.Empty);
        }

        /// <summary>With the skill too, a weapon that makes no pair leaves the off hand, whether it or the main hand's is none of a pair's.</summary>
        [TestCase("rusty_sword", TestContent.Hatchet)]
        [TestCase(TestContent.Hatchet, "iron_sword")]
        [TestCase(TestContent.Staff, TestContent.Staff)]
        [TestCase(null, TestContent.Hatchet)]
        public void Load_ForbiddenPair_OffHandToStash_Warned(string? main, string off)
        {
            var content = new TestContent().CreateWithAxeAndStaff();
            var offItem = content.Items.Find(item => item.Key == off);
            offItem.Rank = 1;
            offItem.MaxEnhancementLevel = 3;
            offItem.EnhancementModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Attack, Flat = 1 } };
            var save = SaveOf(world => world.Hire("a", "warrior"), content);
            save.Characters[0].LearnedSkills.Add(Id("dual_wield"));
            if (main != null)
            {
                save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id(main) });
            }

            save.Instances.Add(new ItemInstanceRecord { Id = 900, ItemId = Id(off), EnhancementLevel = 3 });
            save.Characters[0].Equipment.Add(new EquipmentSlotRecord { Slot = 1, ItemId = Id(off), InstanceId = 900, IsLocked = true });

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            Assert.That(HandsOf(sim, "a"), Is.EqualTo((main == null ? default : new ContentId(main), default(ContentId))));
            var stashed = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray().Single(slot => !slot.IsEmpty);
            Assert.That((stashed.ItemId, stashed.IsLocked, sim.EntityManager.GetComponentData<Enhancement>(stashed.Instance).Level), Is.EqualTo((new ContentId(off), true, 3)), "whole");
            Assert.That(report.Warnings, Is.EqualTo(new[] { "Character 'a' can't hold its off-hand weapon there, or not beside the main hand's; it is moved to the stash." }));
        }

        /// <summary>
        /// The guardian's right comes from a skill of its class, which no save lists; a warrior's only from one it learned. Without
        /// it the shield goes to the stash, never lost.
        /// </summary>
        [Test]
        public void Load_ShieldBesideSpear_KeptWithTheSkill_ElseToStash()
        {
            var content = new TestContent().CreateWithGuardian();
            var save = SaveOf(world =>
            {
                world.Hire("plain", "warrior");
                world.Hire("trained", "warrior");
                world.Hire("guardian", "guardian");
            }, content);
            foreach (var record in save.Characters.Where(record => record.Name != "guardian"))
            {
                record.Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id(TestContent.Spear) });
                record.Equipment.Add(new EquipmentSlotRecord { Slot = 1, ItemId = Id("wooden_shield") });
            }

            save.Characters.Single(record => record.Name == "trained").LearnedSkills.Add(Id(TestContent.SpearAndShield));
            Assert.That(save.Characters.Single(record => record.Name == "guardian").LearnedSkills, Is.Empty, "precondition: a class skill isn't saved");

            using var sim = LoadedWorld(_serializer.Serialize(save), content, out var report);

            var pair = (new ContentId(TestContent.Spear), new ContentId("wooden_shield"));
            Assert.That(HandsOf(sim, "guardian"), Is.EqualTo(pair));
            Assert.That(HandsOf(sim, "trained"), Is.EqualTo(pair));
            Assert.That(HandsOf(sim, "plain"), Is.EqualTo((new ContentId(TestContent.Spear), default(ContentId))));
            var stash = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray();
            Assert.That(stash.Where(slot => !slot.IsEmpty).Select(slot => slot.ItemId), Is.EqualTo(new[] { new ContentId("wooden_shield") }));
            Assert.That(report.Warnings, Is.EqualTo(new[] { "Character 'plain' holds a two-handed weapon; its off-hand item is moved to the stash." }));
        }

        /// <summary>A hire that started with a passive, saved and loaded: its skills, bar and worn pair are as they were, without a warning.</summary>
        [Test]
        public void RoundTrip_StartingPassive_SameRecords()
        {
            var content = new TestContent().CreateWithGuardian();
            string json = _serializer.Serialize(SaveOf(world => world.HireAfterStarter("g", "guardian"), content));

            using var sim = LoadedWorld(json, content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            var saved = _serializer.Deserialize(json).Characters;
            Assert.That(JToken.FromObject(_writer.Write(sim.World).Characters).ToString(), Is.EqualTo(JToken.FromObject(saved).ToString()));
            var guardian = sim.FindCharacter("g");
            Assert.That(HandsOf(sim, "g"), Is.EqualTo((new ContentId(TestContent.Spear), new ContentId("wooden_shield"))));
            Assert.That(sim.KnownLevel(guardian, TestContent.SpearAndShield), Is.EqualTo(1));
            Assert.That(sim.BarOf(guardian).Select(slot => slot.Skill).Where(skill => !skill.IsNone), Is.EqualTo(new[] { new ContentId("battle_cry") }));
        }

        [Test]
        public void Load_SkillBarEntriesTheBarRejects_Cleared()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            var skillBar = save.Characters[0].SkillBar;
            skillBar.Add(new SkillBarSlotRecord { Slot = 1, SkillId = Id("pack_mule") });
            skillBar.Add(new SkillBarSlotRecord { Slot = 2, ItemId = Id("rat_tail") });
            skillBar.Add(new SkillBarSlotRecord { Slot = 3, SkillId = Id("battle_cry") });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(sim.FindCharacter("a")).AsNativeArray().ToArray();
            Assert.That(bar.Count(slot => !slot.SkillId.IsNone || !slot.ItemId.IsNone), Is.EqualTo(1));
            Assert.That(bar[0].SkillId, Is.EqualTo(new ContentId("battle_cry")));
            Assert.That(report.Warnings.Count, Is.EqualTo(3));
        }

        [Test]
        public void Load_HugeStashIndex_GoesToFirstFreeSlot()
        {
            var save = SaveOf(world => world.Tick());
            save.Stash.Add(new ItemSlotRecord { Slot = int.MaxValue, ItemId = Id("crystal"), Count = 2 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(StashCounts(sim), Is.EqualTo(new[] { 2 }));
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        /// <summary>A save with more stacks than the stash may hold loses none of them.</summary>
        [Test]
        public void Load_StashOverCapacity_LoadsWhole()
        {
            var save = SaveOf(world =>
            {
                world.Tick();
                world.Give(world.Stash, "leather_cap", 4);
            });

            using var sim = new SimTestWorld(ticks: 1, stashCapacity: 2);
            var report = _loader.Load(sim.World, save);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(StashCounts(sim), Is.EqualTo(new[] { 1, 1, 1, 1 }));
            Assert.That(sim.GetSingleton<SharedStash>().Capacity, Is.EqualTo(2));
        }

        [Test]
        public void Load_OneInstanceInTwoSlots_SecondIsFresh()
        {
            var save = SaveOf(world => world.Tick());
            save.Instances.Add(new ItemInstanceRecord { Id = 900, ItemId = Id("iron_sword"), EnhancementLevel = 3 });
            save.Stash.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("iron_sword"), Count = 1, InstanceId = 900 });
            save.Stash.Add(new ItemSlotRecord { Slot = 1, ItemId = Id("iron_sword"), Count = 1, InstanceId = 900 });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            var stash = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(stash[0].Instance).Level, Is.EqualTo(3));
            Assert.That(stash[1].Instance, Is.EqualTo(Entity.Null));
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void Load_GroupOverActiveLimit_ExtraStaysInPool()
        {
            var save = SaveOf(world =>
            {
                foreach (string name in new[] { "a", "b", "c", "d", "e" })
                {
                    world.Hire(name, "warrior");
                }
            });
            save.ActiveCharacterLimit = 4;
            save.Groups.Add(new GroupRecord { Id = 900, Members = save.Characters.Select(character => character.Id).ToList() });

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter("e")).Group, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter("d")).Group, Is.Not.EqualTo(Entity.Null));
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void Load_LongBuybackList_KeepsTheNewestSales()
        {
            var save = SaveOf(world => world.Tick());
            for (int sale = 1; sale <= 12; sale++)
            {
                save.Buyback.Add(new BuybackRecord { ItemId = Id("rat_tail"), Count = sale, Price = sale });
            }

            using var sim = LoadedWorld(_serializer.Serialize(save), out var report);

            Assert.That(sim.BuybackList.Select(entry => entry.Count), Is.EqualTo(Enumerable.Range(3, 10)));
            Assert.That(sim.BuybackList.Select(entry => entry.SaleId), Is.EqualTo(Enumerable.Range(1, 10).Select(id => (ulong)id)), "a fresh world numbers the restored sales from 1");
            Assert.That(sim.GetSingleton<BuybackList>().LastSaleId, Is.EqualTo(10UL));
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void Load_IntoWorldWithCharacters_Throws()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            using var sim = new SimTestWorld();
            sim.Hire("b", "warrior");

            Assert.Throws<InvalidOperationException>(() => _loader.Load(sim.World, save));
        }

        [Test]
        public void Load_BeforeBootstrap_Throws()
        {
            var save = SaveOf(world => world.Hire("a", "warrior"));
            using var sim = new SimTestWorld();

            Assert.Throws<InvalidOperationException>(() => _loader.Load(sim.World, save));
        }

        [Test]
        public void Load_ZeroRandomState_KeepsCurrentWithWarning()
        {
            var save = SaveOf(world => world.Tick());
            save.RandomState = 0;
            using var sim = new SimTestWorld();
            sim.Tick();
            uint state = sim.GetSingleton<SimRandom>().Value.state;

            var report = _loader.Load(sim.World, save);

            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(state));
            Assert.That(report.Warnings.Count, Is.EqualTo(1));
        }

        /// <summary>A fresh world after its bootstrap tick with the save loaded into it.</summary>
        private SimTestWorld LoadedWorld(string json, out SaveLoadReport report)
        {
            return LoadedWorld(json, null, out report);
        }

        private (ContentId Main, ContentId Off) HandsOf(SimTestWorld sim, string name)
        {
            var worn = sim.EntityManager.GetBuffer<EquipmentSlot>(sim.FindCharacter(name), true);
            return (worn[0].ItemId, worn[1].ItemId);
        }

        /// <summary>A fresh world of <paramref name="content"/> (the test content when null) after its bootstrap tick with the save loaded into it.</summary>
        private SimTestWorld LoadedWorld(string json, ContentDefinitions? content, out SaveLoadReport report)
        {
            var sim = new SimTestWorld(content, ticks: 1);
            try
            {
                report = _loader.Load(sim.World, _serializer.Deserialize(json));
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>A warrior "a" in the hub that knows the toggle content's three toggles and has them on its bar, from slot 10.</summary>
        private Entity HireWithToggles(SimTestWorld sim)
        {
            var hero = sim.Hire("a", "warrior");
            string[] keys = { ToggleContent.Berserker, ToggleContent.Guard, ToggleContent.BladeFocus };
            for (int i = 0; i < keys.Length; i++)
            {
                sim.SetKnownLevel(hero, keys[i], 1);
                sim.PutOnBar(hero, 10 + i, keys[i]);
            }

            return hero;
        }

        /// <summary>The switched-on toggles in their order, by key, and whether each sleeps.</summary>
        private (string Skill, bool IsAsleep)[] TogglesOf(SimTestWorld sim, Entity character)
        {
            var keys = new[] { ToggleContent.Berserker, ToggleContent.Guard, ToggleContent.BladeFocus };
            return sim.EntityManager.GetBuffer<ActiveToggle>(character).AsNativeArray().ToArray().Select(toggle => (keys.Single(key => Id(key) == toggle.SkillId.Value), toggle.IsAsleep)).ToArray();
        }

        /// <summary>What SkillUsability answers a use of the skill in that tick.</summary>
        private SkillUseResult CheckAt(SimTestWorld sim, Entity user, string skillKey, uint tick)
        {
            ref var state = ref sim.World.Unmanaged.ResolveSystemStateRef(sim.World.GetExistingSystem<LookupSourceSystem>());
            var usability = new SkillUsability(ref state);
            usability.Update(ref state);
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            return usability.Check(user, ref content.Value.Skills[content.Value.FindSkill(new ContentId(skillKey))], default, content, tick);
        }

        private uint ReadyTickOf(SimTestWorld sim, string characterName, string skillKey)
        {
            return new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(sim.FindCharacter(characterName))).GetReadyTick(new ContentId(skillKey));
        }

        private int[] StashCounts(SimTestWorld sim)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray().Select(slot => slot.Count).ToArray();
        }

        private void AssertInstance(SimTestWorld sim, Entity instance, ContentId item, int level)
        {
            Assert.That((sim.EntityManager.GetComponentData<ItemInstance>(instance).ItemId, sim.EntityManager.GetComponentData<Enhancement>(instance).Level), Is.EqualTo((item, level)));
        }

        private int Id(string key)
        {
            return new ContentId(key).Value;
        }

        private float BodyRadiusOf(SimTestWorld sim, string classKey)
        {
            var blob = sim.GetSingleton<ContentDatabase>().Blob;
            ref var content = ref blob.Value;
            return content.Classes[content.FindClass(new ContentId(classKey))].BodyRadius;
        }

        private Entity GroupOf(SimTestWorld sim, string characterName)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter(characterName)).Group;
        }

        private string NameOf(SimTestWorld sim, string characterName)
        {
            return sim.EntityManager.GetComponentData<GroupName>(GroupOf(sim, characterName)).Value.ToString();
        }

        /// <summary>"a" and "b" in a watched group in the arena; "a" died 3 ticks before the save.</summary>
        private SaveGame SaveWithFallenMember()
        {
            return SaveOf(world =>
            {
                world.DisableDecisions();
                var a = world.Hire("a", "warrior");
                var group = world.CreateGroup(a, world.Hire("b", "warrior"));
                world.SendGroup(group, "arena");
                world.Observe(group);
                world.EntityManager.AddComponentData(world.EntityManager.CreateEntity(), new DamageRequest { Target = a, Amount = PointReads.Hundredths(1000) });
                world.Tick();
                world.Tick(3);
            });
        }

        /// <summary>"a" and "b", watched, in the den with one of the stash's two keys spent.</summary>
        private void EnterDen(SimTestWorld sim)
        {
            sim.DisableDecisions();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"), sim.Hire("b", "warrior"));
            sim.Give(sim.Stash, TestContent.DenKey, 2);
            sim.Observe(group);
            sim.SendGroup(group, TestContent.Den);
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: in the den");
        }

        /// <summary>Their group is in the village, and all of them live.</summary>
        private void AssertHome(SimTestWorld sim, params string[] names)
        {
            foreach (string name in names)
            {
                Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, name)).Location, Is.EqualTo(Entity.Null), name);
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(sim.FindCharacter(name)), Is.False, name);
            }
        }

        private string[] RejectionReasons(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }

        private SaveGame SaveOf(Action<SimTestWorld> setup, ContentDefinitions? content = null)
        {
            using var sim = new SimTestWorld(content);
            setup(sim);
            return _writer.Write(sim.World);
        }

        private ulong[] AllPersistentIds(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PersistentId>());
            using var ids = query.ToComponentDataArray<PersistentId>(Allocator.Temp);
            return ids.ToArray().Select(id => id.Value).ToArray();
        }
    }
}
