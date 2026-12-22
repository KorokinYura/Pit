using UnityEngine;

namespace Pit.Presentation.Loot
{
    /// <summary>The drawn object of one ground item. Plain data: <see cref="LootViews"/> places it, <see cref="LootViewFactory"/> gives it its icon.</summary>
    public sealed class LootView : IView
    {
        public LootView(GameObject root, SpriteRenderer icon)
        {
            Root = root;
            Icon = icon;
        }

        /// <summary>Stands at the item's place in the view root's space.</summary>
        public GameObject Root { get; }

        public SpriteRenderer Icon { get; }

        /// <summary>What the icon's sprite covers, in the view root's space.</summary>
        public Rect IconRect { get; set; }
    }
}
