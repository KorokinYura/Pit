using System;
using System.Collections.Generic;
using Pit.Presentation.Settings;

namespace Pit.UI.Settings
{
    /// <summary>
    /// The settings window's categories in order, each line over one field of the live <see cref="GameSettings"/>; every
    /// default is read from the default-built settings (<see cref="SettingsDefaults"/>), never written here. A category, a
    /// section or a line more is a few lines here and no change to the window.
    /// </summary>
    public sealed class SettingsCatalog
    {
        private const string WindowModeOff = "Only in the built game.";

        // In the buttons' order (Yura, 2026-12-18): Off, Selected, All.
        private readonly PathDisplay[] _paths = { PathDisplay.Off, PathDisplay.Selected, PathDisplay.All };
        // In WindowMode's order.
        private readonly WindowMode[] _windows = { WindowMode.Fullscreen, WindowMode.Windowed };

        public SettingsCatalog(GameSettings settings, SettingsDefaults defaults, IScreen screen)
        {
            var initial = defaults.Settings;
            var autosave = new string[settings.AutosaveChoices.Count + 1];
            for (int i = 0; i < settings.AutosaveChoices.Count; i++)
            {
                autosave[i] = $"Every {settings.AutosaveChoices[i]} min";
            }

            autosave[autosave.Length - 1] = "Off";
            Categories = new[]
            {
                new SettingsCategory("Display", new[]
                {
                    new SettingsSection("Combat text", new[]
                    {
                        Switch("Damage numbers", "Numbers over a unit for the damage it takes.", () => settings.ShowDamageNumbers, isOn => settings.ShowDamageNumbers = isOn, initial.ShowDamageNumbers),
                        Switch("Heal numbers", "Numbers over a unit for the health and mana that skills and potions give back.", () => settings.ShowHealNumbers, isOn => settings.ShowHealNumbers = isOn, initial.ShowHealNumbers),
                        Switch("Regeneration numbers", "Numbers over a unit for the health and mana that come back by themselves.", () => settings.ShowRegenNumbers, isOn => settings.ShowRegenNumbers = isOn, initial.ShowRegenNumbers),
                    }),
                    new SettingsSection("Paths", new[]
                    {
                        new SettingsLine(SettingsLineKind.Choice, "Path display", "The path a character walks, drawn on the ground: nobody's, the selected character's, or every character's in the watched location.", new[] { "Off", "Selected", "All" }, () => PathIndex(settings.Paths), index => settings.Paths = _paths[index], PathIndex(initial.Paths)),
                    }),
                }),
                new SettingsCategory("Screen", new[]
                {
                    new SettingsSection("Window", new[]
                    {
                        new SettingsLine(SettingsLineKind.Choice, "Window mode", screen.IsEditor ? WindowModeOff : "The whole screen, or a window. Alt+Enter switches it too.", new[] { "Fullscreen", "Windowed" }, () => WindowIndex(settings.Window), index => settings.Window = _windows[index], WindowIndex(initial.Window), !screen.IsEditor),
                    }),
                }),
                new SettingsCategory("Game", new[]
                {
                    new SettingsSection("Saving", new[]
                    {
                        new SettingsLine(SettingsLineKind.Stepper, "Autosave", "How often the game saves itself while it runs.", autosave, () => AutosaveIndex(settings, settings.AutosaveMinutes), index => settings.AutosaveMinutes = index < settings.AutosaveChoices.Count ? settings.AutosaveChoices[index] : 0, AutosaveIndex(settings, initial.AutosaveMinutes)),
                        new SettingsLine(SettingsLineKind.Note, "The game also saves when it closes.", "Whatever the autosave interval.", Array.Empty<string>(), () => 0, _ => { }, 0),
                    }),
                }),
            };
        }

        public IReadOnlyList<SettingsCategory> Categories { get; }

        private SettingsLine Switch(string label, string tooltip, Func<bool> get, Action<bool> set, bool initial)
        {
            return new SettingsLine(SettingsLineKind.Switch, label, tooltip, Array.Empty<string>(), () => get() ? 1 : 0, value => set(value != 0), initial ? 1 : 0);
        }

        // Loops, not Array.IndexOf: an enum compared through the default comparer may box, and the window reads every frame.
        private int PathIndex(PathDisplay paths)
        {
            for (int i = 0; i < _paths.Length; i++)
            {
                if (_paths[i] == paths)
                {
                    return i;
                }
            }

            return 0;
        }

        private int WindowIndex(WindowMode window)
        {
            for (int i = 0; i < _windows.Length; i++)
            {
                if (_windows[i] == window)
                {
                    return i;
                }
            }

            return 0;
        }

        /// <summary>A choice's index; Off after them all.</summary>
        private int AutosaveIndex(GameSettings settings, int minutes)
        {
            var choices = settings.AutosaveChoices;
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i] == minutes)
                {
                    return i;
                }
            }

            return choices.Count;
        }
    }
}
