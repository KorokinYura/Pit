using System;
using Pit.Presentation.PixelFont;
using UnityEngine;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// Builds the ground items' names under the view root, each a text on its plate, and writes them. Everything in a label
    /// is measured in font pixels; its root's scale is an em of the font. Owns the plates' one runtime sprite.
    /// </summary>
    public sealed class LootLabelFactory : IDisposable
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly PixelTextFactory _texts;
        private readonly ViewDestroyer _destroyer;
        private readonly Sprite _plate;

        public LootLabelFactory(PresentationScene scene, PresentationConfig config, PixelTextFactory texts, ViewDestroyer destroyer)
        {
            _scene = scene;
            _config = config;
            _texts = texts;
            _destroyer = destroyer;
            // One unit wide and high, standing on its lower edge; shared by every label.
            var white = Texture2D.whiteTexture;
            _plate = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0f), white.width);
        }

        /// <summary>A plate's height in font pixels: from below the letters that hang down to the top of the capitals, with the margins.</summary>
        public float PlateHeight
        {
            get
            {
                var face = _config.NumberFont.faceInfo;
                return face.capLine - face.descentLine + 2 * _config.LootLabelPadding.y;
            }
        }

        /// <summary>A label without its name yet, on the overlay layer: the plate at the labels' order, the text one above.</summary>
        public LootLabelView Create()
        {
            var root = new GameObject("LootLabel");
            root.transform.SetParent(_scene.ViewRoot, false);
            var plate = new GameObject("Plate").AddComponent<SpriteRenderer>();
            plate.transform.SetParent(root.transform, false);
            plate.sprite = _plate;
            plate.color = _config.LootLabelPlateColor;
            plate.sortingLayerName = _config.OverlayLayer;
            plate.sortingOrder = _config.LootLabelOrder;

            var name = new GameObject("Name");
            name.transform.SetParent(root.transform, false);
            var text = _texts.Create(name, root, _config.LootLabelOrder + 1);
            // An item's name is shown as written.
            text.Mesh.richText = false;
            text.Mesh.rectTransform.localPosition = new Vector3(0f, _config.LootLabelPadding.y / (float)_config.NumberFont.faceInfo.pointSize, 0f);
            return new LootLabelView(root, text, plate);
        }

        /// <summary>Lays the text out and fits the plate to it; the label has its size already (<see cref="PixelText.Resize"/>).</summary>
        public void Write(LootLabelView view, string name, Color color)
        {
            var mesh = view.Text.Mesh;
            mesh.text = name;
            mesh.color = color;
            mesh.ForceMeshUpdate();
            float pointSize = _config.NumberFont.faceInfo.pointSize;
            view.Width = Mathf.Round(mesh.preferredWidth * pointSize) + 2 * _config.LootLabelPadding.x;
            view.Plate.transform.localScale = new Vector3(view.Width / pointSize, PlateHeight / pointSize, 1f);
        }

        /// <summary>Destroys the plates' sprite; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _destroyer.Destroy(_plate);
        }
    }
}
