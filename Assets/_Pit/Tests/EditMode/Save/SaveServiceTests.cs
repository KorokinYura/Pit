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
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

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
            var saves = new CountingSaves();
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(0), "the player state does not exist before the first tick");

            sim.Tick();
            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(1));

            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(1));
        }

        /// <summary>
        /// The load's status is set as the held commands are let through: done, and failed only when the save is left on disk
        /// unread (a save set aside, or a repaired one that couldn't be copied, is not); the session saves (Save and quit's
        /// label) unless the save is left unread or a repaired one couldn't be copied.
        /// </summary>
        [Test]
        public void Session_LoadStatus_DoneAtRelease_FailedOnlyWhenTheSaveIsLeftUnread()
        {
            var cases = new (CountingSaves Saves, bool HasFailed, bool CanSave)[]
            {
                (new CountingSaves(), false, true),
                (new CountingSaves { LoadError = new FormatException("broken") }, false, true),
                (new CountingSaves { LoadError = new FormatException("broken"), SetAsideError = new IOException("locked") }, true, false),
                (new CountingSaves { LoadError = new IOException("locked") }, true, false),
                (new CountingSaves { Report = new SaveLoadReport(new[] { "repaired" }), CopyError = new IOException("disk full") }, false, false),
            };
            foreach (var (saves, hasFailed, canSave) in cases)
            {
                using var sim = new SimTestWorld();
                var status = new LoadStatus();
                var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), status);
                session.Initialize();
                try
                {
                    session.Tick();
                    Assert.That(status.IsDone, Is.False, "the player state does not exist before the first tick");
                    sim.Tick();
                    LogAssert.ignoreFailingMessages = true;
                    session.Tick();
                    LogAssert.ignoreFailingMessages = false;

                    Assert.That((status.IsDone, status.HasFailed, status.CanSave), Is.EqualTo((true, hasFailed, canSave)), saves.LoadError?.Message ?? saves.CopyError?.Message ?? "clean");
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
            sim.Tick();
            var saves = new CountingSaves { LoadError = newer ? new NotSupportedException("newer") : new FormatException("broken") };
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

            LogAssert.Expect(LogType.Error, new Regex("moved to save.json.broken"));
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
            sim.Tick();
            var saves = new CountingSaves { LoadError = new FormatException("broken"), SetAsideError = new IOException("locked") };
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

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
            sim.Tick();
            var saves = new CountingSaves { LoadError = new IOException("locked") };
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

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
            sim.Tick();
            var saves = new CountingSaves();
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());
            session.Tick();

            Assert.That(session.TrySave(), Is.True);
            Assert.That(saves.Saves, Is.EqualTo(1));

            saves.SaveError = new IOException("disk full");
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            Assert.That(session.TrySave(), Is.False);

            var unread = new CountingSaves { LoadError = new IOException("locked") };
            var failed = new SaveSession(sim.World, unread, new SimRequestWriter(sim.World), new LoadStatus());
            LogAssert.Expect(LogType.Error, new Regex("will not be overwritten"));
            failed.Tick();
            Assert.That(failed.TrySave(), Is.True, "nothing would be written");
            Assert.That(unread.Saves, Is.Zero);
        }

        /// <summary>Quit without saving turns the quit's save off.</summary>
        [Test]
        public void Session_StopSaving_QuitSavesNothing()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var saves = new CountingSaves();
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());
            session.Tick();

            session.StopSaving();
            session.SaveIfLoaded();

            Assert.That(saves.Saves, Is.Zero);
        }

        [Test]
        public void Session_RepairedLoad_KeepsACopyBeforeSaving()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var saves = new CountingSaves { Report = new SaveLoadReport(new[] { "Character 'a' has an unknown class; it is skipped." }) };
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.Copies, Is.EqualTo(1));
            Assert.That(saves.Saves, Is.EqualTo(1));
        }

        [Test]
        public void Session_RepairedLoadWithoutACopy_NeverOverwritten()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var saves = new CountingSaves { Report = new SaveLoadReport(new[] { "repaired" }), CopyError = new IOException("disk full") };
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

            LogAssert.Expect(LogType.Error, new Regex("will not be overwritten"));
            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.Saves, Is.EqualTo(0));
        }

        [Test]
        public void Session_CleanLoad_NoCopy()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var saves = new CountingSaves { Report = new SaveLoadReport(Array.Empty<string>()) };
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

            session.Tick();

            Assert.That(saves.Copies, Is.EqualTo(0));
        }

        [Test]
        public void Session_QuitSaveFails_LoggedNotThrown()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var saves = new CountingSaves { SaveError = new IOException("disk full") };
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());
            session.Tick();

            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            Assert.DoesNotThrow(session.SaveIfLoaded);
        }

        [Test]
        public void Session_SavesOnlyAfterLoading()
        {
            using var sim = new SimTestWorld();
            var saves = new CountingSaves();
            var session = new SaveSession(sim.World, saves, new SimRequestWriter(sim.World), new LoadStatus());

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
            var session = new SaveSession(sim.World, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())), new SimRequestWriter(sim.World), new LoadStatus());

            LogAssert.Expect(LogType.Error, new Regex("moved to"));
            session.Tick();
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
            var session = new SaveSession(sim.World, CreateService(sim.World, new FileSaveStore(path, new AtomicFile())), new SimRequestWriter(sim.World), new LoadStatus());

            LogAssert.Expect(LogType.Error, new Regex("moved to"));
            session.Tick();

            Assert.That(sim.Gold, Is.EqualTo(250));
            Assert.That(File.ReadAllText(path + ".broken"), Is.EqualTo("garbled"));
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
            var session = new SaveSession(sim.World, CreateService(sim.World, store), requests, new LoadStatus());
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
            var session = new SaveSession(sim.World, new CountingSaves { LoadError = new InvalidOperationException("bug") }, requests, new LoadStatus());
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
            new SaveInstaller(Path.Combine(_directory, "save.json"), new AtomicFile()).Install(builder);
            using var container = builder.Build();

            Assert.That(container.Resolve<ISaveService>(), Is.TypeOf<SaveService>());
            Assert.That(container.Resolve<IReadOnlyList<ITickable>>().OfType<SaveSession>().Count(), Is.EqualTo(1));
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

            public string KeepCopy(string label)
            {
                return label;
            }

            public string SetAside(string label)
            {
                _json = null;
                return label;
            }
        }

        private sealed class CountingSaves : ISaveService
        {
            public int Loads { get; private set; }

            public int Saves { get; private set; }

            public int Copies { get; private set; }

            public int SetAsides { get; private set; }

            public SaveLoadReport? Report { get; set; }

            public Exception? LoadError { get; set; }

            public Exception? SaveError { get; set; }

            public Exception? CopyError { get; set; }

            public Exception? SetAsideError { get; set; }

            public void Save()
            {
                Saves++;
                if (SaveError != null)
                {
                    throw SaveError;
                }
            }

            public SaveLoadReport? Load()
            {
                Loads++;
                if (LoadError != null)
                {
                    throw LoadError;
                }

                return Report;
            }

            public string KeepUnrepairedCopy()
            {
                Copies++;
                if (CopyError != null)
                {
                    throw CopyError;
                }

                return "save.json.before-repair";
            }

            public string SetAsideUnreadable()
            {
                SetAsides++;
                if (SetAsideError != null)
                {
                    throw SetAsideError;
                }

                // Like a file store without a backup: once the broken save is moved, there is no save to load.
                LoadError = null;
                return "save.json.broken";
            }
        }
    }
}
