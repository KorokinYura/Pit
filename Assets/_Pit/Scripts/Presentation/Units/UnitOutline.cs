using System;
using Pit.Presentation.Hits;
using Pit.Presentation.PixelFont;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// An outline around one drawn unit at a time: copies of its shown layers in one flat color,
    /// <see cref="PresentationConfig.TargetOutlineWidth"/> art pixels of the map to each side, rounded up to whole screen pixels, under all of
    /// them, so the gear and the body have one outline together. For opaque units: a half transparent one would show the color
    /// through. The copies hang under the view's <see cref="UnitView.Layers"/>, which mirrors them, moves them in a recoil and
    /// sorts them with the unit; they are not in <see cref="UnitView.Renderers"/>, so a flash
    /// never reaches them. A view that is given back loses them at once (<see cref="UnitViewFactory.ResetReaction"/>).
    /// </summary>
    public sealed class UnitOutline : IDisposable
    {
        // Read by no shader, so it changes no pixel (UnitViewFactory).
        private const string MergedProperty = "_DrawnMerged";
        // In screen pixels: a width that is whole but for the floats' noise doesn't get one more.
        private const float Noise = 0.01f;

        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ViewDestroyer _destroyer;
        private readonly Material _material;
        // Has copies that follow each other with one texture drawn at once (UnitViewFactory says how): all of them while their
        // sheets share the units' atlas, else the four of a layer.
        private readonly MaterialPropertyBlock _merged = new MaterialPropertyBlock();
        private readonly int _layerCount;
        private readonly Vector2[] _ways = { Vector2.right, Vector2.left, Vector2.up, Vector2.down };
        // A copy per way for each layer in turn, made when the layer is first outlined.
        private readonly SpriteRenderer?[] _copies;
        // What a layer's copies show, by UnitLayer value, as last written (no sprite: hidden).
        private readonly Sprite?[] _sprites;
        private readonly float[] _alphas;
        // How far out they stand, in the layers' space.
        private readonly float[] _offsets;
        // Holds the copies; made at the first outline.
        private GameObject? _root;
        private UnitView? _view;

        public UnitOutline(PresentationScene scene, PresentationConfig config, ViewDestroyer destroyer)
        {
            _scene = scene;
            _config = config;
            _destroyer = destroyer;
            int layers = Enum.GetValues(typeof(UnitLayer)).Length;
            _layerCount = layers;
            _merged.SetFloat(MergedProperty, 1f);
            _copies = new SpriteRenderer?[layers * _ways.Length];
            _sprites = new Sprite?[layers];
            _alphas = new float[layers];
            _offsets = new float[layers];
            // The whole share: nothing of the sprite's own colors is left, only its alpha.
            _material = new Material(config.FlashShader) { name = "Outline" };
            _material.SetColor(FlashMaterials.ColorProperty, config.TargetOutlineColor);
            _material.SetFloat(FlashMaterials.ShareProperty, 1f);
        }

        /// <summary>How many times a layer's copies got another sprite, offset or alpha, each counted once for all four (for tests).</summary>
        public int Writes { get; private set; }

        /// <summary>
        /// Outlines the view, and no other one any more. Call every frame while it is shown, after the views' sync; writes only
        /// what changed.
        /// </summary>
        public void Show(UnitView view)
        {
            if (!ReferenceEquals(_view, view))
            {
                Hang(view);
            }

            var screen = new ScreenPixels(_scene.Camera, _scene.ViewRoot);
            // Mirrored or not, the layers are scaled alike both ways.
            float offset = OffsetOf(Mathf.Abs(view.Layers.localScale.y), screen);
            var layers = view.Renderers;
            for (int layer = 0; layer < layers.Length; layer++)
            {
                var sprite = layers[layer].enabled ? layers[layer].sprite : null;
                if (sprite != _sprites[layer])
                {
                    ShowSprite(layer, sprite);
                }

                // A hidden layer's copies get the rest once it is shown.
                if (sprite != null)
                {
                    ShowOffset(layer, offset);
                    ShowAlpha(layer, layers[layer].color.a);
                }
            }
        }

        /// <summary>Takes the outline from the view that has it.</summary>
        public void Hide()
        {
            if (_view == null)
            {
                return;
            }

            _view.Outline = null;
            _view = null;
            // Gone already when the view was destroyed with it.
            if (_root != null)
            {
                _root.SetActive(false);
                _root.transform.SetParent(_scene.ViewRoot, false);
            }
        }

        /// <summary>Destroys the copies and their material; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            if (_view != null)
            {
                _view.Outline = null;
                _view = null;
            }

            _destroyer.Destroy(_root);
            _destroyer.Destroy(_material);
        }

        private void Hang(UnitView view)
        {
            if (_root == null)
            {
                // The first outline, or the copies went with a destroyed view.
                _root = new GameObject("Outline");
                Array.Clear(_copies, 0, _copies.Length);
                Array.Clear(_sprites, 0, _sprites.Length);
                Array.Clear(_offsets, 0, _offsets.Length);
                // A new renderer's.
                Array.Fill(_alphas, 1f);
            }

            if (_view != null)
            {
                _view.Outline = null;
            }

            _root.transform.SetParent(view.Layers, false);
            if (!_root.activeSelf)
            {
                _root.SetActive(true);
            }

            view.Outline = this;
            _view = view;
        }

        /// <summary>
        /// The config's width, in the map's art pixels, in the layers' space, rounded up to whole screen pixels: a part of one would drop
        /// out in places. The sheets' own pixels differ in size, so they don't count: a person's line is as wide as a rat's.
        /// </summary>
        private float OffsetOf(float scale, in ScreenPixels screen)
        {
            float width = _config.TargetOutlineWidth / _config.ArtPixelsPerUnit * scale;
            return screen.Length(Mathf.Max(1, Mathf.CeilToInt(screen.Count(width) - Noise))) / scale;
        }

        /// <summary>Shows a layer's copies with its sprite, or hides them for none.</summary>
        private void ShowSprite(int layer, Sprite? sprite)
        {
            Writes++;
            bool isSwitched = (_sprites[layer] == null) != (sprite == null);
            _sprites[layer] = sprite;
            for (int i = 0; i < _ways.Length; i++)
            {
                int index = IndexOf(layer, i);
                var copy = _copies[index];
                if (copy == null)
                {
                    copy = CreateCopy((UnitLayer)layer);
                    _copies[index] = copy;
                }

                copy.sprite = sprite;
                if (isSwitched)
                {
                    copy.enabled = sprite != null;
                }
            }
        }

        private void ShowOffset(int layer, float offset)
        {
            if (offset == _offsets[layer])
            {
                return;
            }

            Writes++;
            _offsets[layer] = offset;
            for (int i = 0; i < _ways.Length; i++)
            {
                _copies[IndexOf(layer, i)]!.transform.localPosition = _ways[i] * offset;
            }
        }

        private void ShowAlpha(int layer, float alpha)
        {
            if (alpha == _alphas[layer])
            {
                return;
            }

            Writes++;
            _alphas[layer] = alpha;
            for (int i = 0; i < _ways.Length; i++)
            {
                _copies[IndexOf(layer, i)]!.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private int IndexOf(int layer, int way)
        {
            return (layer * _ways.Length) + way;
        }

        private SpriteRenderer CreateCopy(UnitLayer layer)
        {
            var copy = new GameObject(layer.ToString()).AddComponent<SpriteRenderer>();
            copy.transform.SetParent(_root!.transform, false);
            copy.sortingLayerName = _config.UnitLayer;
            // The view's layers sort from 0 up (UnitLayers.Order), so all copies are under them. A layer's own order keeps its four
            // together, with no other sheet between them; which layer's come first doesn't show, all being of one flat color.
            copy.sortingOrder = (int)layer - _layerCount;
            copy.spriteSortPoint = SpriteSortPoint.Pivot;
            copy.sharedMaterial = _material;
            // Before it is first drawn.
            copy.SetPropertyBlock(_merged);
            copy.enabled = false;
            return copy;
        }
    }
}
