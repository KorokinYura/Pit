using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Save;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Group = Pit.Sim.Roster.Group;

namespace Pit.Tests.Save
{
    public sealed class SaveServiceTests
    {
        private string _directory = string.Empty;

        [SetUp]
        public void CreateDirectory()
        {
            _directory = Path.Combine(Path.GetTempPath(), "pit-save-tests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void DeleteDirectory()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void FileStore_WriteThenRead()
        {
            var store = new FileSaveStore(Path.Combine(_directory, "save.json"), new AtomicFile());

            store.Write("x");

            Assert.That(store.TryRead(out string json), Is.True);
            Assert.That(json, Is.EqualTo("x"));
            Assert.That(Directory.GetFiles(_directory), Is.EqualTo(new[] { Path.Combine(_directory, "save.json") }), "no .tmp file left");
        }

        [Test]
        public void FileStore_WriteTwice_ReplacesTheSaveAndKeepsTheOldOneAsBackup()
        {
            string path = Path.Combine(_directory, "save.json");
            var store = new FileSaveStore(path, new AtomicFile());

            store.Write("first");
            store.Write("second");

            store.TryRead(out string json);
            Assert.That(json, Is.EqualTo("second"));
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo("first"));
            Assert.That(Directory.GetFiles(_directory).Length, Is.EqualTo(2), "no .tmp file left");
        }

        [Test]
        public void FileStore_WriteThreeTimes_BackupIsTheSecondToLast()
        {
            string path = Path.Combine(_directory, "save.json");
            var store = new FileSaveStore(path, new AtomicFile());

            store.Write("first");
            store.Write("second");
            store.Write("third");

            Assert.That(File.ReadAllText(path), Is.EqualTo("third"));
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo("second"));
        }

        /// <summary>A write cut off between its two renames leaves only the backup: it is read as the save, not lost.</summary>
        [Test]
        public void FileStore_OnlyTheBackupLeft_ReadsItAsTheSave()
        {
            string path = Path.Combine(_directory, "save.json");
            var store = new FileSaveStore(path, new AtomicFile());
            store.Write("first");
            store.Write("second");
            File.Delete(path);

            Assert.That(store.TryRead(out string json), Is.True);
            Assert.That(json, Is.EqualTo("first"));
            store.Write("third");
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo("first"), "the last good save is the backup, not overwritten");
        }

        [Test]
        public void FileStore_KeepCopy_LeavesTheSaveInPlace()
        {
            string path = Path.Combine(_directory, "save.json");
            var store = new FileSaveStore(path, new AtomicFile());
            store.Write("old");

            string copyPath = store.KeepCopy("before-repair");
            string secondCopyPath = store.KeepCopy("before-repair");

            Assert.That(copyPath, Is.EqualTo(path + ".before-repair"));
            Assert.That(secondCopyPath, Is.EqualTo(path + ".before-repair.2"), "an earlier copy is never overwritten");
            Assert.That(File.ReadAllText(copyPath), Is.EqualTo("old"));
            Assert.That(store.TryRead(out string json), Is.True);
            Assert.That(json, Is.EqualTo("old"));
        }

        [Test]
        public void FileStore_SetAside_NeverOverwritesAnEarlierOne()
        {
            string path = Path.Combine(_directory, "save.json");
            var store = new FileSaveStore(path, new AtomicFile());
            store.Write("first broken");
            string first = store.SetAside("broken");
            store.Write("second broken");

            string second = store.SetAside("broken");

            Assert.That(first, Is.EqualTo(path + ".broken"));
            Assert.That(second, Is.EqualTo(path + ".broken.2"));
            Assert.That(File.ReadAllText(first), Is.EqualTo("first broken"));
            Assert.That(File.ReadAllText(second), Is.EqualTo("second broken"));
            Assert.That(store.TryRead(out _), Is.False, "the next write starts a new save");
        }

        [Test]
        public void FileStore_MissingFile_ReadsNothing()
        {
            var store = new FileSaveStore(Path.Combine(_directory, "save.json"), new AtomicFile());

            Assert.That(store.TryRead(out _), Is.False);
        }

        [Test]
        public void Service_SaveThenLoadIntoFreshWorld()
        {
            var store = new MemoryStore();
            using (var original = new SimTestWorld())
            {
                original.Hire("a", "warrior");
                original.Gold = 250;
                CreateService(original.World, store).Save();
            }

            using var sim = new SimTestWorld();
            sim.Tick();
            var report = CreateService(sim.World, store).Load();

            Assert.That(report!.Warnings, Is.Empty);
            Assert.That(sim.FindCharacter("a"), Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.Gold, Is.EqualTo(250));
        }

        [Test]
        public void Service_NoSave_LoadsNothing()
        {
            using var sim = new SimTestWorld();
            sim.Tick();

            Assert.That(CreateService(sim.World, new MemoryStore()).Load(), Is.Null);
        }

        [Test]
        public void Session_LoadsOnceAfterBootstrap()
        {
            using var sim = new SimTestWorld();
            var saves = new FakeSaves();
            var session = new SaveSessionRig().Create(sim, saves);

            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(0), "the player state does not exist before the first tick");

            sim.Tick();
            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(1));

            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(1));
        }

        /// <summary>
        /// The load's status is set as the held commands are let through: done, and the session saves (Save and quit's label)
        /// unless the save is left on disk unread (one set aside is not) or a repaired one couldn't be copied.
        /// </summary>
        [Test]
        public void Session_LoadStatus_DoneAtRelease_CanSaveUnlessLeftUnreadOrUncopied()
        {
            var cases = new (FakeSaves Saves, bool CanSave)[]
            {
                (new FakeSaves(), true),
                (new FakeSaves { LoadError = new FormatException("broken") }, true),
                (new FakeSaves { LoadError = new FormatException("broken"), SetAsideError = new IOException("locked") }, false),
                (new FakeSaves { LoadError = new IOException("locked") }, false),
                (new FakeSaves { Report = new SaveLoadReport(new[] { "repaired" }), CopyError = new IOException("disk full") }, false),
            };
            foreach (var (saves, canSave) in cases)
            {
                using var sim = new SimTestWorld();
                var rig = new SaveSessionRig();
                var status = rig.Status;
                var session = rig.Create(sim, saves);
                session.Initialize();
                try
                {
                    session.Tick();
                    Assert.That(status.IsDone, Is.False, "the player state does not exist before the first tick");
                    sim.Tick();
                    LogAssert.ignoreFailingMessages = true;
                    session.Tick();
                    LogAssert.ignoreFailingMessages = false;

                    Assert.That((status.IsDone, status.CanSave), Is.EqualTo((true, canSave)), saves.LoadError?.Message ?? saves.CopyError?.Message ?? "clean");
                    Assert.That(sim.CountEntitiesWith<CommandHold>(), Is.Zero, "the commands let through");
                }
                finally
                {
                    LogAssert.ignoreFailingMessages = false;
                    session.Dispose();
                }
            }
        }

        [Test]
        public void Session_UnreadableOrNewerSave_SetAsideAndSavingGoesOn([Values(false, true)] bool newer)
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves { LoadError = newer ? new NotSupportedException("newer") : new FormatException("broken") };
            var session = new SaveSessionRig().Create(sim, saves);

            LogAssert.Expect(LogType.Error, new Regex("moved to .*save.json.broken"));
            session.Tick();
            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.Loads, Is.EqualTo(2), "once more after the set-aside, for the backup");
            Assert.That(saves.SetAsides, Is.EqualTo(1));
            Assert.That(saves.Saves, Is.EqualTo(1), "a new save starts once the broken one is out of the way");
        }

        [Test]
        public void Session_UnreadableSaveThatCannotBeMoved_NeverOverwritten()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves { LoadError = new FormatException("broken"), SetAsideError = new IOException("locked") };
            var session = new SaveSessionRig().Create(sim, saves);

            LogAssert.Expect(LogType.Error, new Regex("will not be overwritten"));
            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.Saves, Is.EqualTo(0));
        }

        /// <summary>A failure that isn't about the file (a bug, an I/O error) leaves the file alone: it is neither moved nor overwritten.</summary>
        [Test]
        public void Session_OtherLoadError_NeitherMovedNorOverwritten()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves { LoadError = new IOException("locked") };
            var session = new SaveSessionRig().Create(sim, saves);

            LogAssert.Expect(LogType.Error, new Regex("will not be overwritten"));
            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.SetAsides, Is.EqualTo(0));
            Assert.That(saves.Saves, Is.EqualTo(0));
        }

        /// <summary>
        /// Save and quit's save (decision 69): true when it wrote, and when the session can't save at all (nothing to
        /// lose by quitting); false when the write failed, so the game stays open.
        /// </summary>
        [Test]
        public void Session_TrySave_TrueWhenWrittenOrCantSave_FalseWhenWriteFails()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves();
            var session = new SaveSessionRig().Create(sim, saves);
            session.Tick();

            Assert.That(session.TrySave(SaveNoticeExit.Quit), Is.True);
            Assert.That(saves.Saves, Is.EqualTo(1));

            // A tick later: a save in the same tick as the last one writes nothing (decision 66).
            sim.Tick();
            saves.SaveError = new IOException("disk full");
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            Assert.That(session.TrySave(SaveNoticeExit.Quit), Is.False);

            var unread = new FakeSaves { LoadError = new IOException("locked") };
            var failed = new SaveSessionRig().Create(sim, unread);
            LogAssert.Expect(LogType.Error, new Regex("will not be overwritten"));
            failed.Tick();
            Assert.That(failed.TrySave(SaveNoticeExit.Quit), Is.True, "nothing would be written");
            Assert.That(unread.Saves, Is.Zero);
        }

        /// <summary>Quit without saving turns the quit's save off.</summary>
        [Test]
        public void Session_StopSaving_QuitSavesNothing()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves();
            var session = new SaveSessionRig().Create(sim, saves);
            session.Tick();

            session.StopSaving();
            session.SaveIfLoaded();

            Assert.That(saves.Saves, Is.Zero);
        }

        [Test]
        public void Session_RepairedLoad_KeepsACopyBeforeSaving()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves { Report = new SaveLoadReport(new[] { "Character 'a' has an unknown class; it is skipped." }) };
            var session = new SaveSessionRig().Create(sim, saves);

            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.Copies, Is.EqualTo(1));
            Assert.That(saves.Saves, Is.EqualTo(1));
        }

        [Test]
        public void Session_RepairedLoadWithoutACopy_NeverOverwritten()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves { Report = new SaveLoadReport(new[] { "repaired" }), CopyError = new IOException("disk full") };
            var session = new SaveSessionRig().Create(sim, saves);

            LogAssert.Expect(LogType.Error, new Regex("will not be overwritten"));
            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.Saves, Is.EqualTo(0));
        }

        [Test]
        public void Session_CleanLoad_NoCopy()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves { Report = new SaveLoadReport(Array.Empty<string>()) };
            var session = new SaveSessionRig().Create(sim, saves);

            session.Tick();

            Assert.That(saves.Copies, Is.EqualTo(0));
        }

        [Test]
        public void Session_QuitSaveFails_LoggedNotThrown()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            sim.Tick();
            var saves = new FakeSaves { SaveError = new IOException("disk full") };
            var session = new SaveSessionRig().Create(sim, saves);
            session.Tick();

            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            Assert.DoesNotThrow(session.SaveIfLoaded);
        }

        [Test]
        public void Session_SavesOnlyAfterLoading()
        {
            using var sim = new SimTestWorld();
            sim.EntityManager.CreateEntity(typeof(Character));
            var saves = new FakeSaves();
            var session = new SaveSessionRig().Create(sim, saves);

            session.SaveIfLoaded();
            Assert.That(saves.Saves, Is.EqualTo(0), "quitting before the load must not write an empty save");

            sim.Tick();
            session.Tick();
            session.SaveIfLoaded();
            Assert.That(saves.Saves, Is.EqualTo(1));
        }

        /// <summary>A garbled save on disk with no backup: it ends up as save.json.broken and the quit writes a new save.</summary>
        [Test]
        public void Session_BrokenFileWithoutBackup_SetAsideAndNewSaveWritten()
        {
            string path = Path.Combine(_directory, "save.json");
            Directory.CreateDirectory(_directory);
            File.WriteAllText(path, "not a save");
            using var sim = new SimTestWorld();
            sim.Tick();
            var session = new SaveSessionRig().Create(sim, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())));

            LogAssert.Expect(LogType.Error, new Regex("moved to"));
            session.Tick();
            sim.Hire("a", "warrior");
            session.SaveIfLoaded();

            Assert.That(File.ReadAllText(path + ".broken"), Is.EqualTo("not a save"));
            Assert.That(new SaveSerializer().Deserialize(File.ReadAllText(path)), Is.Not.Null, "a new, valid save");
        }

        /// <summary>A save garbled after a good one was written: the good one comes back from the backup.</summary>
        [Test]
        public void Session_BrokenFileWithBackup_LoadsTheBackup()
        {
            string path = Path.Combine(_directory, "save.json");
            using (var original = new SimTestWorld())
            {
                original.Tick();
                original.Gold = 250;
                var service = CreateService(original.World, new FileSaveStore(path, new AtomicFile()));
                service.Save();
                service.Save();
            }

            File.WriteAllText(path, "garbled");
            using var sim = new SimTestWorld();
            sim.Tick();
            var session = new SaveSessionRig().Create(sim, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())));

            LogAssert.Expect(LogType.Error, new Regex("moved to"));
            session.Tick();

            Assert.That(sim.Gold, Is.EqualTo(250));
            Assert.That(File.ReadAllText(path + ".broken"), Is.EqualTo("garbled"));
        }

        /// <summary>The game closes in a run, after a frame of several ticks: the key stays spent, and the group is home, its dead member alive.</summary>
        [Test]
        public void Session_EntryIntoADen_SavedInItsFrame_LoadsAtHomeWithoutTheKey()
        {
            string path = Path.Combine(_directory, "save.json");
            var content = new TestContent().CreateWithDen();
            using (var played = new SimTestWorld(content))
            {
                var rig = new SaveSessionRig();
                rig.Settings.AutosaveMinutes = 0;
                var session = rig.Create(played, CreateService(played.World, new FileSaveStore(path, new AtomicFile())), isNewGame: true);
                played.DisableDecisions();
                var dead = played.Hire("b", "warrior");
                var group = played.CreateGroup(played.Hire("a", "warrior"), dead);
                played.Give(played.Stash, TestContent.DenKey, 1);
                session.Tick();
                session.LateTick();
                Assert.That(File.Exists(path), Is.False, "precondition: nothing saved before the entry");

                played.SendGroup(group, TestContent.Den);
                played.RequestDamage(dead, 100_000);
                played.Tick(3);
                Assert.That(played.RejectionReasons(), Is.Empty);
                Assert.That(played.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(played.GetLocation(TestContent.Den)), "precondition: in the den");
                Assert.That(played.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "precondition: dead");
                session.LateTick();
            }

            using var sim = new SimTestWorld(content);
            sim.Tick();
            new SaveSessionRig().Create(sim, CreateService(sim.World, new FileSaveStore(path, new AtomicFile()))).Tick();
            sim.Tick(3);

            Assert.That(sim.CountOf(sim.Stash, TestContent.DenKey), Is.Zero, "the key stays spent");
            foreach (string name in new[] { "a", "b" })
            {
                var character = sim.FindCharacter(name);
                var group = sim.EntityManager.GetComponentData<GroupMember>(character).Group;
                Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), name);
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.False, name);
            }
        }

        /// <summary>
        /// A new game in a slot with a save: the old one is whole on disk until the new game's first save, which makes it the
        /// backup, so whoever turns back before it has lost nothing.
        /// </summary>
        [Test]
        public void Session_NewGameOverASave_OldKeptUntilTheFirstSave_ThenTheBackup()
        {
            string path = WriteOldSaves(1);
            string old = File.ReadAllText(path);
            using var sim = new SimTestWorld();
            sim.Tick();
            var session = new SaveSessionRig().Create(sim, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())), isNewGame: true);
            session.Tick();
            session.SaveIfLoaded();
            Assert.That((sim.FindCharacter("old"), File.ReadAllText(path), File.Exists(path + ".bak")), Is.EqualTo((Entity.Null, old, false)), "no character yet: nothing loaded, nothing written");

            sim.Hire("new", "warrior");
            session.SaveIfLoaded();

            Assert.That(FirstNameIn(path), Is.EqualTo("new"));
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(old));
        }

        /// <summary>A new game over a broken save: the broken file is kept aside and never replaces the good backup.</summary>
        [Test]
        public void Session_NewGameOverABrokenSave_KeepsItAsideAndItsBackup()
        {
            string path = WriteOldSaves(2);
            File.WriteAllText(path, "garbled");
            using var sim = new SimTestWorld();
            sim.Tick();
            var session = new SaveSessionRig().Create(sim, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())), isNewGame: true);
            session.Tick();
            Assert.That(File.ReadAllText(path), Is.EqualTo("garbled"), "not touched before the first save");

            sim.Hire("new", "warrior");
            LogAssert.Expect(LogType.Warning, new Regex("save.json.broken"));
            session.SaveIfLoaded();

            Assert.That((FirstNameIn(path), FirstNameIn(path + ".bak")), Is.EqualTo(("new", "old")));
            Assert.That(File.ReadAllText(path + ".broken"), Is.EqualTo("garbled"));
        }

        /// <summary>Neither the save nor its backup can be read: both are kept aside, as a load does, before the new game is written.</summary>
        [Test]
        public void Session_NewGameOverABrokenSaveAndBackup_KeepsBothAside()
        {
            string path = WriteOldSaves(2);
            File.WriteAllText(path, "garbled");
            File.WriteAllText(path + ".bak", "garbled too");
            using var sim = new SimTestWorld();
            var session = NewGame(sim, path);

            LogAssert.Expect(LogType.Warning, new Regex("save.json.broken"));
            LogAssert.Expect(LogType.Warning, new Regex("save.json.broken.2"));
            session.SaveIfLoaded();

            Assert.That((File.ReadAllText(path + ".broken"), File.ReadAllText(path + ".broken.2")), Is.EqualTo(("garbled", "garbled too")));
            Assert.That((FirstNameIn(path), File.Exists(path + ".bak")), Is.EqualTo(("new", false)));
        }

        /// <summary>The save may become the backup; the backup that can't be read would be lost to it.</summary>
        [Test]
        public void Session_NewGameOverAReadableSave_KeepsItsBrokenBackupAside([Values(false, true)] bool isEmpty)
        {
            string path = isEmpty ? WriteSaveWithoutCharacterOver(1) : WriteOldSaves(2);
            string old = File.ReadAllText(path);
            File.WriteAllText(path + ".bak", "garbled");
            using var sim = new SimTestWorld();
            var session = NewGame(sim, path);

            LogAssert.Expect(LogType.Warning, new Regex("save.json.broken"));
            session.SaveIfLoaded();

            Assert.That(File.ReadAllText(path + ".broken"), Is.EqualTo("garbled"));
            Assert.That((FirstNameIn(path), File.ReadAllText(path + ".bak")), Is.EqualTo(("new", old)));
        }

        /// <summary>An older version could write a save without a character over a good one, which is then only the backup.</summary>
        [Test]
        public void Session_SaveWithoutACharacter_LoadsTheBackupThatHasOne()
        {
            string path = WriteSaveWithoutCharacterOver(1);
            string empty = File.ReadAllText(path);
            using var sim = new SimTestWorld();
            sim.Tick();
            var session = new SaveSessionRig().Create(sim, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())));

            LogAssert.Expect(LogType.Warning, new Regex("save.json.no-character"));
            session.Tick();
            sim.Tick();

            Assert.That(sim.FindCharacter("old"), Is.Not.EqualTo(Entity.Null));
            Assert.That(File.ReadAllText(path + ".no-character"), Is.EqualTo(empty), "nothing is thrown away");
        }

        [Test]
        public void Session_NewGameOverASaveWithoutACharacter_KeepsTheGoodBackup()
        {
            string path = WriteSaveWithoutCharacterOver(1);
            using var sim = new SimTestWorld();
            var session = NewGame(sim, path);

            LogAssert.Expect(LogType.Warning, new Regex("save.json.no-character"));
            session.SaveIfLoaded();

            Assert.That((FirstNameIn(path), FirstNameIn(path + ".bak")), Is.EqualTo(("new", "old")));
        }

        /// <summary>
        /// A hire sent before the first-frame load (Quick start or Hire clicked at once) waits for the load, so the load
        /// still finds a world without characters, and goes through on the tick after it.
        /// </summary>
        [Test]
        public void Session_CommandSentBeforeTheLoad_WaitsForIt()
        {
            var store = new MemoryStore();
            using (var original = new SimTestWorld())
            {
                original.Hire("a", "warrior");
                original.Gold = 100_000;
                CreateService(original.World, store).Save();
            }

            using var sim = new SimTestWorld();
            var requests = new SimRequestWriter(sim.World);
            var session = new SaveSessionRig().Create(sim, CreateService(sim.World, store), requests);
            session.Initialize();
            try
            {
                new SimCommandSender(requests).Hire("b", new ContentId("warrior"));
                sim.Tick();
                Assert.That(sim.FindCharacter("b"), Is.EqualTo(Entity.Null), "the hire waits for the load");

                session.Tick();
                Assert.That(sim.FindCharacter("a"), Is.Not.EqualTo(Entity.Null), "the save is loaded");

                sim.Tick();
                Assert.That(sim.FindCharacter("b"), Is.Not.EqualTo(Entity.Null), "the hire goes through after the load");
                Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            }
            finally
            {
                session.Dispose();
            }
        }

        [Test]
        public void Session_LoadFails_WaitingCommandsStillGoThrough()
        {
            using var sim = new SimTestWorld();
            var requests = new SimRequestWriter(sim.World);
            var session = new SaveSessionRig().Create(sim, new FakeSaves { LoadError = new InvalidOperationException("bug") }, requests);
            session.Initialize();
            try
            {
                new SimCommandSender(requests).Hire("b", new ContentId("warrior"));
                sim.Tick();
                Assert.That(sim.FindCharacter("b"), Is.EqualTo(Entity.Null));

                LogAssert.Expect(LogType.Error, new Regex("could not be loaded"));
                session.Tick();
                sim.Tick();

                Assert.That(sim.FindCharacter("b"), Is.Not.EqualTo(Entity.Null));
            }
            finally
            {
                session.Dispose();
            }
        }

        [Test]
        public void Container_ResolvesSaveService()
        {
            using var world = new World("DI");
            var builder = new ContainerBuilder();
            new SimInstaller(world).Install(builder);
            new SaveInstaller(Path.Combine(_directory, "save.json"), new AtomicFile(), false).Install(builder);
            builder.RegisterInstance(TestSettings.Make());
            using var container = builder.Build();

            Assert.That(container.Resolve<ISaveService>(), Is.TypeOf<SaveService>());
            Assert.That(container.Resolve<IReadOnlyList<ITickable>>().OfType<SaveSession>().Count(), Is.EqualTo(1));
        }

        /// <summary>A game with the character "old", saved this many times; returns the save's path.</summary>
        private string WriteOldSaves(int count)
        {
            string path = Path.Combine(_directory, "save.json");
            using var original = new SimTestWorld();
            original.Hire("old", "warrior");
            var service = CreateService(original.World, new FileSaveStore(path, new AtomicFile()));
            for (int i = 0; i < count; i++)
            {
                service.Save();
            }

            return path;
        }

        /// <summary>As <see cref="WriteOldSaves"/>, then a save without a character on top; returns the save's path.</summary>
        private string WriteSaveWithoutCharacterOver(int count)
        {
            string path = WriteOldSaves(count);
            using var empty = new SimTestWorld();
            empty.Tick();
            CreateService(empty.World, new FileSaveStore(path, new AtomicFile())).Save();
            return path;
        }

        /// <summary>A new game over the save at this path, with the character "new", not saved yet.</summary>
        private SaveSession NewGame(SimTestWorld sim, string path)
        {
            sim.Tick();
            var session = new SaveSessionRig().Create(sim, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())), isNewGame: true);
            session.Tick();
            sim.Hire("new", "warrior");
            return session;
        }

        private string FirstNameIn(string path)
        {
            return new SaveSerializer().Deserialize(File.ReadAllText(path)).Characters[0].Name;
        }

        private SaveService CreateService(World world, ISaveStore store)
        {
            return new SaveService(world, store, new SaveSerializer(), new SaveWriter(), new SaveLoader());
        }

        private sealed class MemoryStore : ISaveStore
        {
            private string? _json;

            public void Write(string json)
            {
                _json = json;
            }

            public bool TryRead(out string json)
            {
                json = _json ?? string.Empty;
                return _json != null;
            }

            public bool TryReadBackup(out string json)
            {
                json = string.Empty;
                return false;
            }

            public string KeepCopy(string label)
            {
                return label;
            }

            public string SetAside(string label)
            {
                _json = null;
                return label;
            }

            public string SetBackupAside(string label)
            {
                return label;
            }
        }
    }
}
