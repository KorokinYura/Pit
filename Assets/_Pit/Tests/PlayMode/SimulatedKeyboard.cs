using System;
using UnityEngine.InputSystem;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// A keyboard whose keys reach the game in a batchmode editor, which has no focused game view. Dispose removes it and
    /// puts the input settings back.
    /// </summary>
    public sealed class SimulatedKeyboard : IDisposable
    {
        private readonly InputSettings.BackgroundBehavior _previousBackground;
        private readonly InputSettings.EditorInputBehaviorInPlayMode _previousEditorInput;

        public SimulatedKeyboard()
        {
            var settings = InputSystem.settings;
            _previousBackground = settings.backgroundBehavior;
            _previousEditorInput = settings.editorInputBehaviorInPlayMode;
            try
            {
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                // After the settings: the keys of a keyboard added before them never reach the game.
                Device = InputSystem.AddDevice<Keyboard>();
            }
            catch
            {
                RestoreSettings();
                throw;
            }
        }

        public Keyboard Device { get; }

        public void Dispose()
        {
            InputSystem.RemoveDevice(Device);
            RestoreSettings();
        }

        private void RestoreSettings()
        {
            var settings = InputSystem.settings;
            settings.backgroundBehavior = _previousBackground;
            settings.editorInputBehaviorInPlayMode = _previousEditorInput;
        }
    }
}
