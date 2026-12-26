using System;
using Pit.Presentation.Units;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A character drawn on the canvas, its feet at the middle of the bottom edge: an image per unit layer, all
    /// at one scale. It draws what <see cref="PortraitLook"/> tells it, writes only what changed and decides nothing.
    /// </summary>
    public sealed class CharacterPortrait : MonoBehaviour
    {
        [Tooltip("A disabled image at the feet; the portrait makes its layers from it.")]
        public Image Template = null!;
        [Tooltip("Over a dead character.")]
        public Image DeadMark = null!;

        // A pixel of the finest sheets, of 128 to a world unit, is one canvas unit; one of the people's is two.
        private const float UnitsPerWorldUnit = 128f;

        private Image[] _layers = Array.Empty<Image>();

        /// <summary>By <see cref="UnitLayer"/> value.</summary>
        public ReadOnlySpan<Image> Layers => _layers;

        /// <summary>Once, before the first draw.</summary>
        /// <param name="order">Every layer once, bottom first.</param>
        public void Attach(ReadOnlySpan<UnitLayer> order)
        {
            _layers = new Image[Enum.GetValues(typeof(UnitLayer)).Length];
            for (int i = 0; i < _layers.Length; i++)
            {
                _layers[i] = Instantiate(Template, Template.transform.parent, false);
                _layers[i].name = ((UnitLayer)i).ToString();
            }

            foreach (var layer in order)
            {
                _layers[(int)layer].transform.SetAsLastSibling();
            }

            DeadMark.transform.SetAsLastSibling();
            DeadMark.enabled = false;
        }

        /// <summary>Every layer and the dead mark hidden, as made.</summary>
        public void Forget()
        {
            foreach (var layer in _layers)
            {
                layer.enabled = false;
            }

            DeadMark.enabled = false;
        }

        /// <param name="sprite">Null: the layer is hidden.</param>
        public void Show(UnitLayer layer, Sprite? sprite, Color color)
        {
            var image = _layers[(int)layer];
            if (image.enabled != (sprite != null))
            {
                image.enabled = sprite != null;
            }

            if (sprite == null)
            {
                return;
            }

            if (image.sprite != sprite)
            {
                image.sprite = sprite;
                Fit(image.rectTransform, sprite);
            }

            // Graphic skips a color it has.
            image.color = color;
        }

        public void ShowDead(bool isDead)
        {
            if (DeadMark.enabled != isDead)
            {
                DeadMark.enabled = isDead;
            }
        }

        /// <summary>As big as the sprite is in the world, whatever its sheet's pixels per unit, its pivot at the feet.</summary>
        private void Fit(RectTransform rect, Sprite sprite)
        {
            var size = sprite.rect.size * (UnitsPerWorldUnit / sprite.pixelsPerUnit);
            if (rect.sizeDelta != size)
            {
                rect.sizeDelta = size;
            }

            var pivot = sprite.pivot / sprite.rect.size;
            if (rect.pivot != pivot)
            {
                rect.pivot = pivot;
            }
        }
    }
}
