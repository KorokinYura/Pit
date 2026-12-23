namespace Pit.Presentation.Settings
{
    /// <summary>How strong the wind blows; Changing goes between Light and Strong by itself. Saved as a number in the settings file: values are only appended.</summary>
    public enum WindChoice
    {
        Changing = 0,
        Calm = 1,
        Light = 2,
        Strong = 3,
    }
}
