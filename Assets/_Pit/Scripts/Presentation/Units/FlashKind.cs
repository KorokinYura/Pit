namespace Pit.Presentation.Units
{
    /// <summary>Why a unit flashes, which gives the flash its color (<see cref="PresentationConfig"/>).</summary>
    public enum FlashKind
    {
        /// <summary>An enemy that is hit.</summary>
        Enemy,

        /// <summary>A character that is hit.</summary>
        Character,

        /// <summary>Anyone who is healed.</summary>
        Heal,
    }
}
