using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// Builds ground item views under the view root and gives them their icons. An icon is drawn in its own colors, as wide
    /// on screen as the loot size (in screen tiles, one being the width of a grid cell).
    /// </summary>
    public sealed class LootViewFactory
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;

        public LootViewFactory(PresentationScene scene, PresentationConfig config)
        {
            _scene = scene;
            _config = config;
        }

        /// <summary>A view without its icon yet, on the ground layer, above the floor, sorted at its pivot like units so a unit in front covers it.</summary>
        public LootView Create()
        {
            var root = new GameObject("Loot");
            root.transform.SetParent(_scene.ViewRoot, false);
            var icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(root.transform, false);
            // No blade of tall grass is drawn over it.
            icon.sharedMaterial = _config.MarkMaterial;
            icon.sortingLayerName = _config.GroundLayer;
            icon.sortingOrder = _config.LootOrder;
            icon.spriteSortPoint = SpriteSortPoint.Pivot;
            return new LootView(root, icon);
        }

        /// <summary>The item's icon, or the placeholder for one without, scaled from its own size: a pooled view keeps nothing of the item before.</summary>
        public void Apply(LootView view, Sprite? itemIcon)
        {
            var sprite = itemIcon != null ? itemIcon : _config.LootSprite;
            view.Icon.sprite = sprite;
            float scale = _config.LootSize * _scene.Grid.cellSize.x / sprite.bounds.size.x;
            view.Icon.transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
