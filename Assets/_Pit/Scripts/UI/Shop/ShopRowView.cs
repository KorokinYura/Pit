using System.Text;
using Pit.Presentation.Items;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Shop
{
    /// <summary>
    /// One row of the shop's list, the same on every tab: a rank's header, or an item's slot, name, kind line, price and
    /// button. Over a button that is off, its tooltip says why; over one with a whole-stack Shift+click, what that takes. It
    /// writes only what changed and decides nothing.
    /// </summary>
    public sealed class ShopRowView : MonoBehaviour
    {
        [Tooltip("The row's back (skill_row); a header has none.")]
        public Image Back = null!;
        [Tooltip("The item's parts; hidden on a header.")]
        public GameObject Goods = null!;
        public ItemSlotView Slot = null!;
        public TMP_Text Name = null!;
        public FullNameTip NameTip = null!;
        [Tooltip("What it is: its kind, and a main slot's rank.")]
        public TMP_Text Kind = null!;
        public TMP_Text Price = null!;
        public Image GoldIcon = null!;
        public TextButton Button = null!;
        public HoverArea ButtonArea = null!;
        [Tooltip("A rank's header; hidden on an item.")]
        public GameObject Header = null!;
        public TMP_Text HeaderName = null!;

        private readonly StringBuilder _text = new StringBuilder();
        private readonly StringBuilder _name = new StringBuilder();
        // The tooltip's tag for an amount the gold is short of.
        private string _warning = "";
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        private ItemText _itemText = null!;
        private bool _isDrawn;
        // What was drawn last.
        private string _header = "";
        private SlotItem _item;
        private long _price = -1;
        private bool _isShort;
        private string _label = "";
        private RowTip _tip;
        private bool _isButtonHovered;

        public bool IsHeader { get; private set; }

        /// <summary>As drawn; none on a header.</summary>
        public ShownItem Item => Slot.Item;

        /// <summary>What the button's tooltip says; empty for none.</summary>
        public string ButtonTip
        {
            get
            {
                switch (_tip.Kind)
                {
                    case RowTipKind.BuyStack:
                        return StackLine("Shift+click: a whole stack (");
                    case RowTipKind.SellStack:
                        return StackLine("Shift+click: the whole stack (");
                    case RowTipKind.Locked:
                        return "Locked.";
                    case RowTipKind.NotBought:
                        return "The shop doesn't buy this.";
                    default:
                        return "";
                }
            }
        }

        private RectTransform Rect => (RectTransform)transform;

        /// <summary>"Shift+click: a whole stack (20), 1,000 gold", the amount in the warning color while the gold is short.</summary>
        private string StackLine(string start)
        {
            var number = default(NumberText);
            var text = number.AppendWhole(_text.Clear().Append(start), _tip.Count).Append("), ");
            if (_tip.IsShort)
            {
                text.Append(_warning);
            }

            number.AppendGrouped(text, _tip.Gold).Append(" gold");
            return (_tip.IsShort ? text.Append("</color>") : text).ToString();
        }

        private RectTransform ButtonRect => (RectTransform)Button.transform;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText itemText)
        {
            _config = config;
            _tooltip = tooltip;
            _itemText = itemText;
            _warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(config.WarningColor)}>";
            Slot.AttachShown(config, looks, tooltip, itemTooltip, null);
            Button.Attach(config);
            NameTip.Attach(tooltip, Rect);
            Kind.color = config.DisabledTextColor;
            HeaderName.color = config.TitleColor;
            ButtonArea.Entered = () => HoverButton(true);
            ButtonArea.Left = () => HoverButton(false);
        }

        /// <summary>For a pooled window's next opening: drawn anew at its next show.</summary>
        public void Forget()
        {
            _isDrawn = false;
            _header = "";
            _item = default;
            _price = -1;
            _label = "";
            _tip = default;
            Slot.Forget();
        }

        public void ShowHeader(string header)
        {
            if (_isDrawn && IsHeader && ReferenceEquals(header, _header))
            {
                return;
            }

            SetHeader(true);
            _header = header;
            HeaderName.SetText(header);
        }

        /// <param name="price">The amount it shows by the coin.</param>
        /// <param name="isShort">The gold is short of it: the amount in the warning color.</param>
        /// <param name="label">The button's text.</param>
        /// <param name="tip">What the button's tooltip says.</param>
        public void ShowItem(in SlotItem item, long price, bool isShort, string label, bool isUsable, RowTip tip)
        {
            // A row that showed nothing or a header draws everything.
            bool isNew = !_isDrawn || IsHeader;
            if (isNew)
            {
                SetHeader(false);
            }

            if (!item.Equals(_item) || isNew)
            {
                bool isNewName = item.Id != _item.Id || item.Level != _item.Level || isNew;
                _item = item;
                Slot.Show(item);
                if (isNewName)
                {
                    var shown = Slot.Item;
                    Name.SetText(_itemText.AppendName(_name.Clear(), shown));
                    Name.color = _itemText.ColorOf(shown);
                    Kind.SetText(_itemText.KindLineOf(item.Id));
                    NameTip.Refresh();
                }
            }

            if (price != _price || isNew)
            {
                _price = price;
                Price.SetText(default(NumberText).AppendGrouped(_text.Clear(), price));
            }

            if (isShort != _isShort || isNew)
            {
                _isShort = isShort;
                Price.color = isShort ? _config.WarningColor : _config.DigitColor;
            }

            if (!ReferenceEquals(label, _label) || isNew)
            {
                _label = label;
                Button.Label.SetText(label);
            }

            if (isUsable != Button.interactable)
            {
                Button.interactable = isUsable;
            }

            if (!tip.Equals(_tip))
            {
                _tip = tip;
                if (_isButtonHovered)
                {
                    DrawTip();
                }
            }

            _isDrawn = true;
        }

        private void SetHeader(bool isHeader)
        {
            IsHeader = isHeader;
            _isDrawn = true;
            Back.enabled = !isHeader;
            Header.SetActive(isHeader);
            Goods.SetActive(!isHeader);
            if (isHeader)
            {
                _item = default;
                Slot.Forget();
            }
        }

        private void HoverButton(bool isOver)
        {
            _isButtonHovered = isOver;
            DrawTip();
        }

        private void DrawTip()
        {
            string tip = _isButtonHovered ? ButtonTip : "";
            if (tip.Length > 0)
            {
                _tooltip.Show(ButtonRect, Rect, tip, "");
            }
            // The tooltip may be gone before this, with the scene.
            else if (_tooltip != null && _tooltip.Hovered == ButtonRect)
            {
                _tooltip.Hide();
            }
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            _isButtonHovered = false;
            DrawTip();
        }
    }
}
