namespace Pit.Presentation.Units
{
    /// <summary>
    /// The sprite layers a unit view draws: the body and the gear of the main equipment slots, the cloak on two (its
    /// cloth behind the body on <see cref="Cloak"/>, its shoulders on <see cref="CloakOver"/>), and a character's hair and
    /// beard (its appearance). Sorted by
    /// <see cref="PresentationConfig.LayerOrder"/>; values are only appended (the config stores them).
    /// </summary>
    public enum UnitLayer
    {
        Body,
        MainHand,
        OffHand,
        Helmet,
        Armor,
        Gloves,
        Boots,
        Cloak,
        CloakOver,
        Hair,
        Beard,
    }
}
