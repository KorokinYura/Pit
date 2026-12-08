namespace Pit.Presentation.Units
{
    /// <summary>
    /// The sprite layers a unit view draws: the body and the gear of the main equipment slots. Sorted by
    /// <see cref="PresentationConfig.FrontLayerOrder"/> and <see cref="PresentationConfig.BackLayerOrder"/>.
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
