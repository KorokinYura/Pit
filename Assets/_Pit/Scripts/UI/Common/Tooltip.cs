using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A framed text over the canvas: a name and a body. One of them is the tooltip of what is hovered; the item card
    /// is drawn by another.
    /// </summary>
    public sealed class Tooltip : MonoBehaviour
    {
        private const int TopLeft = 1;
        private const int TopRight = 2;

        public TMP_Text Name = null!;
        public TMP_Text Description = null!;
        public LayoutElement NameWidth = null!;
        public LayoutElement DescriptionWidth = null!;

        private readonly Vector3[] _corners = new Vector3[4];
        private readonly StringBuilder _text = new StringBuilder();
        private UiConfig _config = null!;
        private float _nameRoom;
        private bool _isSilent;

        /// <summary>What it shows something about; null while hidden.</summary>
        public RectTransform? Hovered { get; private set; }

        /// <summary>While it is, nothing shows it: something is dragged.</summary>
        public bool IsSilent
        {
            get => _isSilent;
            set
            {
                _isSilent = value;
                if (value)
                {
                    Hide();
                }
            }
        }

        /// <summary>What it shows nothing about: its item's card is open; null for none.</summary>
        public RectTransform? Quiet { get; set; }

        public void Attach(UiConfig config)
        {
            _config = config;
            Description.color = config.TextColor;
            gameObject.SetActive(false);
        }

        /// <summary>Keeps this much free right of the name.</summary>
        public void LeaveRoom(float width)
        {
            _nameRoom = width;
            Name.margin = new Vector4(Name.margin.x, Name.margin.y, width, Name.margin.w);
        }

        /// <summary>Shows it whole on the canvas, from the left edge of what is hovered, over a rect it must not cover.</summary>
        public void Show(RectTransform hovered, RectTransform over, string name, string description)
        {
            Show(hovered, over, name, _config.DigitColor, TextOf(description));
        }

        /// <summary>The same, with a colored name.</summary>
        public void Show(RectTransform hovered, RectTransform over, string name, Color nameColor, StringBuilder body)
        {
            if (TryWrite(hovered, name, nameColor, body))
            {
                Place(new Vector2(CornerOf(hovered, TopLeft).x, CornerOf(over, TopLeft).y + _config.TooltipGap));
            }
        }

        /// <summary>Shows it whole on the canvas, down from the top of what is hovered, right of a rect it must not cover.</summary>
        public void ShowBeside(RectTransform hovered, RectTransform beside, string name, string description)
        {
            if (TryWrite(hovered, name, _config.DigitColor, TextOf(description)))
            {
                PlaceBelowTop(hovered, CornerOf(beside, TopRight).x + _config.TooltipGap);
            }
        }

        /// <summary>Shows it whole on the canvas, down from the top of what it is about, right of it or, without room there, left of it.</summary>
        public void ShowAside(RectTransform about, string name, Color nameColor, StringBuilder body)
        {
            if (!TryWrite(about, name, nameColor, body))
            {
                return;
            }

            float width = ((RectTransform)transform).rect.width;
            float right = CornerOf(about, TopRight).x + _config.TooltipGap;
            bool isRight = right + width <= ((RectTransform)transform.parent).rect.width;
            PlaceBelowTop(about, isRight ? right : CornerOf(about, TopLeft).x - _config.TooltipGap - width);
        }

        public void Hide()
        {
            Hovered = null;
            gameObject.SetActive(false);
        }

        private StringBuilder TextOf(string text)
        {
            return _text.Clear().Append(text);
        }

        private bool TryWrite(RectTransform hovered, string name, Color nameColor, StringBuilder body)
        {
            if (IsSilent || hovered == Quiet)
            {
                Hide();
                return false;
            }

            Hovered = hovered;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Name.color = nameColor;
            Name.SetText(name);
            Fit(Name, NameWidth, name.Length, _nameRoom);
            Description.SetText(body);
            Fit(Description, DescriptionWidth, body.Length, 0f);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
            return true;
        }

        /// <summary>As wide as its text, up to the width at which it wraps; hidden without one.</summary>
        private void Fit(TMP_Text text, LayoutElement width, int length, float room)
        {
            text.gameObject.SetActive(length > 0);
            width.preferredWidth = Mathf.Min(_config.TooltipTextWidth, Mathf.Ceil(text.GetPreferredValues(float.PositiveInfinity, float.PositiveInfinity).x) + room);
        }

        private void PlaceBelowTop(RectTransform rect, float left)
        {
            float height = ((RectTransform)transform).rect.height;
            Place(new Vector2(left, CornerOf(rect, TopLeft).y - height));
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
    }
}
