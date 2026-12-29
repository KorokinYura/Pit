using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation.Settings;
using Pit.Save;
using Pit.Tests.Support;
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
            store.Save(Settings(s => { s.ShowDamageNumbers = false; s.ShowHealNumbers = true; }));
            var loaded = TestSettings.Make();
            store.Load(loaded);
            Assert.That(loaded.ShowDamageNumbers, Is.False);
            Assert.That(loaded.ShowHealNumbers, Is.True);

            store.Save(Settings(s => { s.ShowDamageNumbers = true; s.ShowHealNumbers = false; }));
            var reloaded = TestSettings.Make();
            new SettingsStore(_path, new AtomicFile()).Load(reloaded);
            Assert.That(reloaded.ShowDamageNumbers, Is.True);
            Assert.That(reloaded.ShowHealNumbers, Is.False);
            Assert.That(File.Exists(_path + ".tmp"), Is.False, "the temporary file replaced the settings");
        }

        [Test]
        public void NewFields_RoundTrip()
        {
            var store = new SettingsStore(_path, new AtomicFile());
            store.Save(Settings(s =>
            {
                s.Paths = PathDisplay.Off;
                s.HealthBars = HealthBarDisplay.KeyOnly;
                s.Wind = WindChoice.Strong;
                s.ShowHelmets = false;
                s.ShakeOnCrit = true;
                s.Window = WindowMode.Windowed;
                s.Statistics = StatisticsDisplay.Details;
                s.AutosaveMinutes = 2;
            }));

            var loaded = TestSettings.Make();
            new SettingsStore(_path, new AtomicFile()).Load(loaded);

            Assert.That(loaded.Paths, Is.EqualTo(PathDisplay.Off));
            Assert.That(loaded.HealthBars, Is.EqualTo(HealthBarDisplay.KeyOnly));
            Assert.That(loaded.Wind, Is.EqualTo(WindChoice.Strong));
            Assert.That(loaded.ShowHelmets, Is.False);
            Assert.That(loaded.ShakeOnCrit, Is.True);
            Assert.That(loaded.Window, Is.EqualTo(WindowMode.Windowed));
            Assert.That(loaded.Statistics, Is.EqualTo(StatisticsDisplay.Details));
            Assert.That(loaded.AutosaveMinutes, Is.EqualTo(2));

            store.Save(Settings(s =>
            {
                s.Paths = PathDisplay.All;
                s.AutosaveMinutes = 0;
            }));
            var reloaded = TestSettings.Make();
            store.Load(reloaded);
            Assert.That(reloaded.Paths, Is.EqualTo(PathDisplay.All));
            Assert.That(reloaded.Window, Is.EqualTo(WindowMode.Fullscreen));
            Assert.That(reloaded.AutosaveMinutes, Is.EqualTo(0), "Off round-trips");
        }

        /// <summary>A settings.json from before the visual pass.</summary>
        [Test]
        public void OldFile_HealthBarsWounded_HelmetsShown_NoShake_WindChanging_StatisticsOff()
        {
            File.WriteAllText(_path, "{\"ShowDamageNumbers\":false,\"ShowHealNumbers\":true,\"Paths\":1,\"Window\":1,\"AutosaveMinutes\":2}");
            var settings = TestSettings.Make();

            new SettingsStore(_path, new AtomicFile()).Load(settings);

            Assert.That(settings.Paths, Is.EqualTo(PathDisplay.All), "precondition: the file was read");
            Assert.That(settings.HealthBars, Is.EqualTo(HealthBarDisplay.Wounded));
            Assert.That(settings.ShowHelmets, Is.True);
            Assert.That(settings.ShakeOnCrit, Is.False);
            Assert.That(settings.Wind, Is.EqualTo(WindChoice.Changing));
            Assert.That(settings.Statistics, Is.EqualTo(StatisticsDisplay.Off));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void FileWithoutNewFields_KeepsDefaults()
        {
            // An M5b settings.json: only the two number switches.
            File.WriteAllText(_path, "{\n    \"ShowDamageNumbers\": false,\n    \"ShowHealNumbers\": true\n}");
            // Values other than the defaults, so a load that zeroed a missing field would show.
            var settings = Settings(s =>
            {
                s.Paths = PathDisplay.All;
                s.HealthBars = HealthBarDisplay.Always;
                s.Wind = WindChoice.Calm;
                s.ShowHelmets = false;
                s.ShakeOnCrit = true;
                s.Window = WindowMode.Windowed;
                s.Statistics = StatisticsDisplay.Fps;
                s.AutosaveMinutes = 2;
            });

            new SettingsStore(_path, new AtomicFile()).Load(settings);

            Assert.That(settings.ShowDamageNumbers, Is.False, "the saved switch");
            Assert.That(settings.Paths, Is.EqualTo(PathDisplay.All), "a missing field keeps its value");
            Assert.That(settings.HealthBars, Is.EqualTo(HealthBarDisplay.Always));
            Assert.That(settings.Wind, Is.EqualTo(WindChoice.Calm));
            Assert.That(settings.ShowHelmets, Is.False);
            Assert.That(settings.ShakeOnCrit, Is.True);
            Assert.That(settings.Window, Is.EqualTo(WindowMode.Windowed));
            Assert.That(settings.Statistics, Is.EqualTo(StatisticsDisplay.Fps));
            Assert.That(settings.AutosaveMinutes, Is.EqualTo(2));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void UnknownEnumOrAutosaveNotAChoice_Default_OneWarning()
        {
            File.WriteAllText(_path, "{\"ShowDamageNumbers\":false,\"Paths\":7,\"HealthBars\":3,\"Wind\":4,\"Window\":-1,\"Statistics\":3,\"AutosaveMinutes\":3}");
            var settings = TestSettings.Make();

            LogAssert.Expect(LogType.Warning, new Regex("Paths.*HealthBars.*Wind 4.*Window.*Statistics 3.*AutosaveMinutes"));
            new SettingsStore(_path, new AtomicFile()).Load(settings);
            LogAssert.NoUnexpectedReceived();

            Assert.That(settings.ShowDamageNumbers, Is.False, "the valid field still loads");
            Assert.That(settings.Paths, Is.EqualTo(PathDisplay.Selected));
            Assert.That(settings.HealthBars, Is.EqualTo(HealthBarDisplay.Wounded));
            Assert.That(settings.Wind, Is.EqualTo(WindChoice.Changing));
            Assert.That(settings.Window, Is.EqualTo(WindowMode.Fullscreen));
            Assert.That(settings.Statistics, Is.EqualTo(StatisticsDisplay.Off));
            Assert.That(settings.AutosaveMinutes, Is.EqualTo(TestSettings.DefaultAutosaveMinutes));

            File.WriteAllText(_path, "{\"Paths\":1,\"AutosaveMinutes\":-5}");
            var other = TestSettings.Make();
            LogAssert.Expect(LogType.Warning, new Regex("AutosaveMinutes"));
            new SettingsStore(_path, new AtomicFile()).Load(other);
            LogAssert.NoUnexpectedReceived();
            Assert.That(other.Paths, Is.EqualTo(PathDisplay.All));
            Assert.That(other.AutosaveMinutes, Is.EqualTo(TestSettings.DefaultAutosaveMinutes));
        }

        [Test]
        public void MissingFile_Defaults()
        {
            var settings = TestSettings.Make();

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
            var settings = TestSettings.Make();

            new SettingsStore(_path, new AtomicFile()).Load(settings);

            Assert.That(settings.ShowDamageNumbers, Is.False, "the saved switch");
            Assert.That(settings.ShowHealNumbers, Is.True, "the missing switch keeps its default");
        }

        [Test]
        public void OldSettingsFile_RegenNumbersOff()
        {
            var store = new SettingsStore(_path, new AtomicFile());
            store.Save(Settings(s => s.ShowRegenNumbers = true));
            var saved = TestSettings.Make();
            store.Load(saved);
            Assert.That(saved.ShowRegenNumbers, Is.True, "precondition: the file keeps it");

            // A file written before the regeneration switch existed.
            File.WriteAllText(_path, "{\"ShowDamageNumbers\":true,\"ShowHealNumbers\":true,\"Paths\":1,\"Window\":0,\"AutosaveMinutes\":5}");
            var settings = TestSettings.Make();
            store.Load(settings);

            Assert.That(settings.ShowRegenNumbers, Is.False);
            Assert.That(settings.Paths, Is.EqualTo(PathDisplay.All), "the rest is read");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void BrokenFile_DefaultsAndWarning()
        {
            File.WriteAllText(_path, "{ not json");
            var store = new SettingsStore(_path, new AtomicFile());
            var settings = TestSettings.Make();

            LogAssert.Expect(LogType.Warning, new Regex("settings"));
            store.Load(settings);

            Assert.That(settings.ShowDamageNumbers, Is.True);
            Assert.That(settings.ShowHealNumbers, Is.True);

            settings.ShowHealNumbers = false;
            store.Save(settings);
            var loaded = TestSettings.Make();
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
            var settings = Settings(s => s.ShowDamageNumbers = false);

            LogAssert.Expect(LogType.Warning, new Regex("settings"));
            Assert.DoesNotThrow(() => store.Save(settings));

            Assert.That(settings.ShowDamageNumbers, Is.False, "the switch still applies this session");
        }

        [Test]
        public void SettingsFile_InTheSaveDirectory_NotTheSave()
        {
            var location = new SaveLocation();
            string savePath = location.SaveFile(_directory, 1);
            new FileSaveStore(savePath, new AtomicFile()).Write("{\"Version\":1}");

            new SettingsStore(location.SettingsFile(_directory), new AtomicFile()).Save(Settings(s => s.ShowDamageNumbers = false));

            Assert.That(Path.GetDirectoryName(_path), Is.EqualTo(Path.GetDirectoryName(savePath)), "next to the save");
            Assert.That(Path.GetFileName(_path), Is.EqualTo("settings.json"));
            Assert.That(Path.GetFileName(savePath), Is.EqualTo("save.json"));
            Assert.That(File.Exists(_path), Is.True);
            Assert.That(File.ReadAllText(savePath), Is.EqualTo("{\"Version\":1}"), "the save is untouched");
        }

        private GameSettings Settings(System.Action<GameSettings> change)
        {
            var settings = TestSettings.Make();
            change(settings);
            return settings;
        }
    }
}
