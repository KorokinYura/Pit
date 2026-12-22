using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>
    /// The color of an item's name by its rarity, kept by the UI's config; what draws names on the field, where no slot frame
    /// shows the rarity, asks for it here, since presentation doesn't know the UI. The enhancement window, the forge and the
    /// quests use it too; an item's card and tooltip name every item in one color.
    /// </summary>
    public interface IItemNameColors
    {
        Color NameColorOf(ItemRarity rarity);
    }
}
