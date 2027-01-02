using System;
using System.Collections.Generic;
using Pit.Presentation.Settings;
using Unity.Collections.LowLevel.Unsafe;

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
        // In HealthBarDisplay's order.
        private readonly HealthBarDisplay[] _healthBars = { HealthBarDisplay.Wounded, HealthBarDisplay.Always, HealthBarDisplay.KeyOnly };
        // In WindChoice's order.
        private readonly WindChoice[] _winds = { WindChoice.Changing, WindChoice.Calm, WindChoice.Light, WindChoice.Strong };
        // In WindowMode's order.
        private readonly WindowMode[] _windows = { WindowMode.Fullscreen, WindowMode.Windowed };
        // In StatisticsDisplay's order.
        private readonly StatisticsDisplay[] _statistics = { StatisticsDisplay.Off, StatisticsDisplay.Fps, StatisticsDisplay.Details };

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
                    new SettingsSection("Combat", new[]
                    {
                        Switch("Damage numbers", "Numbers over a unit for the damage it takes, with the words Block and Parry.", () => settings.ShowDamageNumbers, isOn => settings.ShowDamageNumbers = isOn, initial.ShowDamageNumbers),
                        Switch("Heal numbers", "Numbers over a unit for the health and mana that skills and potions give back.", () => settings.ShowHealNumbers, isOn => settings.ShowHealNumbers = isOn, initial.ShowHealNumbers),
                        Switch("Regeneration numbers", "Numbers over a unit for the health and mana that come back by themselves.", () => settings.ShowRegenNumbers, isOn => settings.ShowRegenNumbers = isOn, initial.ShowRegenNumbers),
                        Switch("Screen shake", "The view shakes a little when one of your characters lands a critical hit.", () => settings.ShakeOnCrit, isOn => settings.ShakeOnCrit = isOn, initial.ShakeOnCrit),
                    }),
                    new SettingsSection("Paths", new[]
                    {
                        new SettingsLine(SettingsLineKind.Choice, "Path display", "The path a character walks, drawn on the ground: nobody's, the selected character's, or every character's in the watched location.", new[] { "Off", "Selected", "All" }, () => IndexOf(_paths, settings.Paths), index => settings.Paths = _paths[index], IndexOf(_paths, initial.Paths)),
                    }),
                    new SettingsSection("Field", new[]
                    {
                        new SettingsLine(SettingsLineKind.Choice, "Health bars", "The health bars over units: only the wounded ones', every unit's, or every unit's only while left Alt is held.", new[] { "Wounded", "Always", "On Alt" }, () => IndexOf(_healthBars, settings.HealthBars), index => settings.HealthBars = _healthBars[index], IndexOf(_healthBars, initial.HealthBars)),
                    }),
                    new SettingsSection("Characters", new[]
                    {
                        Switch("Helmets", "Helmets and hoods drawn on your characters. Off shows their hair; the helmet still protects.", () => settings.ShowHelmets, isOn => settings.ShowHelmets = isOn, initial.ShowHelmets),
                    }),
                }),
                new SettingsCategory("Screen", new[]
                {
                    new SettingsSection("Window", new[]
                    {
                        new SettingsLine(SettingsLineKind.Choice, "Window mode", screen.IsEditor ? WindowModeOff : "The whole screen, or a window. Alt+Enter switches it too.", new[] { "Fullscreen", "Windowed" }, () => IndexOf(_windows, settings.Window), index => settings.Window = _windows[index], IndexOf(_windows, initial.Window), !screen.IsEditor),
                    }),
                    new SettingsSection("Performance", new[]
                    {
                        new SettingsLine(SettingsLineKind.Choice, "Statistics", "In the top right corner: the frames per second, or also a graph of the frame times, the processor's and the graphics card's time per frame, the memory and the units.", new[] { "Off", "FPS", "Details" }, () => IndexOf(_statistics, settings.Statistics), index => settings.Statistics = _statistics[index], IndexOf(_statistics, initial.Statistics)),
                    }),
                }),
                new SettingsCategory("Game", new[]
                {
                    new SettingsSection("Saving", new[]
                    {
                        new SettingsLine(SettingsLineKind.Stepper, "Autosave", "How often the game saves itself while it runs.", autosave, () => AutosaveIndex(settings, settings.AutosaveMinutes), index => settings.AutosaveMinutes = index < settings.AutosaveChoices.Count ? settings.AutosaveChoices[index] : 0, AutosaveIndex(settings, initial.AutosaveMinutes)),
                        new SettingsLine(SettingsLineKind.Note, "The game also saves when you leave it.", "To the menu or to the desktop, whatever the autosave interval.", Array.Empty<string>(), () => 0, _ => { }, 0),
                    }),
                }),
                // A test tab (Yura, 2026-12-23): later weather settings come here too.
                new SettingsCategory("Weather", new[]
                {
                    new SettingsSection("Wind", new[]
                    {
                        // A stepper: a choice line has three buttons at most.
                        new SettingsLine(SettingsLineKind.Stepper, "Wind", "How the wind sways the trees, bushes and grass. Changing: light, with strong spells now and then. Calm: no wind. Light and Strong: always so.", new[] { "Changing", "Calm", "Light", "Strong" }, () => IndexOf(_winds, settings.Wind), index => settings.Wind = _winds[index], IndexOf(_winds, initial.Wind)),
                        new SettingsLine(SettingsLineKind.Note, "This tab is for testing the weather.", "It may change or go before the release.", Array.Empty<string>(), () => 0, _ => { }, 0),
                    }),
                }),
            };
        }

        public IReadOnlyList<SettingsCategory> Categories { get; }

        private SettingsLine Switch(string label, string tooltip, Func<bool> get, Action<bool> set, bool initial)
        {
            return new SettingsLine(SettingsLineKind.Switch, label, tooltip, Array.Empty<string>(), () => get() ? 1 : 0, value => set(value != 0), initial ? 1 : 0);
        }

        /// <summary>A choice's index in its buttons' order; the first for a value that has no button.</summary>
        private int IndexOf<T>(T[] choices, T value) where T : struct, Enum
        {
            // Not Array.IndexOf: an enum compared through the default comparer may box, and the window reads every frame.
            int number = UnsafeUtility.EnumToInt(value);
            for (int i = 0; i < choices.Length; i++)
            {
                if (UnsafeUtility.EnumToInt(choices[i]) == number)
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
