using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Save;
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
            var store = new FileSaveStore(Path.Combine(_directory, "save.json"));

            store.Write("x");

            Assert.That(store.TryRead(out string json), Is.True);
            Assert.That(json, Is.EqualTo("x"));
            Assert.That(Directory.GetFiles(_directory), Is.EqualTo(new[] { Path.Combine(_directory, "save.json") }), "no .tmp file left");
        }

        [Test]
        public void FileStore_WriteTwice_ReplacesTheSave()
        {
            var store = new FileSaveStore(Path.Combine(_directory, "save.json"));

            store.Write("first");
            store.Write("second");

            store.TryRead(out string json);
            Assert.That(json, Is.EqualTo("second"));
            Assert.That(Directory.GetFiles(_directory).Length, Is.EqualTo(1));
        }

        [Test]
        public void FileStore_MissingFile_ReadsNothing()
        {
            var store = new FileSaveStore(Path.Combine(_directory, "save.json"));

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
            var session = new SaveSession(sim.World, saves);

            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(0), "the player state does not exist before the first tick");

            sim.Tick();
            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(1));

            session.Tick();
            Assert.That(saves.Loads, Is.EqualTo(1));
        }

        [Test]
        public void Session_UnreadableSave_LoggedNotRetried()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var saves = new CountingSaves { LoadError = new FormatException("broken") };
            var session = new SaveSession(sim.World, saves);

            LogAssert.Expect(LogType.Error, new Regex("will not be overwritten"));
            session.Tick();
            session.Tick();
            session.SaveIfLoaded();

            Assert.That(saves.Loads, Is.EqualTo(1));
            Assert.That(saves.Saves, Is.EqualTo(0), "a save that failed to load is never overwritten");
        }

        [Test]
        public void Session_SavesOnlyAfterLoading()
        {
            using var sim = new SimTestWorld();
            var saves = new CountingSaves();
            var session = new SaveSession(sim.World, saves);

            session.SaveIfLoaded();
            Assert.That(saves.Saves, Is.EqualTo(0), "quitting before the load must not write an empty save");

            sim.Tick();
            session.Tick();
            session.SaveIfLoaded();
            Assert.That(saves.Saves, Is.EqualTo(1));
        }

        [Test]
        public void Container_ResolvesSaveService()
        {
            using var world = new World("DI");
            var builder = new ContainerBuilder();
            new SimInstaller(world).Install(builder);
            new SaveInstaller(Path.Combine(_directory, "save.json")).Install(builder);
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
        }

        private sealed class CountingSaves : ISaveService
        {
            public int Loads { get; private set; }

            public Exception? LoadError { get; set; }

            public int Saves { get; private set; }

            public void Save()
            {
                Saves++;
            }

            public SaveLoadReport? Load()
            {
                Loads++;
                if (LoadError != null)
                {
                    throw LoadError;
                }

                return null;
            }
        }
    }
}
