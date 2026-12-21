using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A framed text over the canvas: a name, with an item's type at its right (Yura's reference, 2026-12-20), and a body.
    /// One of them is the tooltip of what is hovered; the item card is drawn by another.
    /// </summary>
    public sealed class Tooltip : MonoBehaviour
    {
        private const int BottomLeft = 0;
        private const int TopLeft = 1;
        private const int TopRight = 2;

        public TMP_Text Name = null!;
        public TMP_Text Description = null!;
        [Tooltip("At the name's right, outside the layout: an item's type; hidden without one. Its left margin is its distance from the name.")]
        public TMP_Text Type = null!;
        public LayoutElement NameWidth = null!;
        public LayoutElement DescriptionWidth = null!;

        private readonly Vector3[] _corners = new Vector3[4];
        private readonly StringBuilder _text = new StringBuilder();
        private UiConfig _config = null!;
        // Kept free right of the name (the card's padlock), and where the type's right edge stands without it.
        private float _room;
        private float _typeRight;
        // Whether there is something to show about what is hovered.
        private bool _hasText;
        private bool _isSilent;
        private RectTransform? _quiet;
        // The canvas it is drawn on, found at the first tooltip at the pointer.
        private Canvas? _canvas;

        /// <summary>What the pointer rests on, by the last who showed something about it; also while it shows nothing.</summary>
        public RectTransform? Hovered { get; private set; }

        /// <summary>While it is, nothing shows it: something is dragged.</summary>
        public bool IsSilent
        {
            get => _isSilent;
            set
            {
                _isSilent = value;
                Appear();
            }
        }

        /// <summary>What it shows nothing about: its item's card is open; null for none.</summary>
        public RectTransform? Quiet
        {
            get => _quiet;
            set
            {
                _quiet = value;
                Appear();
            }
        }

        public void Attach(UiConfig config)
        {
            _config = config;
            Description.color = config.TextColor;
            Type.color = config.DescriptionColor;
            _typeRight = Type.rectTransform.anchoredPosition.x;
            gameObject.SetActive(false);
        }

        /// <summary>Keeps this much free right of the name and its type, from the next text on.</summary>
        public void LeaveRoom(float width)
        {
            _room = width;
        }

        /// <summary>Shows it whole on the canvas, from the left edge of what is hovered, over a rect it must not cover.</summary>
        public void Show(RectTransform hovered, RectTransform over, string name, string description)
        {
            Show(hovered, over, name, TextOf(description));
        }

        /// <summary>The same, with a body of many parts.</summary>
        public void Show(RectTransform hovered, RectTransform over, string name, StringBuilder body)
        {
            Show(hovered, over, name, _config.DigitColor, body);
        }

        /// <summary>The same, with a colored name.</summary>
        public void Show(RectTransform hovered, RectTransform over, string name, Color nameColor, StringBuilder body)
        {
            Show(hovered, over, name, nameColor, "", body);
        }

        /// <summary>The same, with an item's type at the name's right; empty for none.</summary>
        public void Show(RectTransform hovered, RectTransform over, string name, Color nameColor, string type, StringBuilder body)
        {
            Write(hovered, name, nameColor, type, body);
            Place(new Vector2(CornerOf(hovered, TopLeft).x, CornerOf(over, TopLeft).y + _config.TooltipGap));
            Appear();
        }

        /// <summary>Shows it whole on the canvas, down from the top of what is hovered, right of a rect it must not cover.</summary>
        public void ShowBeside(RectTransform hovered, RectTransform beside, string name, string description)
        {
            ShowBeside(hovered, beside, name, TextOf(description));
        }

        /// <summary>The same, with a body of many parts.</summary>
        public void ShowBeside(RectTransform hovered, RectTransform beside, string name, StringBuilder body)
        {
            Write(hovered, name, _config.DigitColor, "", body);
            PlaceBelowTop(hovered, CornerOf(beside, TopRight).x + _config.TooltipGap);
            Appear();
        }

        /// <summary>Shows it whole on the canvas, from the left edge of what is hovered, hanging under a rect it must not cover.</summary>
        public void ShowBelow(RectTransform hovered, RectTransform under, string name, string description)
        {
            ShowBelow(hovered, under, name, TextOf(description));
        }

        /// <summary>The same, with a body of many parts.</summary>
        public void ShowBelow(RectTransform hovered, RectTransform under, string name, StringBuilder body)
        {
            Write(hovered, name, _config.DigitColor, "", body);
            float height = ((RectTransform)transform).rect.height;
            Place(new Vector2(CornerOf(hovered, TopLeft).x, CornerOf(under, BottomLeft).y - _config.TooltipGap - height));
            Appear();
        }

        /// <summary>
        /// Shows it whole on the canvas, down from the top of what it is about, right of it or, without room there, left of
        /// it, with an item's type at the name's right (empty for none).
        /// </summary>
        public void ShowAside(RectTransform about, string name, Color nameColor, string type, StringBuilder body)
        {
            Write(about, name, nameColor, type, body);
            float width = ((RectTransform)transform).rect.width;
            float right = CornerOf(about, TopRight).x + _config.TooltipGap;
            bool isRight = right + width <= ((RectTransform)transform.parent).rect.width;
            PlaceBelowTop(about, isRight ? right : CornerOf(about, TopLeft).x - _config.TooltipGap - width);
            Appear();
        }

        /// <summary>
        /// Shows a name at the pointer, for something that is no rect of the canvas (a building of the village): its top left
        /// <see cref="UiConfig.PointerTipOffset"/> right of and below the screen point (left of or above it, by the same offset,
        /// without room there), whole on the canvas.
        /// <paramref name="owner"/> stands for what is hovered, so another's tooltip is never taken for this one's.
        /// </summary>
        public void ShowAt(RectTransform owner, Vector2 screenPoint, string name)
        {
            Write(owner, name, _config.DigitColor, "", _text.Clear());
            MoveTo(owner, screenPoint);
            Appear();
        }

        /// <summary>Moves the tooltip shown at the pointer to a new screen point, only while <paramref name="owner"/> shows it (else nothing).</summary>
        public void MoveTo(RectTransform owner, Vector2 screenPoint)
        {
            if (Hovered != owner)
            {
                return;
            }

            if (_canvas == null)
            {
                _canvas = GetComponentInParent<Canvas>();
            }

            // Screen pixels to canvas units, from the canvas's bottom left (the canvas is scaled by a whole number).
            var pointer = screenPoint / _canvas.scaleFactor;
            var size = ((RectTransform)transform).rect.size;
            var offset = _config.PointerTipOffset;
            // Without room right of or below the pointer, the other side, as ShowAside does, so it never covers the pointer.
            float right = pointer.x + offset.x;
            float below = pointer.y - offset.y - size.y;
            bool isRight = right + size.x <= ((RectTransform)transform.parent).rect.width;
            Place(new Vector2(isRight ? right : pointer.x - offset.x - size.x, below >= 0f ? below : pointer.y + offset.y));
        }

        /// <summary>The pointer rests on something with nothing to say for now.</summary>
        public void ShowNothing(RectTransform hovered)
        {
            Hovered = hovered;
            _hasText = false;
            Appear();
        }

        /// <summary>The pointer left what was hovered.</summary>
        public void Hide()
        {
            Hovered = null;
            Appear();
        }

        /// <summary>Shown while it has something to say and may.</summary>
        private void Appear()
        {
            bool isThere = Hovered != null && Hovered.gameObject.activeInHierarchy;
            gameObject.SetActive(isThere && _hasText && !IsSilent && Hovered != Quiet);
        }

        private StringBuilder TextOf(string text)
        {
            return _text.Clear().Append(text);
        }

        /// <summary>Written while it may not show too, for when it may; the layout needs it on.</summary>
        private void Write(RectTransform hovered, string name, Color nameColor, string type, StringBuilder body)
        {
            Hovered = hovered;
            _hasText = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            WriteType(type);
            Name.color = nameColor;
            Name.SetText(name);
            Fit(Name, NameWidth, name.Length);
            Description.SetText(body);
            Fit(Description, DescriptionWidth, body.Length);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
        }

        /// <summary>The type at the right, left of the room kept; the name keeps free what they take.</summary>
        private void WriteType(string type)
        {
            Type.gameObject.SetActive(type.Length > 0);
            float width = 0f;
            if (type.Length > 0)
            {
                Type.SetText(type);
                width = Mathf.Ceil(Type.GetPreferredValues(float.PositiveInfinity, float.PositiveInfinity).x);
                var rect = Type.rectTransform;
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
                rect.anchoredPosition = new Vector2(_typeRight - _room, rect.anchoredPosition.y);
            }

            Name.margin = new Vector4(Name.margin.x, Name.margin.y, _room + width, Name.margin.w);
        }

        /// <summary>As wide as its text with its margin, up to the width at which it wraps; hidden without one.</summary>
        private void Fit(TMP_Text text, LayoutElement width, int length)
        {
            text.gameObject.SetActive(length > 0);
            width.preferredWidth = Mathf.Min(_config.TooltipTextWidth, Mathf.Ceil(text.GetPreferredValues(float.PositiveInfinity, float.PositiveInfinity).x));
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
