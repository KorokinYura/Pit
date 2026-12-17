using System;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// A village window's item slot as the card sees it (the shop's grids, the quests' rewards, the forge's slots): whatever
    /// item it shows now, none once its window closed, with no padlock and no Shift+click target.
    /// </summary>
    public sealed class CardSlot : ICardSlot
    {
        private readonly ItemSlotView _view;
        private readonly ItemCard _card;
        private readonly Func<bool> _isClosed;

        /// <param name="isClosed">Whether its window closed; asked whenever the card reads the slot.</param>
        public CardSlot(ItemSlotView view, ItemCard card, Func<bool> isClosed)
        {
            _view = view;
            _card = card;
            _isClosed = isClosed;
        }

        public RectTransform Rect => _view.Rect;

        public ShownItem Item => _isClosed() ? default : _view.Item;

        public bool CanLock => false;

        public string ShiftTarget => "";

        public void ToggleLock()
        {
        }

        /// <summary>The card on it, or off; nothing on an empty slot.</summary>
        public void ToggleCard()
        {
            if (!_view.Item.IsNone)
            {
                _card.Toggle(this);
            }
        }
    }
}
