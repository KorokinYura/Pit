using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class ScreenModeTests
    {
        private PresentationConfig _config = null!;

        [SetUp]
        public void CreateConfig()
        {
            _config = ScriptableObject.CreateInstance<PresentationConfig>();
            _config.WindowedSize = new int2(1600, 900);
        }

        [TearDown]
        public void DestroyConfig()
        {
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void WindowChange_AppliedOnce_WindowedAtConfiguredSize_NothingInEditor()
        {
            var settings = TestSettings.Make();
            var screen = new FakeScreen(FullScreenMode.FullScreenWindow);
            var store = new RecordingSettingsStore();
            var mode = new ScreenMode(screen, settings, store, _config);

            mode.Sync();
            Assert.That(screen.Switches, Is.Empty, "the window already shows the saved mode");

            settings.Window = WindowMode.Windowed;
            mode.Sync();
            mode.Sync();
            mode.Sync();
            Assert.That(screen.Switches.Count, Is.EqualTo(1), "applied once");
            Assert.That(screen.Switches[0].Mode, Is.EqualTo(FullScreenMode.Windowed));
            Assert.That(screen.Switches[0].WindowedSize, Is.EqualTo(new int2(1600, 900)));

            settings.Window = WindowMode.Fullscreen;
            mode.Sync();
            mode.Sync();
            Assert.That(screen.Switches.Count, Is.EqualTo(2));
            Assert.That(screen.Switches[1].Mode, Is.EqualTo(FullScreenMode.FullScreenWindow));
            Assert.That(store.Saved, Is.Empty, "a change made in the settings is saved by whoever made it");

            var editorSettings = TestSettings.Make();
            editorSettings.Window = WindowMode.Windowed;
            var editor = new FakeScreen(FullScreenMode.FullScreenWindow, isEditor: true);
            var editorStore = new RecordingSettingsStore();
            var editorMode = new ScreenMode(editor, editorSettings, editorStore, _config);
            editorMode.Sync();
            editor.Mode = FullScreenMode.Windowed;
            editorMode.Sync();
            editorSettings.Window = WindowMode.Fullscreen;
            editorMode.Sync();
            Assert.That(editor.Switches, Is.Empty, "nothing in the editor");
            Assert.That(editorStore.Saved, Is.Empty);
        }

        [Test]
        public void StartInOtherMode_AppliesTheSetting()
        {
            var settings = TestSettings.Make();
            settings.Window = WindowMode.Windowed;
            var screen = new FakeScreen(FullScreenMode.FullScreenWindow);
            var store = new RecordingSettingsStore();
            var mode = new ScreenMode(screen, settings, store, _config);

            mode.Sync();
            mode.Sync();

            Assert.That(screen.Switches.Count, Is.EqualTo(1));
            Assert.That(screen.Switches[0].Mode, Is.EqualTo(FullScreenMode.Windowed));
            Assert.That(settings.Window, Is.EqualTo(WindowMode.Windowed));
            Assert.That(store.Saved, Is.Empty);
        }

        [Test]
        public void ModeSwitchedOutside_SettingFollows_SavedOnce()
        {
            var settings = TestSettings.Make();
            var screen = new FakeScreen(FullScreenMode.FullScreenWindow);
            var store = new RecordingSettingsStore();
            var mode = new ScreenMode(screen, settings, store, _config);
            mode.Sync();

            // Alt+Enter.
            screen.Mode = FullScreenMode.Windowed;
            mode.Sync();
            mode.Sync();

            Assert.That(settings.Window, Is.EqualTo(WindowMode.Windowed));
            Assert.That(store.Saved.Count, Is.EqualTo(1), "saved once");
            Assert.That(store.Saved[0].Window, Is.EqualTo(WindowMode.Windowed));
            Assert.That(screen.Switches, Is.Empty, "the window is left as the player made it");

            screen.Mode = FullScreenMode.ExclusiveFullScreen;
            mode.Sync();
            Assert.That(settings.Window, Is.EqualTo(WindowMode.Fullscreen), "any full-screen mode is Fullscreen");
            Assert.That(store.Saved.Count, Is.EqualTo(2));
        }

        [Test]
        public void SwitchNotShownYet_NotTakenForAnOutsideChange()
        {
            var settings = TestSettings.Make();
            var screen = new SlowScreen(FullScreenMode.FullScreenWindow);
            var store = new RecordingSettingsStore();
            var mode = new ScreenMode(screen, settings, store, _config);
            mode.Sync();

            settings.Window = WindowMode.Windowed;
            mode.Sync();
            // The switch shows a frame later: until then the screen still reads full screen.
            mode.Sync();
            screen.Finish();
            mode.Sync();

            Assert.That(settings.Window, Is.EqualTo(WindowMode.Windowed));
            Assert.That(store.Saved, Is.Empty);
            Assert.That(screen.Asked, Is.EqualTo(1));
        }

        /// <summary>A screen whose switch shows only when the test says so, as a real one's shows after the frame.</summary>
        private sealed class SlowScreen : IScreen
        {
            private FullScreenMode _pending;

            public SlowScreen(FullScreenMode mode)
            {
                Mode = mode;
                _pending = mode;
            }

            public FullScreenMode Mode { get; private set; }

            public bool IsEditor => false;

            public bool IsFocused => true;

            public int Asked { get; private set; }

            public void SetMode(FullScreenMode mode, int2 windowedSize)
            {
                Asked++;
                _pending = mode;
            }

            public void Finish()
            {
                Mode = _pending;
            }
        }
    }
}
