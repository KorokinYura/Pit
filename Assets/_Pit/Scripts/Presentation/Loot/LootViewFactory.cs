using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// Builds ground item views under the view root and styles them from <see cref="PresentationConfig"/>. The icon is as
    /// wide on screen as the loot size (in screen tiles, one being the width of a grid cell).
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

        /// <summary>An icon on the ground layer, above the floor, sorted at its pivot like units so a unit in front covers it.</summary>
        public LootView Create()
        {
            var root = new GameObject("Loot");
            root.transform.SetParent(_scene.ViewRoot, false);
            var icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(root.transform, false);
            icon.sprite = _config.LootSprite;
            icon.sortingLayerName = _config.GroundLayer;
            icon.sortingOrder = _config.LootOrder;
            icon.spriteSortPoint = SpriteSortPoint.Pivot;
            float scale = _config.LootSize * _scene.Grid.cellSize.x / _config.LootSprite.bounds.size.x;
            icon.transform.localScale = new Vector3(scale, scale, 1f);
            return new LootView(root, icon);
        }

        /// <summary>Destroys a view the pool no longer keeps.</summary>
        public void Destroy(LootView view)
        {
            Object.Destroy(view.Root);
        }
    }
}
