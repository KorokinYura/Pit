using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Tests.Support;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// What the main menu waits for as it opens: the five slots read, each a late game's save (measurements.md, One save): eight
    /// groups of four and the hero with full bags and gear, skills and bars, a full stash, and everything met and found. Printed, no ceiling.
    /// </summary>
    [Category("Performance")]
    public sealed class LateSavesTests
    {
        private const int Characters = 33;
        private const int GroupSize = 4;
        private const int StashSlots = 1000;
        private const int BagSlots = 20;
        private const int GearSlots = 10;
        private const int SkillCount = 12;
        private const int Reads = 10;

        private string _directory = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "pit-late-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_directory, true);
        }

        [Test]
        public void FiveSlots_ReadForTheMenu_Printed()
        {
            var serializer = new SaveSerializer();
            var slots = new SaveSlots(new SaveLocation(), _directory, serializer);
            string json = serializer.Serialize(LateSave());
            for (int slot = 1; slot <= SaveSlots.Count; slot++)
            {
                File.WriteAllText(slots.PathOf(slot), json);
            }

            var ms = new double[Reads];
            for (int i = 0; i < ms.Length; i++)
            {
                var stopwatch = Stopwatch.StartNew();
                var read = slots.ReadAll();
                ms[i] = stopwatch.Elapsed.TotalMilliseconds;
                Assert.That(read.Select(slot => (slot.State, slot.Name)), Is.All.EqualTo((SlotState.Saved, "Hero 1")));
            }

            TestContext.WriteLine($"[Perf] the menu's five slots, a late save of {json.Length / 1024} KB in each: first read {ms[0]:F1} ms, the next {ms.Length - 1} on average {ms.Skip(1).Average():F1} ms, worst {ms.Skip(1).Max():F1} ms");
        }

        private SaveGame LateSave()
        {
            var content = new ShippedContent().Create();
            int[] items = content.Items.Select(item => Id(item.Key)).ToArray();
            int[] skills = content.Skills.Select(skill => Id(skill.Key)).Take(SkillCount).ToArray();
            int classId = Id("warrior");
            ulong next = 1;
            var save = new SaveGame { Tick = 1_000_000, RandomState = 1, Gold = 1_000_000, ActiveCharacterLimit = Characters };
            for (int c = 0; c < Characters; c++)
            {
                var character = new CharacterRecord { Id = next++, Name = $"Hero {c + 1}", ClassId = classId, Level = 40, Xp = 12_345, HealThresholdPercent = 50, ManaThresholdPercent = 20, SearchRadius = 12f, AutoAttacks = true, AutoLoots = true };
                character.LearnedSkills.AddRange(skills);
                character.SkillLevels.AddRange(skills.Select(skill => new SkillLevelRecord { Skill = skill, Level = 3 }));
                character.SkillBar.AddRange(skills.Select((skill, slot) => new SkillBarSlotRecord { Slot = slot, SkillId = skill, IsLooped = true }));
                character.Inventory.AddRange(Enumerable.Range(0, BagSlots).Select(slot => new ItemSlotRecord { Slot = slot, ItemId = items[slot % items.Length], Count = 20 }));
                for (int slot = 0; slot < GearSlots; slot++)
                {
                    character.Equipment.Add(new EquipmentSlotRecord { Slot = slot, ItemId = items[slot], InstanceId = Upgraded(save, items[slot], next++) });
                }

                save.Characters.Add(character);
            }

            foreach (var members in save.Characters.Select((character, index) => (character.Id, Group: index / GroupSize)).GroupBy(member => member.Group))
            {
                var group = new GroupRecord { Id = next++, Name = $"Group {members.Key + 1}", LocationId = Id("field") };
                group.Members.AddRange(members.Select(member => member.Id));
                save.Groups.Add(group);
            }

            for (int slot = 0; slot < StashSlots; slot++)
            {
                int item = items[slot % items.Length];
                // One in four is an upgraded piece.
                ulong instance = slot % 4 == 0 ? Upgraded(save, item, next++) : 0;
                save.Stash.Add(new ItemSlotRecord { Slot = slot, ItemId = item, Count = 20, InstanceId = instance });
            }

            save.NextPersistentId = next;
            save.CompletedQuests.AddRange(content.Quests.Select(quest => Id(quest.Key)));
            save.OpenedLocations = content.Locations.Select(location => Id(location.Key)).ToList();
            var enemies = content.Enemies.Where(enemy => !enemy.IsDummy).ToArray();
            save.MetEnemies = enemies.Select(enemy => new MetEnemyRecord { EnemyId = Id(enemy.Key), Kills = 1000 }).ToList();
            save.FoundDrops = enemies.SelectMany(enemy => DropsOf(content, enemy).Select(item => new FoundDropRecord { EnemyId = Id(enemy.Key), ItemId = Id(item) })).ToList();
            save.FoundItems = items.ToList();
            return save;
        }

        /// <summary>The items of the enemy's loot table and its rare lists, each once.</summary>
        private IEnumerable<string> DropsOf(ContentDefinitions content, EnemyDefinition enemy)
        {
            return content.LootTables.Where(table => table.Key == enemy.LootTable)
                .SelectMany(table => table.Entries.Select(entry => entry.Item).Concat(table.Rolls.SelectMany(roll => roll.Items))).Distinct();
        }

        private ulong Upgraded(SaveGame save, int item, ulong id)
        {
            save.Instances.Add(new ItemInstanceRecord { Id = id, ItemId = item, EnhancementLevel = 5 });
            return id;
        }

        private int Id(string key)
        {
            return new ContentId(key).Value;
        }
    }
}
