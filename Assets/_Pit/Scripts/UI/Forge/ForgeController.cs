using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.UI.Common;
using Pit.UI.Shop;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;

namespace Pit.UI.Forge
{
    /// <summary>
    /// The forge window (decisions 40 and 41), a global building window opened by the forge, on Craft at its first recipe
    /// with the count 1. Craft lists the recipes in the catalog's order by their result, filtered by the result's category
    /// and searched by its name (a new category or search shows the list from its top; one that hides the chosen recipe
    /// chooses the first shown). The count is typed, stepped by the arrows, set to the most the stash allows by Max (within
    /// UiConfig.CraftCountMax) or back to 1 by Reset. Make, off while an ingredient is short (its tooltip names the first),
    /// sends the recipe and the count once and is held until a tick has run; on the frame the hold lets go the count goes
    /// back to 1 and, when nothing was made, the window says the craft system's own refusal it sees. A made item says "Made:
    /// N x item." The window belongs to its building: it closes itself when the view leaves the hub view.
    /// </summary>
    public sealed class ForgeController : IWindow
    {
        private readonly ForgeView _view;
        private readonly ForgeReader _reader;
        private readonly ICraftCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        private readonly ItemCategories _categories;
        private readonly WatchedLocation _watched;
        private readonly UiConfig _config;
        private readonly ItemCard _card;
        private readonly IWindowOpener _windows;
        private readonly TickHold<ContentId> _hold;
        // The shown recipes' indices in the read's recipes, and what they were made from.
        private readonly List<int> _shown = new List<int>();
        private readonly List<int> _haves = new List<int>(RecipeBlob.MaxIngredients);
        // "Not enough <item>." per item, made once.
        private readonly Dictionary<ContentId, string> _shortTexts = new Dictionary<ContentId, string>();
        private readonly CardSlot _resultSlot;
        private readonly CardSlot[] _boxSlots;
        private uint _shownRead;
        private ItemCategory _shownCategory;
        private string? _shownSearch;
        private uint _shownVersion;
        private ItemCategory _category = ItemCategory.All;
        private string _search = "";
        private ContentId _chosen;
        private int _count = 1;
        // The recipe of the craft sent and not decided yet.
        private ContentId _sent;
        private bool _isWaiting;
        private bool _isMadeNow;
        // The window's line, when it was said and whether it is a made item's.
        private string _message = "";
        private float _messageAt;
        private bool _isMessageSuccess;
        private float _now;
        private bool _isClosed;

        public ForgeController(ForgeView view, ForgeReader reader, TickClock clock, ICraftCommandSender sender, Rejections rejections, ContentAssetIndex assets, ItemCategories categories, WatchedLocation watched, UiConfig config, ItemCard card, IWindowOpener windows)
        {
            _view = view;
            _reader = reader;
            _sender = sender;
            _rejections = rejections;
            _assets = assets;
            _categories = categories;
            _watched = watched;
            _config = config;
            _card = card;
            _windows = windows;
            _hold = new TickHold<ContentId>(clock);
            _resultSlot = new CardSlot(this, view.Result);
            _boxSlots = new CardSlot[view.Boxes.Length];
            for (int i = 0; i < _boxSlots.Length; i++)
            {
                _boxSlots[i] = new CardSlot(this, view.Boxes[i].Slot);
            }

            view.TabClicked = ShowTab;
            view.FilterClicked = Filter;
            view.Search.Changed = Find;
            view.RowClicked = Choose;
            view.SlotClicked = ToggleCard;
            view.Count.Changed = SetCount;
            view.DownClicked = () => SetCount(_count - 1);
            view.UpClicked = () => SetCount(_count + 1);
            view.MaxClicked = SetMax;
            view.ResetClicked = () => SetCount(1);
            view.MakeClicked = Make;
            Frame();
        }

        public WindowId Id => WindowId.Forge;

        public WindowKind Kind => WindowKind.Global;

        public Entity Character => Entity.Null;

        /// <summary>Its read, while it is open.</summary>
        public ForgeReader Reader => _reader;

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
            // Its view is pooled for another opening: a card on its slots goes now, unless the scene took both.
            if (_view != null && _card != null)
            {
                _card.TryCloseIn(_view.transform);
            }
        }

        /// <summary>Shows a tab, as its own tab's click does.</summary>
        public void ShowTab(ForgeTab tab)
        {
            if (_isClosed)
            {
                return;
            }

            _view.ShowTab(tab);
            Frame();
        }

        /// <summary>One frame: the read, a made item, the sent craft decided, the window's line, then everything drawn that changed.</summary>
        private void Frame()
        {
            _reader.Read();
            _isMadeNow = _reader.TryFindCrafted(out var made);
            if (_isMadeNow)
            {
                Say($"Made: {made.Count} x {_assets.ItemName(made.ItemId)}.", true);
            }

            Decide();
            if (_message.Length > 0 && _now - _messageAt >= _config.RejectionSeconds)
            {
                _message = "";
            }

            var read = _reader.Snapshot.Value;
            uint version = _reader.Snapshot.Version;
            if (version != _shownRead || _category != _shownCategory || !ReferenceEquals(_search, _shownSearch))
            {
                Show(read);
                _shownRead = version;
                _shownCategory = _category;
                _shownSearch = _search;
                _shownVersion++;
            }

            int chosen = IndexOfChosen(read);
            var recipe = chosen >= 0 ? read.Recipes[chosen] : null;
            _chosen = recipe?.Id ?? default;
            _view.DrawFilter(_category);
            _view.DrawList(_shown, read, _chosen, _shownVersion);
            _view.DrawEmpty(_shown.Count > 0 ? "" : _search.Length > 0 ? ShopReasons.NothingFound : ShopReasons.NoneInCategory);
            _haves.Clear();
            if (recipe != null)
            {
                var ingredients = recipe.Ingredients;
                for (int i = 0; i < ingredients.Count; i++)
                {
                    _haves.Add(_reader.Have(ingredients[i].Item));
                }
            }

            _view.DrawDetails(recipe, chosen >= 0 ? read.Runs[chosen] : 0, _haves, _count, version);
            DrawMake(recipe, chosen);
            _view.DrawMessage(_message, _isMessageSuccess);
        }

        /// <summary>The recipes the category and the search show, in the catalog's order.</summary>
        private void Show(ForgeSnapshot read)
        {
            _shown.Clear();
            for (int i = 0; i < read.Recipes.Count; i++)
            {
                var result = read.Recipes[i].Result;
                if (_categories.Shows(_category, result) && _categories.IsFound(result, _search))
                {
                    _shown.Add(i);
                }
            }
        }

        /// <summary>Off while a craft is held, or while an ingredient is short for the count: the tooltip names the first.</summary>
        private void DrawMake(RecipeFacts? recipe, int chosen)
        {
            if (recipe == null || _hold.IsAny)
            {
                _view.DrawMake(false, "");
                return;
            }

            var shortOf = _reader.FirstShort(chosen, _count);
            _view.DrawMake(shortOf.IsNone, shortOf.IsNone ? "" : ShortText(shortOf));
        }

        private string ShortText(ContentId item)
        {
            if (!_shortTexts.TryGetValue(item, out string text))
            {
                text = $"Not enough {_assets.ItemName(item)}.";
                _shortTexts.Add(item, text);
            }

            return text;
        }

        /// <summary>
        /// The sent craft, once its hold let go: the count back to 1 and, when nothing was made this frame, the craft
        /// system's own words among the tick's rejections (none when they were lost in a frame that ran several ticks).
        /// </summary>
        private void Decide()
        {
            if (!_isWaiting || _hold.IsHeld(_sent))
            {
                return;
            }

            _isWaiting = false;
            _count = 1;
            if (_isMadeNow)
            {
                return;
            }

            string? reason = OwnReason();
            if (reason != null)
            {
                Say(reason, false);
            }
        }

        /// <summary>The newest of the craft system's words among the tick's rejections; null for none.</summary>
        private string? OwnReason()
        {
            var reasons = _rejections.Reasons;
            for (int i = reasons.Count - 1; i >= 0; i--)
            {
                if (IsCraftRefusal(reasons[i]))
                {
                    return reasons[i];
                }
            }

            return null;
        }

        private bool IsCraftRefusal(string reason)
        {
            return reason == CraftRefusals.Unknown || reason == CraftRefusals.InvalidCount || reason == CraftRefusals.NotEnough;
        }

        private void Say(string message, bool isSuccess)
        {
            _message = message;
            _messageAt = _now;
            _isMessageSuccess = isSuccess;
        }

        /// <summary>The chosen recipe's index; the first shown when it is not shown or none was chosen; -1 for none shown.</summary>
        private int IndexOfChosen(ForgeSnapshot read)
        {
            if (_shown.Count == 0)
            {
                return -1;
            }

            for (int i = 0; i < _shown.Count; i++)
            {
                if (read.Recipes[_shown[i]].Id == _chosen)
                {
                    return _shown[i];
                }
            }

            return _shown[0];
        }

        /// <summary>A category tab clicked: the search field released, its text kept, and a new category's list from its top.</summary>
        private void Filter(ItemCategory category)
        {
            if (_isClosed)
            {
                return;
            }

            _view.Search.Release();
            if (category != _category)
            {
                _category = category;
                _view.RewindList();
            }

            Frame();
        }

        /// <summary>A new search shows the list from its top.</summary>
        private void Find(string text)
        {
            if (_isClosed)
            {
                return;
            }

            _search = text;
            _view.RewindList();
            Frame();
        }

        private void Choose(ContentId recipe)
        {
            if (_isClosed || recipe.IsNone)
            {
                return;
            }

            _chosen = recipe;
            Frame();
        }

        /// <summary>The count, clamped to 1..UiConfig.CraftCountMax.</summary>
        private void SetCount(int count)
        {
            if (_isClosed)
            {
                return;
            }

            _count = Math.Clamp(count, 1, _config.CraftCountMax);
            Frame();
        }

        /// <summary>The most runs the stash allows now, within the cap; 1 when it allows none.</summary>
        private void SetMax()
        {
            var read = _reader.Snapshot.Value;
            int chosen = IndexOfChosen(read);
            int runs = chosen >= 0 ? read.Runs[chosen] : 0;
            SetCount(runs > 0 ? runs : 1);
        }

        /// <summary>The chosen recipe and the count, sent once while nothing is held and nothing is short.</summary>
        private void Make()
        {
            if (_isClosed || _view.Tab != ForgeTab.Craft || _hold.IsAny)
            {
                return;
            }

            var read = _reader.Snapshot.Value;
            int chosen = IndexOfChosen(read);
            if (chosen < 0 || !_reader.FirstShort(chosen, _count).IsNone)
            {
                return;
            }

            var recipe = read.Recipes[chosen].Id;
            _sender.Craft(recipe, _count);
            _hold.Hold(recipe);
            _sent = recipe;
            _isWaiting = true;
            _view.DrawMake(false, "");
        }

        private void ToggleCard(int slot)
        {
            if (!_isClosed)
            {
                (slot < 0 ? _resultSlot : _boxSlots[slot]).ToggleCard();
            }
        }

        /// <summary>A slot of the details as the card sees it: whatever item it shows now, with no padlock.</summary>
        private sealed class CardSlot : ICardSlot
        {
            private readonly ForgeController _window;
            private readonly ItemSlotView _view;

            public CardSlot(ForgeController window, ItemSlotView view)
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
