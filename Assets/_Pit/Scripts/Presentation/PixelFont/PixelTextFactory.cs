using TMPro;
using UnityEngine;

namespace Pit.Presentation.PixelFont
{
    /// <summary>Builds the texts over the field, the damage and heal numbers and the loot's names: in the interface's pixel font, on the overlay layer.</summary>
    public sealed class PixelTextFactory
    {
        // TextMeshPro (the scene text, not the UI one) draws an em of fontSize / 10 world units: this size is one unit.
        private const float UnitFontSize = 10f;
        private const string OutlineColorProperty = "_OutlineColor";
        private const string OutlineWidthProperty = "_OutlineWidth";

        private readonly PresentationConfig _config;

        public PixelTextFactory(PresentationConfig config)
        {
            _config = config;
        }

        /// <summary>A text on <paramref name="holder"/>, centered on its place and standing on it, never wrapped.</summary>
        /// <param name="sized">The object that gives the text its size: <paramref name="holder"/> or one above it.</param>
        /// <param name="order">Within the overlay layer.</param>
        public PixelText Create(GameObject holder, GameObject sized, int order)
        {
            var mesh = holder.AddComponent<TextMeshPro>();
            mesh.font = _config.FieldFont;
            mesh.fontSize = UnitFontSize;
            mesh.alignment = TextAlignmentOptions.Bottom;
            mesh.textWrappingMode = TextWrappingModes.NoWrap;
            mesh.rectTransform.sizeDelta = Vector2.zero;
            mesh.renderer.sortingLayerName = _config.OverlayLayer;
            mesh.renderer.sortingOrder = order;
            // Asked for only now: adding the text replaces its own object's transform.
            return new PixelText(mesh, sized.transform);
        }

        /// <summary>A material that draws the font with the numbers' outline, for texts of every size and color: the shader finds the size of a font pixel itself. The caller destroys it.</summary>
        public Material CreateOutlined(string name)
        {
            var material = new Material(_config.NumberShader) { name = name, mainTexture = _config.FieldFont.atlasTexture };
            WriteOutline(material);
            return material;
        }

        /// <summary>The config's outline as it is now.</summary>
        public void WriteOutline(Material material)
        {
            material.SetColor(OutlineColorProperty, _config.NumberOutlineColor);
            material.SetFloat(OutlineWidthProperty, _config.NumberOutlineWidth);
        }
    }
}
