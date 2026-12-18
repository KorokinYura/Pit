namespace Pit.UI.Settings
{
    /// <summary>How a settings line is drawn and changed.</summary>
    public enum SettingsLineKind
    {
        /// <summary>A checkbox: 0 off, 1 on.</summary>
        Switch = 0,
        /// <summary>A row of buttons, one chosen: the value is the chosen one's index.</summary>
        Choice = 1,
        /// <summary>Arrows round a value text, going round: the value is the text's index.</summary>
        Stepper = 2,
        /// <summary>A dim line of text with no value.</summary>
        Note = 3,
    }
}
