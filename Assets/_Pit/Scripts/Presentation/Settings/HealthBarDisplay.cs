namespace Pit.Presentation.Settings
{
    /// <summary>Whose health bar the map draws. Saved as a number in the settings file: values are only appended.</summary>
    public enum HealthBarDisplay
    {
        Wounded = 0,
        Always = 1,
        /// <summary>Every unit's, only while left Alt is held (<see cref="Input.FieldDetails.IsHeld"/>); a tap shows none.</summary>
        KeyOnly = 2,
    }
}
