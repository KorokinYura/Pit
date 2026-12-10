using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>The one tooltip, over everything on the canvas: the name and the description of what is hovered.</summary>
    public sealed class Tooltip : MonoBehaviour
    {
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
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Write(Name, NameWidth, name);
            Write(Description, DescriptionWidth, description);
            var rect = (RectTransform)transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);

            var canvas = (RectTransform)rect.parent;
            var place = new Vector2(TopLeftOf(hovered, canvas).x, TopLeftOf(over, canvas).y + _config.TooltipGap);
            var size = rect.rect.size;
            place = Vector2.Max(Vector2.zero, Vector2.Min(place, canvas.rect.size - size));
            // Its top left on whole units: the texts hang from there, and a text's height is a fraction more than whole.
            rect.anchoredPosition = new Vector2(Mathf.Round(place.x), Mathf.Ceil(place.y + size.y) - size.y);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>A rect's top left corner, from the canvas's bottom left.</summary>
        private Vector2 TopLeftOf(RectTransform rect, RectTransform canvas)
        {
            rect.GetWorldCorners(_corners);
            return (Vector2)canvas.InverseTransformPoint(_corners[1]) - canvas.rect.min;
        }

        private void Write(TMP_Text text, LayoutElement width, string value)
        {
            text.gameObject.SetActive(value.Length > 0);
            text.SetText(value);
            width.preferredWidth = Mathf.Min(_config.TooltipTextWidth, Mathf.Ceil(text.GetPreferredValues(value, float.PositiveInfinity, float.PositiveInfinity).x));
        }
    }
}
