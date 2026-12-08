namespace Pit.Presentation.Units
{
    /// <summary>
    /// The sprite layers a unit view draws: the body and the gear of the main equipment slots. Sorted by
    /// <see cref="PresentationConfig.LayerOrder"/>.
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
    }
}
