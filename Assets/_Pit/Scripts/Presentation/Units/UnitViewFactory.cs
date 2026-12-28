using System;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Builds unit views under the view root, styles them for a look, places a view that stands still (a corpse, a
    /// fallen character's body), shows or hides what only a standing one has (its bar, an effect's sign), and writes a held effect's
    /// tint and a hit's flash and recoil. A body is drawn at its sprites' own size (pivot at the feet); health bar sizes are in screen tiles,
    /// one screen tile being the width of a grid cell.
    /// </summary>
    public sealed class UnitViewFactory
    {
        // Read by no shader, so it changes no pixel.
        private const string MergedProperty = "_DrawnMerged";

        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly IsoProjection _projection;
        private readonly SortedSpriteMaterial _sortedMaterial;
        // Read once: every view gets one renderer per layer, named after it.
        private readonly UnitLayer[] _kinds;
        private readonly string[] _names;
        // Having a block at all takes a renderer out of the SRP Batcher (Unity Manual, "Remove SRP Batcher compatibility
        // for GameObjects in URP"), which draws every sprite on its own; outside it, sprites that follow each other with one
        // material and one texture are drawn at once. A renderer needs its block before it is first drawn, and the block needs a
        // value: with an empty one a drawn renderer whose object was switched off and on again (a bar, a pooled view) is drawn on
        // its own again, most likely back in the batcher (MergedDrawTests). Not a shader the batcher refuses: with one, sprites of different textures were merged too and
        // drawn with the wrong one.
        private readonly MaterialPropertyBlock _merged = new MaterialPropertyBlock();

        public UnitViewFactory(PresentationScene scene, PresentationConfig config, IsoProjection projection, SortedSpriteMaterial sortedMaterial)
        {
            _scene = scene;
            _config = config;
            _projection = projection;
            _sortedMaterial = sortedMaterial;
            _merged.SetFloat(MergedProperty, 1f);
            _kinds = (UnitLayer[])Enum.GetValues(typeof(UnitLayer));
            _names = Array.ConvertAll(_kinds, kind => kind.ToString());
        }

        /// <summary>
        /// A view with its sprite layers (a sorting group at the feet on the unit layer: the body and one renderer per gear
        /// layer, hidden until gear is applied to it), a shadow at the feet on the ground layer and a health bar (frame, fill)
        /// on the overlay layer, hidden until <see cref="ShowHealthBar"/>. The shadows and the bars are drawn merged, the layers
        /// by the SRP Batcher.
        /// </summary>
        public UnitView Create()
        {
            var root = new GameObject("Unit");
            root.transform.SetParent(_scene.ViewRoot, false);

            // The layers sort as one at the feet, like walls and props, so a prop in front of the unit covers all of them. The
            // group stands still while a recoil moves the layers in it.
            var sorted = new GameObject("Sorted");
            sorted.transform.SetParent(root.transform, false);
            var layers = new GameObject("Layers");
            layers.transform.SetParent(sorted.transform, false);
            var layersGroup = sorted.AddComponent<SortingGroup>();
            layersGroup.sortingLayerName = _config.UnitLayer;
            var renderers = new SpriteRenderer[_kinds.Length];
            for (int i = 0; i < _kinds.Length; i++)
            {
                var layer = _kinds[i];
                var renderer = CreateRenderer(_names[i], layers.transform, null, Color.white);
                renderer.sortingLayerName = _config.UnitLayer;
                renderer.spriteSortPoint = SpriteSortPoint.Pivot;
                renderer.sharedMaterial = _sortedMaterial.Material;
                renderer.enabled = layer == UnitLayer.Body;
                renderers[(int)layer] = renderer;
            }

            var shadow = CreateRenderer("Shadow", root.transform, _config.ShadowSprite, Color.white);
            shadow.sortingLayerName = _config.GroundLayer;
            shadow.sortingOrder = _config.ShadowOrder;
            shadow.SetPropertyBlock(_merged);

            var bar = new GameObject("HealthBar");
            bar.transform.SetParent(root.transform, false);
            // The fill sorts right above its own frame, not above every bar's frame.
            var barGroup = bar.AddComponent<SortingGroup>();
            barGroup.sortingLayerName = _config.OverlayLayer;
            var frame = CreateRenderer("Frame", bar.transform, _config.HealthBarFrame, Color.white);
            frame.sortingLayerName = _config.OverlayLayer;
            var fill = CreateRenderer("Fill", bar.transform, _config.HealthBarFill, Color.white);
            fill.sortingLayerName = _config.OverlayLayer;
            fill.sortingOrder = frame.sortingOrder + 1;
            // Both sprites are in one atlas, so bar after bar is drawn at once too.
            frame.SetPropertyBlock(_merged);
            fill.SetPropertyBlock(_merged);
            // In the middle of the frame, both pivoting at their left middle, so it shrinks to its left edge.
            float inset = (_config.HealthBarFrame.bounds.size.x - _config.HealthBarFill.bounds.size.x) / 2f;
            fill.transform.localPosition = new Vector3(inset, 0f, 0f);
            bar.SetActive(false);

            return new UnitView(root, layers.transform, renderers, shadow, bar.transform, fill.transform);
        }

        /// <summary>
        /// Tints the body with <paramref name="tint"/> (the look's tint, times a character's skin tone) when it differs from
        /// the tint last written, and for a different look puts the health bar, centered,
        /// <see cref="PresentationConfig.HealthBarOffset"/> screen tiles above the top of the look's <see cref="BodyLook.MeasuredFrame"/>, makes
        /// the shadow <see cref="BodyLook.ShadowWidth"/> wide, puts a shown sign over the new look's head and has the next frame
        /// written in full. A view already styled for that look (a pooled one) keeps its bar and shadow.
        /// </summary>
        public void Apply(UnitView view, BodyLook look, Color tint)
        {
            if (view.BodyTint != tint || view.Look == null)
            {
                view.Body.color = tint * view.HolderTint;
                view.BodyTint = tint;
            }

            if (ReferenceEquals(view.Look, look))
            {
                return;
            }

            view.Look = look;
            view.Frame = -1;

            // The frame pivots at its left middle.
            float tile = _scene.Grid.cellSize.x;
            var barBounds = _config.HealthBarFrame.bounds;
            var barSize = _config.HealthBarSize * tile;
            float bodyTop = look.MeasuredFrame.yMax;
            view.HealthBar.localPosition = new Vector3(-barSize.x / 2f, bodyTop + _config.HealthBarOffset * tile + barSize.y / 2f, 0f);
            view.HealthBar.localScale = new Vector3(barSize.x / barBounds.size.x, barSize.y / barBounds.size.y, 1f);

            float shadowScale = look.ShadowWidth / _config.ShadowSprite.bounds.size.x;
            view.Shadow.transform.localScale = new Vector3(shadowScale, shadowScale, 1f);
            PlaceMark(view);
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

        /// <summary>
        /// A view that stands has a shadow, unless it wades; one that lies (a corpse, a body) has neither shadow, health bar nor sign. A view
        /// standing again (before it is pooled) gets no bar and no sign here: <see cref="UnitViews"/> decides them for the
        /// unit that takes the view.
        /// </summary>
        public void ShowStanding(UnitView view, bool isStanding)
        {
            view.IsLying = !isStanding;
            ShowShadow(view);
            if (!isStanding)
            {
                ShowHealthBar(view, false);
                view.MarkClip = null;
                ShowMark(view, null);
            }
        }

        /// <summary>Shows or hides the view's health bar, written only when it changes; a shown sign makes room for it.</summary>
        public void ShowHealthBar(UnitView view, bool isShown)
        {
            if (view.IsHealthBarShown == isShown)
            {
                return;
            }

            view.HealthBar.gameObject.SetActive(isShown);
            view.IsHealthBarShown = isShown;
            PlaceMark(view);
        }

        /// <summary>
        /// Shows a sign over the head of a styled view, or none for null; written only when it changes. The object is made at
        /// the view's first sign, so a unit that never has one costs nothing.
        /// </summary>
        public void ShowMark(UnitView view, Sprite? mark)
        {
            if (ReferenceEquals(view.Mark, mark))
            {
                return;
            }

            bool isPlaced = view.Mark != null;
            view.Mark = mark;
            var renderer = view.MarkRenderer;
            if (renderer == null)
            {
                renderer = CreateMark(view.Root.transform);
                view.MarkRenderer = renderer;
            }

            renderer.enabled = mark != null;
            if (mark != null)
            {
                renderer.sprite = mark;
                // A shown one stands where it belongs: what moves it places it.
                if (!isPlaced)
                {
                    PlaceMark(view);
                }
            }
        }

        /// <summary>
        /// Shows a frame of the spell that grows in front of the view (<see cref="UnitCasts"/>), written only when it changes. The
        /// object is made at the view's first spell, so a unit that never casts costs nothing.
        /// </summary>
        public void ShowCast(UnitView view, Sprite frame)
        {
            if (ReferenceEquals(view.CastSprite, frame))
            {
                return;
            }

            bool isShown = view.CastSprite != null;
            view.CastSprite = frame;
            if (view.CastRenderer == null)
            {
                view.CastRenderer = CreateCast(view.Layers);
            }

            var renderer = view.CastRenderer;
            renderer.sprite = frame;
            if (!isShown)
            {
                renderer.enabled = true;
            }
        }

        /// <summary>Nothing grows in front of the view any more; does nothing when nothing did.</summary>
        public void HideCast(UnitView view)
        {
            view.CastClip = null;
            if (view.CastSprite == null)
            {
                return;
            }

            view.CastSprite = null;
            view.CastRenderer!.enabled = false;
        }

        /// <summary>What draws the shot at this place over the view's head, put where it waits; made at the view's first one there.</summary>
        /// <param name="offset">Its middle from the feet, in the view's space.</param>
        public OverheadShot OverheadShotOf(UnitView view, int place, Vector2 offset)
        {
            while (view.OverheadShots.Count <= place)
            {
                view.OverheadShots.Add(new OverheadShot(CreateOverheadShot(view.Layers.parent)));
            }

            var shot = view.OverheadShots[place];
            shot.Renderer.transform.localPosition = offset;
            return shot;
        }

        /// <summary>Shows a frame of a shot over the head (<see cref="OverheadShots"/>), or nothing for null; written only when it changes.</summary>
        public void ShowOverheadShot(OverheadShot shot, Sprite? frame)
        {
            if (ReferenceEquals(shot.Sprite, frame))
            {
                return;
            }

            if (frame != null)
            {
                shot.Renderer.sprite = frame;
            }

            if (shot.Sprite == null || frame == null)
            {
                shot.Renderer.enabled = frame != null;
            }

            shot.Sprite = frame;
        }

        /// <summary>Nothing waits over the view's head any more.</summary>
        public void HideOverheadShots(UnitView view)
        {
            view.WaitingShots = null;
            foreach (var shot in view.OverheadShots)
            {
                ShowOverheadShot(shot, null);
            }
        }

        /// <summary>Draws every layer with a material, the hidden ones too (gear may come during a flash); written only when it changes.</summary>
        public void ShowMaterial(UnitView view, Material material)
        {
            if (ReferenceEquals(view.Material, material))
            {
                return;
            }

            foreach (var renderer in view.Renderers)
            {
                renderer.sharedMaterial = material;
            }

            view.Material = material;
        }

        /// <summary>
        /// Multiplies the colors of the body and of every shown gear layer by <paramref name="tint"/> (white: their own); written
        /// only when it changes. A hidden layer gets it when gear comes to it (<see cref="UnitLayers"/>). A flash, which the
        /// material draws, plays over it.
        /// </summary>
        public void ShowHolderTint(UnitView view, Color tint)
        {
            if (view.HolderTint == tint)
            {
                return;
            }

            view.HolderTint = tint;
            view.Body.color = view.BodyTint * tint;
            for (int layer = 0; layer < view.LayerClips.Length; layer++)
            {
                // Null for a hidden layer, and for the body.
                if (view.LayerClips[layer] != null)
                {
                    view.Renderers[layer].color = view.LayerTints[layer] * tint;
                }
            }
        }

        /// <summary>
        /// Draws the layers <paramref name="offset"/> from the feet (the view's space); what is not a layer stays: the bar,
        /// the shadow, the sort point and the pick area. Written only when it changes.
        /// </summary>
        public void ShowOffset(UnitView view, Vector2 offset)
        {
            if (view.Offset == offset)
            {
                return;
            }

            view.Layers.localPosition = offset;
            view.Offset = offset;
        }

        /// <summary>
        /// Ends a view's flash and recoil at once, its own material and place back, and takes its outline, the tint of an effect, its spell,
        /// the shots over its head and the water around its feet. The one place that does it, for every view that goes to its pool or becomes a corpse, so whoever takes it next
        /// starts clean.
        /// </summary>
        public void ResetReaction(UnitView view)
        {
            view.Flash = null;
            view.IsRecoiling = false;
            view.RecoilPlace = Vector2.zero;
            ShowMaterial(view, view.OwnMaterial);
            ShowOffset(view, Vector2.zero);
            ShowHolderTint(view, Color.white);
            view.Outline?.Hide();
            HideCast(view);
            HideOverheadShots(view);
            LeaveWater(view);
        }

        /// <summary>
        /// Puts the feet of a standing view under water, in place of its shadow; its caller colors and plays what is drawn around them
        /// (<see cref="WadeOf"/>). The objects are made when the view first comes into the shallows, so a unit that never does costs nothing.
        /// </summary>
        public void ShowWade(UnitView view)
        {
            var wade = WadeOf(view);
            if (!wade.IsShown)
            {
                wade.IsShown = true;
                wade.Root.SetActive(true);
                ShowShadow(view);
            }
        }

        /// <summary>What a view in the shallows has for them, not shown yet when it is new.</summary>
        public UnitWade WadeOf(UnitView view)
        {
            return view.Wade ??= CreateWade(view);
        }

        /// <summary>The view is out of the shallows: its feet are dry, and its way there begins anew the next time.</summary>
        public void LeaveWater(UnitView view)
        {
            HideWade(view);
            if (view.Wade != null)
            {
                view.Wade.IsInShallows = false;
            }
        }

        /// <summary>Takes the water off the view's feet; its shadow is back if it stands. Does nothing for one that has none.</summary>
        public void HideWade(UnitView view)
        {
            if (view.Wade is not { IsShown: true } wade)
            {
                return;
            }

            wade.IsShown = false;
            wade.Root.SetActive(false);
            ShowShadow(view);
        }

        /// <summary>The one place that decides on the shadow: whoever stands and has no patch of water shown has one.</summary>
        private void ShowShadow(UnitView view)
        {
            view.Shadow.enabled = !view.IsLying && view.Wade is not { IsShown: true };
        }

        /// <summary>
        /// Puts a shown sign <see cref="PresentationConfig.MarkOffset"/> screen tiles above the shown health bar, else above
        /// the top of the look's <see cref="BodyLook.MeasuredFrame"/>; for whatever moves one of them.
        /// </summary>
        private void PlaceMark(UnitView view)
        {
            if (view.Mark == null)
            {
                return;
            }

            float tile = _scene.Grid.cellSize.x;
            float top = view.IsHealthBarShown
                ? view.HealthBar.localPosition.y + _config.HealthBarSize.y * tile / 2f
                : view.Look!.MeasuredFrame.yMax;
            view.MarkRenderer!.transform.localPosition = new Vector3(0f, top + _config.MarkOffset * tile, 0f);
        }

        /// <summary>
        /// Beside the layers in their sorting group, above all of them (<see cref="UnitLayers"/> gives them the orders from 0 on), so
        /// it covers this unit's feet alone, whoever stands around, and neither mirrors nor recoils.
        /// </summary>
        private UnitWade CreateWade(UnitView view)
        {
            var root = new GameObject("Wade");
            root.transform.SetParent(view.Layers.parent, false);
            root.SetActive(false);
            return new UnitWade(root, CreateWater("Patch", 0), CreateWater("Ring", 1));

            SpriteRenderer CreateWater(string name, int step)
            {
                var renderer = CreateRenderer(name, root.transform, null, Color.white);
                renderer.sortingLayerName = _config.UnitLayer;
                renderer.sortingOrder = _kinds.Length + step;
                renderer.sharedMaterial = _sortedMaterial.Material;
                return renderer;
            }
        }

        /// <summary>Among the layers, so it mirrors and recoils with them, above all of them and the water around the feet.</summary>
        private SpriteRenderer CreateCast(Transform layers)
        {
            var renderer = CreateRenderer("Cast", layers, null, Color.white);
            renderer.transform.localPosition = _config.CastOffset;
            renderer.sortingLayerName = _config.UnitLayer;
            renderer.sortingOrder = _kinds.Length + 2;
            renderer.sharedMaterial = _sortedMaterial.Material;
            return renderer;
        }

        /// <summary>Beside the layers in their sorting group, above all of them, so what stands in front of the unit hides it too.</summary>
        private SpriteRenderer CreateOverheadShot(Transform sorted)
        {
            var renderer = CreateRenderer("OverheadShot", sorted, null, Color.white);
            renderer.enabled = false;
            renderer.sortingLayerName = _config.UnitLayer;
            renderer.sortingOrder = _kinds.Length + 3;
            renderer.sharedMaterial = _sortedMaterial.Material;
            return renderer;
        }

        private SpriteRenderer CreateMark(Transform root)
        {
            var renderer = CreateRenderer("Mark", root, null, Color.white);
            renderer.sortingLayerName = _config.OverlayLayer;
            renderer.sortingOrder = _config.MarkOrder;
            // In an order of their own above the bars, so the signs follow each other and the bars still do.
            renderer.SetPropertyBlock(_merged);
            return renderer;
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
