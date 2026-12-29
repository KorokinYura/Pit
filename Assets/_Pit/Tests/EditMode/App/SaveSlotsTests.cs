using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;

namespace Pit.Tests.App
{
    /// <summary>Five save slots, each a file of its own; reading one for the menu changes nothing on disk.</summary>
    public sealed class SaveSlotsTests
    {
        private readonly DateTime _noon = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
        private readonly SaveSerializer _serializer = new SaveSerializer();
        private string _directory = null!;
        private SaveSlots _slots = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "pit-slot-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _slots = new SaveSlots(new SaveLocation(), _directory, _serializer);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_directory, true);
        }

        [Test]
        public void Files_SlotOneIsTheOldSave_TheOthersNumbered()
        {
            Assert.That(Enumerable.Range(1, SaveSlots.Count).Select(slot => Path.GetFileName(_slots.PathOf(slot))), Is.EqualTo(new[] { "save.json", "save-2.json", "save-3.json", "save-4.json", "save-5.json" }));
            Assert.That(Path.GetDirectoryName(_slots.PathOf(5)), Is.EqualTo(_directory));
        }

        [Test]
        public void OldSave_IsSlotOne_WithItsFirstCharacter()
        {
            Write("save.json", _noon, Character(9, "Late", "warrior", 7), Character(4, "First", "archer", 3));

            var summary = _slots.Read(1);

            Assert.That((summary.Slot, summary.State, summary.Name, summary.ClassId, summary.Level, summary.Date), Is.EqualTo((1, SlotState.Saved, "First", new ContentId("archer"), 3, _noon)));
            Assert.That(summary.Date.Kind, Is.EqualTo(DateTimeKind.Utc), "a change of the clock's zone or to winter time puts no older save first");
            Assert.That(_slots.ReadAll().Select(slot => (slot.Slot, slot.State)), Is.EqualTo(new[] { (1, SlotState.Saved), (2, SlotState.Free), (3, SlotState.Free), (4, SlotState.Free), (5, SlotState.Free) }));
        }

        [Test]
        public void BrokenOrMissingSave_ShowsItsBackup_LeavesTheFilesAlone()
        {
            File.WriteAllText(PathOf("save-2.json"), "garbled");
            Write("save-2.json.bak", _noon, Character(1, "Backup", "warrior", 2));
            Write("save-3.json.bak", _noon, Character(1, "Alone", "warrior", 4));

            Assert.That((_slots.Read(2).State, _slots.Read(2).Name, _slots.Read(2).Date), Is.EqualTo((SlotState.Saved, "Backup", _noon)));
            Assert.That((_slots.Read(3).State, _slots.Read(3).Name), Is.EqualTo((SlotState.Saved, "Alone")), "a write cut off between its two renames");

            Assert.That(Directory.GetFiles(_directory).Select(Path.GetFileName), Is.EquivalentTo(new[] { "save-2.json", "save-2.json.bak", "save-3.json.bak" }));
            Assert.That(File.ReadAllText(PathOf("save-2.json")), Is.EqualTo("garbled"));
        }

        [Test]
        public void NothingReadable_Unreadable_TheOtherSlotsStillWork()
        {
            File.WriteAllText(PathOf("save.json"), "garbled");
            File.WriteAllText(PathOf("save.json.bak"), "garbled too");
            File.WriteAllText(PathOf("save-2.json"), "{\"Version\":999}");
            File.WriteAllText(PathOf("save-3.json"), "garbled");
            Write("save-3.json.bak", _noon);
            Write("save-4.json", _noon, Character(1, "Whole", "warrior", 1));

            Assert.That(_slots.ReadAll().Select(slot => slot.State), Is.EqualTo(new[] { SlotState.Unreadable, SlotState.Unreadable, SlotState.Unreadable, SlotState.Saved, SlotState.Free }));
        }

        /// <summary>The game wrote such saves at every quit before the first hire.</summary>
        [Test]
        public void SaveWithoutACharacter_IsFree()
        {
            Write("save.json", _noon);

            Assert.That(_slots.Read(1).State, Is.EqualTo(SlotState.Free));
        }

        /// <summary>A load skips such a record too; the menu, which reads all five slots, stays alive.</summary>
        [Test]
        public void EmptyCharacterRecords_LeftOut()
        {
            File.WriteAllText(PathOf("save.json"), "{\"Version\":1,\"Characters\":[null]}");
            Write("save-2.json", _noon, null!, Character(4, "First", "archer", 3), null!, Character(2, "Before", "warrior", 1));

            Assert.That(_slots.ReadAll().Take(2).Select(slot => (slot.State, slot.Name)), Is.EqualTo(new[] { (SlotState.Free, ""), (SlotState.Saved, "Before") }));
        }

        /// <summary>Such a save over a good backup is as a broken one: the slot is taken, and a load takes the backup.</summary>
        [Test]
        public void SaveWithoutACharacter_BackupWithOne_ShowsTheBackup()
        {
            Write("save.json", _noon.AddHours(1));
            Write("save.json.bak", _noon, Character(1, "Backup", "warrior", 2));

            var summary = _slots.Read(1);

            Assert.That((summary.State, summary.Name, summary.Date), Is.EqualTo((SlotState.Saved, "Backup", _noon)));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(2), "only looked at");
        }

        [Test]
        public void SaveWithoutACharacter_BrokenBackup_IsFree()
        {
            Write("save.json", _noon);
            File.WriteAllText(PathOf("save.json.bak"), "garbled");

            Assert.That(_slots.Read(1).State, Is.EqualTo(SlotState.Free));
        }

        [Test]
        public void SaveInUse_Unreadable()
        {
            Write("save.json", _noon, Character(1, "Held", "warrior", 1));
            using var held = new FileStream(PathOf("save.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            Assert.That(_slots.Read(1).State, Is.EqualTo(SlotState.Unreadable));
        }

        [Test]
        public void Newest_TheLatestDate_OfTheReadableSaves()
        {
            Assert.That(_slots.Newest(_slots.ReadAll()), Is.Null, "no save at all");

            Write("save.json", _noon, Character(1, "a", "warrior", 1));
            Write("save-3.json", _noon.AddHours(2), Character(1, "b", "warrior", 1));
            Write("save-4.json", _noon.AddHours(1), Character(1, "c", "warrior", 1));
            File.WriteAllText(PathOf("save-5.json"), "garbled");
            File.SetLastWriteTimeUtc(PathOf("save-5.json"), _noon.AddHours(3));

            Assert.That(_slots.Newest(_slots.ReadAll())!.Slot, Is.EqualTo(3));
        }

        [Test]
        public void NoDirectoryYet_AllFree()
        {
            var slots = new SaveSlots(new SaveLocation(), Path.Combine(_directory, "none"), _serializer);

            Assert.That(slots.ReadAll().Select(slot => slot.State), Is.All.EqualTo(SlotState.Free));
        }

        private CharacterRecord Character(ulong id, string name, string classKey, int level)
        {
            return new CharacterRecord { Id = id, Name = name, ClassId = new ContentId(classKey).Value, Level = level };
        }

        private void Write(string file, DateTime date, params CharacterRecord[] characters)
        {
            var save = new SaveGame();
            save.Characters.AddRange(characters);
            File.WriteAllText(PathOf(file), _serializer.Serialize(save));
            File.SetLastWriteTimeUtc(PathOf(file), date);
        }

        private string PathOf(string file)
        {
            return Path.Combine(_directory, file);
        }
    }
}
