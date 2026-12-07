using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation.Settings;
using Pit.Save;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.App
{
    public sealed class SettingsStoreTests
    {
        private string _directory = null!;
        private string _path = null!;

        [SetUp]
        public void CreateDirectory()
        {
            _directory = Path.Combine(Path.GetTempPath(), "pit-settings-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = new SaveLocation().SettingsFile(_directory);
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
        public void Settings_RoundTrip()
        {
            var store = new SettingsStore(_path, new AtomicFile());
            store.Save(new DisplaySettings { ShowDamageNumbers = false, ShowHealNumbers = true });
            var loaded = new DisplaySettings();
            store.Load(loaded);
            Assert.That(loaded.ShowDamageNumbers, Is.False);
            Assert.That(loaded.ShowHealNumbers, Is.True);

            store.Save(new DisplaySettings { ShowDamageNumbers = true, ShowHealNumbers = false });
            var reloaded = new DisplaySettings();
            new SettingsStore(_path, new AtomicFile()).Load(reloaded);
            Assert.That(reloaded.ShowDamageNumbers, Is.True);
            Assert.That(reloaded.ShowHealNumbers, Is.False);
            Assert.That(File.Exists(_path + ".tmp"), Is.False, "the temporary file replaced the settings");
        }

        [Test]
        public void MissingFile_Defaults()
        {
            var settings = new DisplaySettings();

            new SettingsStore(_path, new AtomicFile()).Load(settings);

            Assert.That(settings.ShowDamageNumbers, Is.True);
            Assert.That(settings.ShowHealNumbers, Is.True);
            Assert.That(File.Exists(_path), Is.False, "loading writes nothing");
        }

        [Test]
        public void MissingSwitch_KeepsItsDefault()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // A file written before the heal switch existed.
            File.WriteAllText(_path, "{\"ShowDamageNumbers\":false}");
            var settings = new DisplaySettings();

            new SettingsStore(_path, new AtomicFile()).Load(settings);

            Assert.That(settings.ShowDamageNumbers, Is.False, "the saved switch");
            Assert.That(settings.ShowHealNumbers, Is.True, "the missing switch keeps its default");
        }

        [Test]
        public void BrokenFile_DefaultsAndWarning()
        {
            File.WriteAllText(_path, "{ not json");
            var store = new SettingsStore(_path, new AtomicFile());
            var settings = new DisplaySettings();

            LogAssert.Expect(LogType.Warning, new Regex("settings"));
            store.Load(settings);

            Assert.That(settings.ShowDamageNumbers, Is.True);
            Assert.That(settings.ShowHealNumbers, Is.True);

            settings.ShowHealNumbers = false;
            store.Save(settings);
            var loaded = new DisplaySettings();
            store.Load(loaded);
            Assert.That(loaded.ShowHealNumbers, Is.False, "the next save replaced the broken file");
        }

        [Test]
        public void FailedSave_WarnsAndKeepsTheSwitch()
        {
            // A file where the settings' directory should be: the write can't create it.
            string blocker = Path.Combine(_directory, "blocker");
            File.WriteAllText(blocker, "x");
            var store = new SettingsStore(Path.Combine(blocker, "settings.json"), new AtomicFile());
            var settings = new DisplaySettings { ShowDamageNumbers = false };

            LogAssert.Expect(LogType.Warning, new Regex("settings"));
            Assert.DoesNotThrow(() => store.Save(settings));

            Assert.That(settings.ShowDamageNumbers, Is.False, "the switch still applies this session");
        }

        [Test]
        public void SettingsFile_InTheSaveDirectory_NotTheSave()
        {
            var location = new SaveLocation();
            string savePath = location.SaveFile(_directory);
            new FileSaveStore(savePath, new AtomicFile()).Write("{\"Version\":1}");

            new SettingsStore(location.SettingsFile(_directory), new AtomicFile()).Save(new DisplaySettings { ShowDamageNumbers = false });

            Assert.That(Path.GetDirectoryName(_path), Is.EqualTo(Path.GetDirectoryName(savePath)), "next to the save");
            Assert.That(Path.GetFileName(_path), Is.EqualTo("settings.json"));
            Assert.That(Path.GetFileName(savePath), Is.EqualTo("save.json"));
            Assert.That(File.Exists(_path), Is.True);
            Assert.That(File.ReadAllText(savePath), Is.EqualTo("{\"Version\":1}"), "the save is untouched");
        }
    }
}
