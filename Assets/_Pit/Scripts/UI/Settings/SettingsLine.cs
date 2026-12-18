using System;
using System.Collections.Generic;

namespace Pit.UI.Settings
{
    /// <summary>
    /// One line of the settings window, one model for every kind: an <c>int</c> value read from and written to the game's
    /// settings (a switch 0 or 1, a choice or a stepper the index of its option), the value it has by default and whether
    /// the player may change it here.
    /// </summary>
    public sealed class SettingsLine
    {
        public SettingsLine(SettingsLineKind kind, string label, string tooltip, IReadOnlyList<string> options, Func<int> get, Action<int> set, int @default, bool isEnabled = true)
        {
            Kind = kind;
            Label = label;
            Tooltip = tooltip;
            Options = options;
            Get = get;
            Set = set;
            Default = @default;
            IsEnabled = isEnabled;
        }

        public SettingsLineKind Kind { get; }

        public string Label { get; }

        /// <summary>What the line does; on a line that is off, why it is.</summary>
        public string Tooltip { get; }

        /// <summary>A choice's button labels or a stepper's value texts, in the value's order; none for a switch or a note.</summary>
        public IReadOnlyList<string> Options { get; }

        public Func<int> Get { get; }

        public Action<int> Set { get; }

        public int Default { get; }

        /// <summary>False: drawn dim, and the player can't change it.</summary>
        public bool IsEnabled { get; }

        public bool IsDefault => Get() == Default;

        /// <summary>A switch's value after a click: the other one.</summary>
        public int Toggled(int value)
        {
            return value == 0 ? 1 : 0;
        }

        /// <summary>A stepper's value a step on, going round its options: a step past the last is the first.</summary>
        public int Stepped(int value, int step)
        {
            int count = Options.Count;
            return ((value + step) % count + count) % count;
        }
    }
}
