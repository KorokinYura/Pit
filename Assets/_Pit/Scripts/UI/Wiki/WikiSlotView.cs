using System;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The wiki's small slot, on its prefab: an open item's icon over its rarity's color, with the item's tooltip; a closed one's
    /// "?" over an empty slot, which says nothing of it. A left click on an open one tells the owner.
    /// </summary>
    public sealed class WikiSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Image Back = null!;
        [Tooltip("The item's icon, scaled from 32, under the frame; decoration.")]
        public Image Icon = null!;
        [Tooltip("'?' in the icon's place.")]
        public TMP_Text Unknown = null!;

        private UiConfig _config = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private ItemTooltip _itemTooltip = null!;
        private Action<ContentId, WikiTab> _clicked = null!;

        /// <summary>The item it shows; none for a closed one.</summary>
        public ContentId Item { get; private set; }

        private RectTransform Rect => (RectTransform)transform;

        /// <summary>Once, when the view is made.</summary>
        /// <param name="clicked">Takes the item and its tab.</param>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, Action<ContentId, WikiTab> clicked)
        {
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _clicked = clicked;
            Unknown.color = config.HotkeyColor;
        }

        public void Show(ContentId item)
        {
            Item = item;
            var icon = _looks.IconOf(default, item);
            Icon.sprite = icon;
            Icon.enabled = icon != null;
            Back.color = _looks.BackOf(default, item);
            Unknown.gameObject.SetActive(false);
            _itemTooltip.Refresh(Rect, new ShownItem(item));
        }

        public void ShowClosed()
        {
            Item = default;
            Icon.sprite = null;
            Icon.enabled = false;
            Back.color = _config.EmptySlotColor;
            Unknown.gameObject.SetActive(true);
            _itemTooltip.Refresh(Rect, new ShownItem(Item));
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            // For a closed one too, with nothing to say: the tooltip comes once the item opens under the resting pointer.
            _itemTooltip.Show(Rect, Rect, new ShownItem(Item));
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            HideTip();
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left && !Item.IsNone)
            {
                _clicked(Item, WikiTab.Items);
            }
        }

        private void HideTip()
        {
            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered == Rect)
            {
                _tooltip.Hide();
            }
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            HideTip();
        }
    }
}
