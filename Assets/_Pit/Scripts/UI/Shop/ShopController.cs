using System;
using System.Collections.Generic;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The shop window with lists (decisions 14 to 18), opened by the shop building. Each tab has its own list, only the
    /// window's until its confirm: a right click on the left grid lists one unit, Shift+right click a whole stack; on the
    /// list a right click takes one back, Shift+right click the whole line; a left click shows the item's card. The
    /// confirm sends the shown tab's list as one deal and the tab waits, frozen, for its answer, which every waiting tab
    /// settles each frame, shown or not: done clears the list, refused keeps it with its reason on the window's line.
    /// Buy goes into the stash or, with Into toggled, into the bag of the character selected in the village. Only the shown
    /// tab reads its part of the world. Buy and Sell each have their own category filter and search over the left grid
    /// (decisions 20 to 24): a new filter or search shows the grid from its top and leaves the list alone. A pick that
    /// changed the list scrolls it to the line it changed (decision 27). The window belongs to its building: it closes
    /// itself when the view leaves the hub view, and its lists go with it.
    /// </summary>
    public sealed class ShopController : IWindow
    {
        private const string IntoStash = "Into: Stash";

        private readonly ShopView _view;
        private readonly ShopReader _reader;
        private readonly StashReader _stash;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly RosterReader _roster;
        private readonly Rejections _rejections;
        private readonly UiConfig _config;
        private readonly ItemCard _card;
        private readonly Controls _controls;
        private readonly IWindowOpener _windows;
        // In ShopTab's order.
        private readonly IShopPage[] _pages;
        private readonly List<CardSlot> _goodsSlots = new List<CardSlot>();
        private readonly List<CardSlot> _listSlots = new List<CardSlot>();
        // Whose bag a buy goes to; none for the stash.
        private Entity _into;
        // The Into line, made again only when the character changes.
        private string _intoLine = "";
        private Entity _intoOwner;
        private FixedString64Bytes _intoOwnerName;
        // The window's line and when it was said; the rejections read before this opening aren't its.
        private string _message = "";
        private float _messageAt;
        private uint _rejectionsSeen;
        private float _now;
        private bool _isClosed;

        public ShopController(ShopView view, ShopReader reader, StashReader stash, WatchedLocation watched, Selection selection, RosterReader roster, Rejections rejections, UiConfig config, ItemCard card, Controls controls, IWindowOpener windows, IShopPage[] pages)
        {
            _view = view;
            _reader = reader;
            _stash = stash;
            _watched = watched;
            _selection = selection;
            _roster = roster;
            _rejections = rejections;
            _config = config;
            _card = card;
            _controls = controls;
            _windows = windows;
            _pages = pages;
            _rejectionsSeen = rejections.Version;
            view.TabClicked = ShowTab;
            view.IntoClicked = ToggleInto;
            view.ConfirmClicked = Confirm;
            view.ResetClicked = ResetList;
            view.GoodClicked = OnGoodClicked;
            view.GoodShiftRightClicked = index =>
            {
                if (!_isClosed)
                {
                    Pick(index, true);
                }
            };
            view.LineClicked = OnLineClicked;
            view.LineShiftRightClicked = index =>
            {
                if (!_isClosed)
                {
                    Shown.Return(_view.List.PlaceOf(index), true);
                }
            };
            view.IsShiftHeld = () => _controls.IsShiftHeld;
            view.Search.Changed = Find;
            view.FilterClicked = Filter;
            foreach (var slot in view.Goods.Views)
            {
                _goodsSlots.Add(new CardSlot(this, slot));
            }

            foreach (var slot in view.List.Views)
            {
                _listSlots.Add(new CardSlot(this, slot));
            }

            view.ShowTips(Shown.GoodsTips, Shown.ListTips);
            Frame();
        }

        public WindowId Id => WindowId.Shop;

        public WindowKind Kind => WindowKind.Global;

        public Entity Character => Entity.Null;

        private IShopPage Shown => _pages[(int)_view.Tab];

        public void Refresh(float now)
        {
            if (!_watched.IsHub)
            {
                _windows.Close(this);
                return;
            }

            _now = now;
            Frame();
        }

        public void Close()
        {
            _isClosed = true;
            foreach (var page in _pages)
            {
                page.Forget();
            }

            // Its view is pooled for another opening: a card on its slots goes now, unless the scene took both.
            if (_view != null && _card != null)
            {
                _card.TryCloseIn(_view.transform);
            }
        }

        /// <summary>One frame: the answers settled, the shown tab read, the window's line, then everything drawn that changed.</summary>
        private void Frame()
        {
            _reader.ReadGoods();
            _reader.ReadAnswers();
            var answers = _reader.Snapshot.Value.Answers;
            ShowMessage(_pages[(int)ShopTab.Buy].Settle(answers.Buy));
            ShowMessage(_pages[(int)ShopTab.Sell].Settle(answers.Sell));
            ShowMessage(_pages[(int)ShopTab.Buyback].Settle(answers.Buyback));
            var page = Shown;
            // Before the draw: Buy makes its shown goods again here when the goods, the filter or the search changed.
            if (page.Read())
            {
                Tell(ShopReasons.Dropped);
            }

            if (_rejections.Version != _rejectionsSeen)
            {
                _rejectionsSeen = _rejections.Version;
                var reasons = _rejections.Reasons;
                if (reasons.Count > 0)
                {
                    ShowMessage(reasons[reasons.Count - 1]);
                }
            }

            if (_message.Length > 0 && _now - _messageAt >= _config.RejectionSeconds)
            {
                _message = "";
            }

            long gold = _roster.Snapshot.Value.Gold;
            _view.DrawFilter(page.HasFilter, page.Category);
            page.Draw();
            long total = page.Total;
            _view.DrawGold(gold);
            _view.DrawTotal(total, _view.Tab != ShopTab.Sell && total > gold);
            _view.DrawCount(page.List.Lines.Count, page.List.Capacity);
            _view.DrawConfirm(page.ConfirmLabel, page.WhyNotConfirm(gold));
            _view.DrawReset(page.MayReset);
            if (_view.Tab == ShopTab.Buy)
            {
                DrawInto();
            }

            _view.DrawMessage(_message);
        }

        /// <summary>
        /// A reason on the window's line, from now; empty says nothing, and the words already shown stay as they are (a
        /// refused deal's reason comes back as the simulation's rejection the next frame).
        /// </summary>
        private void ShowMessage(string reason)
        {
            if (reason.Length == 0 || string.Equals(reason, _message, StringComparison.Ordinal))
            {
                return;
            }

            _message = reason;
            _messageAt = _now;
        }

        /// <summary>
        /// The window's own reason: on its line at once and only there, never on the shared line above the bottom bar, which
        /// would cover the window's lower band (decision 18).
        /// </summary>
        private void Tell(string reason)
        {
            ShowMessage(reason);
            _view.DrawMessage(_message);
        }

        private void ShowTab(ShopTab tab)
        {
            if (_isClosed)
            {
                return;
            }

            _view.ShowTab(tab);
            // The tab's own text, its owner not told: the switch runs no search (decision 24).
            _view.Search.Show(Shown.Search);
            _view.ShowTips(Shown.GoodsTips, Shown.ListTips);
            Frame();
        }

        /// <summary>A new search of the shown tab shows the grid from its top.</summary>
        private void Find(string text)
        {
            if (_isClosed)
            {
                return;
            }

            Shown.Find(text);
            _view.Goods.Rewind();
            Frame();
        }

        /// <summary>
        /// A filter tab clicked: the search field released, its text kept, and a new category's grid from its top (decisions
        /// 20 and 21); the chosen one clicked again keeps the scroll.
        /// </summary>
        private void Filter(ItemCategory category)
        {
            if (_isClosed)
            {
                return;
            }

            _view.Search.Release();
            if (category != Shown.Category)
            {
                Shown.Filter(category);
                _view.Goods.Rewind();
            }

            Frame();
        }

        private void Confirm()
        {
            var page = Shown;
            if (_isClosed || page.WhyNotConfirm(_roster.Snapshot.Value.Gold).Length > 0)
            {
                return;
            }

            page.Confirm(_into == Entity.Null ? _stash.FindStash() : new ItemContainerRef { Owner = _into, Kind = ContainerKind.Inventory });
            _view.DrawConfirm(page.ConfirmLabel, page.WhyNotConfirm(_roster.Snapshot.Value.Gold));
            _view.DrawReset(page.MayReset);
        }

        private void ResetList()
        {
            if (!_isClosed && Shown.MayReset)
            {
                Shown.List.Clear();
            }
        }

        private void OnGoodClicked(int view, PointerEventData.InputButton button)
        {
            if (_isClosed)
            {
                return;
            }

            if (button == PointerEventData.InputButton.Left)
            {
                _goodsSlots[view].ToggleCard();
            }
            else if (button == PointerEventData.InputButton.Right)
            {
                Pick(view, false);
            }
        }

        /// <summary>A unit or a stack of a left grid's view into the shown list; a pick that changed it shows the line it changed.</summary>
        private void Pick(int view, bool isWhole)
        {
            var page = Shown;
            uint version = page.List.Version;
            Tell(page.Pick(view, isWhole));
            if (page.List.Version != version && page.List.Touched >= 0)
            {
                _view.ShowLine(page.List, page.List.Touched);
            }
        }

        private void OnLineClicked(int view, PointerEventData.InputButton button)
        {
            if (_isClosed)
            {
                return;
            }

            if (button == PointerEventData.InputButton.Left)
            {
                _listSlots[view].ToggleCard();
            }
            else if (button == PointerEventData.InputButton.Right)
            {
                Shown.Return(_view.List.PlaceOf(view), false);
            }
        }

        /// <summary>The stash, or the selected character in the village's bag, and back.</summary>
        private void ToggleInto()
        {
            _into = _into == Entity.Null && TryFindTaker(out var taker, out _) ? taker : Entity.Null;
            DrawInto();
        }

        /// <summary>
        /// Into names the character while it is still the one selected, in the hub and alive; otherwise it goes back to the
        /// stash. It can be toggled only while such a character is selected.
        /// </summary>
        private void DrawInto()
        {
            bool hasTaker = TryFindTaker(out var taker, out var character);
            if (_into != Entity.Null && (!hasTaker || taker != _into))
            {
                _into = Entity.Null;
            }

            _view.DrawInto(_into == Entity.Null ? IntoStash : IntoLine(_into, character.Name), hasTaker, VillageLines.SelectFirst);
        }

        private string IntoLine(Entity owner, in FixedString64Bytes name)
        {
            if (owner != _intoOwner || name != _intoOwnerName)
            {
                _intoOwner = owner;
                _intoOwnerName = name;
                _intoLine = $"Into: {name}";
            }

            return _intoLine;
        }

        /// <summary>The character selected in the village; none while none is, or it is out or dead.</summary>
        private bool TryFindTaker(out Entity taker, out RosterCharacter character)
        {
            taker = _selection.Selected;
            return _roster.Snapshot.Value.TryFindLivingInHub(taker, out character);
        }

        /// <summary>A slot of either grid as the card sees it: whatever it shows now. The shop's items have no padlock.</summary>
        private sealed class CardSlot : ICardSlot
        {
            private readonly ShopController _window;
            private readonly ItemSlotView _view;

            public CardSlot(ShopController window, ItemSlotView view)
            {
                _window = window;
                _view = view;
            }

            public RectTransform Rect => _view.Rect;

            public ShownItem Item => _window._isClosed ? default : _view.Item;

            public bool CanLock => false;

            public string ShiftTarget => "";

            public void ToggleLock()
            {
            }

            public void ToggleCard()
            {
                if (!_view.Item.IsNone)
                {
                    _window._card.Toggle(this);
                }
            }
        }
    }
}
