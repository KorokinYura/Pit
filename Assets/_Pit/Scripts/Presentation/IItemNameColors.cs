using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>The color of an item's name by its rarity, the interface's own; what draws names on the field asks for it here, since presentation doesn't know the UI.</summary>
    public interface IItemNameColors
    {
        Color NameColorOf(ItemRarity rarity);
    }
}
