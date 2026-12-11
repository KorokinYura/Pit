using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>The one tooltip, over everything on the canvas: the name and the description of what is hovered.</summary>
    public sealed class Tooltip : MonoBehaviour
    {
        private const int TopLeft = 1;
        private const int TopRight = 2;

        public TMP_Text Name = null!;
        public TMP_Text Description = null!;
        public LayoutElement NameWidth = null!;
        public LayoutElement DescriptionWidth = null!;

        private readonly Vector3[] _corners = new Vector3[4];
        private UiConfig _config = null!;

        public void Attach(UiConfig config)
        {
            _config = config;
            Name.color = config.DigitColor;
            Description.color = config.TextColor;
            gameObject.SetActive(false);
        }

        /// <summary>Shows it whole on the canvas, from the left edge of what is hovered, over a rect it must not cover.</summary>
        public void Show(RectTransform hovered, RectTransform over, string name, string description)
        {
            Write(name, description);
            Place(new Vector2(CornerOf(hovered, TopLeft).x, CornerOf(over, TopLeft).y + _config.TooltipGap));
        }

        /// <summary>Shows it whole on the canvas, down from the top of what is hovered, right of a rect it must not cover.</summary>
        public void ShowBeside(RectTransform hovered, RectTransform beside, string name, string description)
        {
            Write(name, description);
            float height = ((RectTransform)transform).rect.height;
            Place(new Vector2(CornerOf(beside, TopRight).x + _config.TooltipGap, CornerOf(hovered, TopLeft).y - height));
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Write(string name, string description)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Write(Name, NameWidth, name);
            Write(Description, DescriptionWidth, description);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
        }

        /// <summary>Puts its bottom left corner at a place, or as near as it is whole on the canvas.</summary>
        private void Place(Vector2 place)
        {
            var rect = (RectTransform)transform;
            var size = rect.rect.size;
            place = Vector2.Max(Vector2.zero, Vector2.Min(place, ((RectTransform)rect.parent).rect.size - size));
            // Its top left on whole units: the texts hang from there, and a text's height is a fraction more than whole.
            rect.anchoredPosition = new Vector2(Mathf.Round(place.x), Mathf.Ceil(place.y + size.y) - size.y);
        }

        /// <summary>A rect's corner (an index of GetWorldCorners), from the canvas's bottom left.</summary>
        private Vector2 CornerOf(RectTransform rect, int corner)
        {
            var canvas = (RectTransform)transform.parent;
            rect.GetWorldCorners(_corners);
            return (Vector2)canvas.InverseTransformPoint(_corners[corner]) - canvas.rect.min;
        }

        private void Write(TMP_Text text, LayoutElement width, string value)
        {
            text.gameObject.SetActive(value.Length > 0);
            text.SetText(value);
            width.preferredWidth = Mathf.Min(_config.TooltipTextWidth, Mathf.Ceil(text.GetPreferredValues(value, float.PositiveInfinity, float.PositiveInfinity).x));
        }
    }
}
