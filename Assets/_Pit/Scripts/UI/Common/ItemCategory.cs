namespace Pit.UI.Common
{
    /// <summary>
    /// The shop's filter categories (decision 19), in the filter row's order. The names shown are the manifest's (the
    /// prefab's <c>ShopView.FilterNames</c>): <see cref="ScrollsAndBooks"/> is shown "Scrolls, books".
    /// </summary>
    public enum ItemCategory
    {
        /// <summary>Every item; also the category of an item the content doesn't know.</summary>
        All = 0,
        Weapons = 10,
        Armor = 20,
        Jewelry = 30,
        Consumables = 40,
        ScrollsAndBooks = 50,
        Materials = 60,
        /// <summary>Trophies alone.</summary>
        Other = 70,
    }
}
