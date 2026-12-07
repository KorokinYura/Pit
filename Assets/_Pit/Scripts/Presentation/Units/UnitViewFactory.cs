using Pit.Presentation.Map;
using Pit.Sim.Physics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Builds unit views under the view root and styles them from <see cref="PresentationConfig"/>. The body is as wide
    /// on screen as its ground footprint projects (radius in ground tiles); health bar sizes are in screen tiles, one
    /// screen tile being the width of a grid cell.
    /// </summary>
    public sealed class UnitViewFactory
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly IsoProjection _projection;

        public UnitViewFactory(PresentationScene scene, PresentationConfig config, IsoProjection projection)
        {
            _scene = scene;
            _config = config;
            _projection = projection;
        }

        /// <summary>A view with a body on the unit layer and a health bar (back, fill) on the overlay layer.</summary>
        public UnitView Create()
        {
            var root = new GameObject("Unit");
            root.transform.SetParent(_scene.ViewRoot, false);

            var body = CreateRenderer("Body", root.transform, _config.UnitSprite, Color.white);
            body.sortingLayerName = _config.UnitLayer;
            // Sorted at the feet, like walls, so a unit behind a wall is hidden by it.
            body.spriteSortPoint = SpriteSortPoint.Pivot;

            var bar = new GameObject("HealthBar");
            bar.transform.SetParent(root.transform, false);
            // The fill sorts right above its own back, not above every bar's back.
            var group = bar.AddComponent<SortingGroup>();
            group.sortingLayerName = _config.OverlayLayer;
            var back = CreateRenderer("Back", bar.transform, _config.BarSprite, _config.HealthBarBack);
            back.sortingLayerName = _config.OverlayLayer;
            var fill = CreateRenderer("Fill", bar.transform, _config.BarSprite, _config.HealthBarFill);
            fill.sortingLayerName = _config.OverlayLayer;
            fill.sortingOrder = back.sortingOrder + 1;

            return new UnitView(root, body, bar.transform, fill.transform);
        }

        /// <summary>
        /// Tints the body by team and scales it as wide as the projected ground footprint (a circle of
        /// <paramref name="radius"/> ground tiles), so bodies that touch in the simulation touch on screen; puts the health
        /// bar, centered, <see cref="PresentationConfig.HealthBarOffset"/> screen tiles above the top of the body. A view
        /// already styled for that team and radius (a pooled one) is left as it is.
        /// </summary>
        public void Apply(UnitView view, TeamKind team, float radius)
        {
            if (view.Team == team && view.Radius == radius)
            {
                return;
            }

            view.Team = team;
            view.Radius = radius;
            float tile = _scene.Grid.cellSize.x;
            var bodyBounds = _config.UnitSprite.bounds;
            float bodyScale = _projection.ToViewWidth(2f * radius) / bodyBounds.size.x;
            view.Body.transform.localScale = new Vector3(bodyScale, bodyScale, 1f);
            view.Body.color = team == TeamKind.Players ? _config.CharacterColor : _config.EnemyColor;

            // The bar sprite pivots at its left middle.
            var barBounds = _config.BarSprite.bounds;
            var barSize = _config.HealthBarSize * tile;
            float bodyTop = bodyBounds.max.y * bodyScale;
            view.HealthBar.localPosition = new Vector3(-barSize.x / 2f, bodyTop + _config.HealthBarOffset * tile + barSize.y / 2f, 0f);
            view.HealthBar.localScale = new Vector3(barSize.x / barBounds.size.x, barSize.y / barBounds.size.y, 1f);
        }

        private SpriteRenderer CreateRenderer(string name, Transform parent, Sprite sprite, Color color)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.color = color;
            return renderer;
        }
    }
}
