using TMPro;
using UnityEngine;

namespace Pit.Presentation.PixelFont
{
    /// <summary>A text over the field, made by <see cref="PixelTextFactory"/>: an em of its font is one unit, so the scale of the object it sizes is an em's height.</summary>
    public sealed class PixelText
    {
        private readonly Transform _sized;
        // The scale last written; 0 before the first.
        private float _scale;

        /// <param name="sized">The object that <see cref="Resize"/> scales: the text's own, or one that holds it.</param>
        public PixelText(TextMeshPro mesh, Transform sized)
        {
            Mesh = mesh;
            _sized = sized;
        }

        public TextMeshPro Mesh { get; }

        /// <summary>Written only when it changes: TextMeshPro uploads a built mesh again when its scale does, so a text gets its scale before its mesh.</summary>
        public void Resize(float scale)
        {
            if (_scale == scale)
            {
                return;
            }

            _scale = scale;
            _sized.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
