using System;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Builds unit views under the view root, styles them for a look and places a view that stands still (a corpse, a
    /// fallen character's body). A body is drawn at its sprites' own size (pivot at the feet); health bar sizes are in
    /// screen tiles, one screen tile being the width of a grid cell.
    /// </summary>
    public sealed class UnitViewFactory
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly IsoProjection _projection;
        // Read once: every view gets one renderer per layer, named after it.
        private readonly UnitLayer[] _kinds;
        private readonly string[] _names;

        public UnitViewFactory(PresentationScene scene, PresentationConfig config, IsoProjection projection)
        {
            _scene = scene;
            _config = config;
            _projection = projection;
            _kinds = (UnitLayer[])Enum.GetValues(typeof(UnitLayer));
            _names = Array.ConvertAll(_kinds, kind => kind.ToString());
        }

        /// <summary>
        /// A view with its sprite layers (a sorting group at the feet on the unit layer: the body and one renderer per gear
        /// layer, hidden until gear is applied to it), a shadow at the feet on the ground layer and a health bar (back, fill) on
        /// the overlay layer.
        /// </summary>
        public UnitView Create()
        {
            var root = new GameObject("Unit");
            root.transform.SetParent(_scene.ViewRoot, false);

            var layers = new GameObject("Layers");
            layers.transform.SetParent(root.transform, false);
            // The layers sort as one at the feet, like walls and props, so a prop in front of the unit covers all of them.
            var layersGroup = layers.AddComponent<SortingGroup>();
            layersGroup.sortingLayerName = _config.UnitLayer;
            var renderers = new SpriteRenderer[_kinds.Length];
            for (int i = 0; i < _kinds.Length; i++)
            {
                var layer = _kinds[i];
                var renderer = CreateRenderer(_names[i], layers.transform, null, Color.white);
                renderer.sortingLayerName = _config.UnitLayer;
                renderer.spriteSortPoint = SpriteSortPoint.Pivot;
                renderer.enabled = layer == UnitLayer.Body;
                renderers[(int)layer] = renderer;
            }

            var shadow = CreateRenderer("Shadow", root.transform, _config.ShadowSprite, Color.white);
            shadow.sortingLayerName = _config.GroundLayer;
            shadow.sortingOrder = _config.ShadowOrder;

            var bar = new GameObject("HealthBar");
            bar.transform.SetParent(root.transform, false);
            // The fill sorts right above its own back, not above every bar's back.
            var barGroup = bar.AddComponent<SortingGroup>();
            barGroup.sortingLayerName = _config.OverlayLayer;
            var back = CreateRenderer("Back", bar.transform, _config.BarSprite, _config.HealthBarBack);
            back.sortingLayerName = _config.OverlayLayer;
            var fill = CreateRenderer("Fill", bar.transform, _config.BarSprite, _config.HealthBarFill);
            fill.sortingLayerName = _config.OverlayLayer;
            fill.sortingOrder = back.sortingOrder + 1;

            return new UnitView(root, layers.transform, renderers, shadow, bar.transform, fill.transform);
        }

        /// <summary>
        /// Tints the body with <paramref name="tint"/> (the look's tint, times a character's skin tone) when it differs from
        /// the tint last written, and for a different look puts the health bar, centered,
        /// <see cref="PresentationConfig.HealthBarOffset"/> screen tiles above the top of the look's first idle frame, makes
        /// the shadow <see cref="PresentationConfig.ShadowWidth"/> of that frame wide and has the next frame written in full.
        /// A view already styled for that look (a pooled one) keeps its bar and shadow.
        /// </summary>
        public void Apply(UnitView view, BodyLook look, Color tint)
        {
            if (view.BodyTint != tint || view.Look == null)
            {
                view.Body.color = tint;
                view.BodyTint = tint;
            }

            if (ReferenceEquals(view.Look, look))
            {
                return;
            }

            view.Look = look;
            view.Frame = -1;

            // The bar sprite pivots at its left middle.
            float tile = _scene.Grid.cellSize.x;
            var barBounds = _config.BarSprite.bounds;
            var barSize = _config.HealthBarSize * tile;
            var bodyBounds = look.Idle.Frames[0].bounds;
            float bodyTop = bodyBounds.max.y;
            view.HealthBar.localPosition = new Vector3(-barSize.x / 2f, bodyTop + _config.HealthBarOffset * tile + barSize.y / 2f, 0f);
            view.HealthBar.localScale = new Vector3(barSize.x / barBounds.size.x, barSize.y / barBounds.size.y, 1f);

            float shadowScale = bodyBounds.size.x * _config.ShadowWidth / _config.ShadowSprite.bounds.size.x;
            view.Shadow.transform.localScale = new Vector3(shadowScale, shadowScale, 1f);
        }

        /// <summary>
        /// Puts a view that no longer follows a unit at <paramref name="position"/> (local to the watched location): both
        /// tick positions there, so nothing interpolates, and its root written there once.
        /// </summary>
        public void PlaceStill(UnitView view, float2 position)
        {
            view.Previous = position;
            view.Current = position;
            var viewPosition = _projection.ToView(position);
            view.Root.transform.localPosition = viewPosition;
            view.Position = viewPosition;
        }

        private SpriteRenderer CreateRenderer(string name, Transform parent, Sprite? sprite, Color color)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.color = color;
            return renderer;
        }
    }
}
