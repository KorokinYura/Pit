using UnityEngine;

namespace Pit.Presentation.Settings
{
    /// <summary>
    /// Keeps the window and <see cref="GameSettings.Window"/> agreeing, once per frame before anything is drawn. At start
    /// and whenever the setting changes it switches the window (Windowed at <see cref="PresentationConfig.WindowedSize"/>);
    /// when the player switches the window outside the settings (Alt+Enter) the setting follows and is saved once. A
    /// switch shows only after the frame, so until the window shows the mode asked for it is not read back. Nothing in the
    /// editor, whose game view has no window mode.
    /// </summary>
    public sealed class ScreenMode
    {
        private readonly IScreen _screen;
        private readonly GameSettings _settings;
        private readonly ISettingsStore _store;
        private readonly PresentationConfig _config;
        private bool _started;
        private bool _switching;
        private WindowMode _shown;

        public ScreenMode(IScreen screen, GameSettings settings, ISettingsStore store, PresentationConfig config)
        {
            _screen = screen;
            _settings = settings;
            _store = store;
            _config = config;
        }

        public void Sync()
        {
            if (_screen.IsEditor)
            {
                return;
            }

            if (!_started)
            {
                _started = true;
                // The window keeps its own mode and size between runs; it is switched only when it disagrees.
                _shown = Read();
            }

            if (_settings.Window != _shown)
            {
                Apply(_settings.Window);
                return;
            }

            WindowMode read = Read();
            if (_switching)
            {
                // Until the switch shows, the old mode read back is no change of the player's.
                _switching = read != _shown;
                return;
            }

            if (read != _shown)
            {
                _shown = read;
                _settings.Window = read;
                _store.Save(_settings);
            }
        }

        private void Apply(WindowMode mode)
        {
            _shown = mode;
            _switching = true;
            _screen.SetMode(mode == WindowMode.Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow, _config.WindowedSize);
        }

        private WindowMode Read()
        {
            // Exclusive or maximized full screen is still full screen to the player.
            return _screen.Mode == FullScreenMode.Windowed ? WindowMode.Windowed : WindowMode.Fullscreen;
        }
    }
}
