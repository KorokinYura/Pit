using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Forge
{
    /// <summary>
    /// The forge window's content, on its prefab (manifest forge, decisions 40 and 41): the tabs Craft and Dismantle over
    /// one panel. Craft has the category tabs (the shop's, without Other) and the search over the recipe list, virtualized
    /// (only UiConfig.RecipeRows row views exist, scrolled by whole rows), and the chosen recipe's details on the right: its
    /// result large over the forge's backdrop with its name and count, "Can make: N", a box per ingredient with what the
    /// chosen count needs and the stash has, the count with its arrows, Max and Reset, the window's line and Make. Dismantle
    /// (decision 42) has the search over the stash's grid, the arrow, the list with its "N/M" over it and the crystals its
    /// lines give under it, the window's line, Dismantle and Reset; both of its grids are virtualized <see cref="SlotGrid"/>s
    /// scrolled by whole rows, as the shop's. It writes only what changed, tells <see cref="ForgeController"/> what the
    /// player did, and decides nothing.
    /// </summary>
    public sealed class ForgeView : MonoBehaviour, IViewReset
    {
        private const string Title = "Forge";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Craft and Dismantle, in ForgeTab's order; no navigation.")]
        public ChoiceButton[] Tabs = Array.Empty<ChoiceButton>();
        public TMP_Text[] TabLabels = Array.Empty<TMP_Text>();
        [Tooltip("The Craft tab's parts; shown on Craft only.")]
        public GameObject CraftPage = null!;
        [Tooltip("The Dismantle tab's parts; shown on Dismantle only.")]
        public GameObject DismantlePage = null!;

        [Header("Craft")]
        [Tooltip("The category tabs, in ItemCategories.Row's order without Other; no navigation.")]
        public ChoiceButton[] Filters = Array.Empty<ChoiceButton>();
        [Tooltip("Each tab's glyph, in the same order; tinted plain or chosen.")]
        public Image[] FilterGlyphs = Array.Empty<Image>();
        [Tooltip("Each tab's tooltip, its category's name, below the tab.")]
        public HoverTip[] FilterTips = Array.Empty<HoverTip>();
        [Tooltip("The categories' names, from the manifest's forge.craft.filter.categories, in the same order.")]
        public string[] FilterNames = Array.Empty<string>();
        [Tooltip("Over the recipe list: the result's name.")]
        public SearchField Search = null!;
        [Tooltip("The recipe list; it scrolls by whole rows (its step is the rows' pitch).")]
        public PixelScroll ListScroll = null!;
        [Tooltip("An inactive row in the list's content; the list makes its rows from it.")]
        public RecipeRowView RowTemplate = null!;
        [Tooltip("From one row to the next, down.")]
        public float Pitch;
        [Tooltip("In the list while no recipe is shown: why.")]
        public TMP_Text Empty = null!;
        [Tooltip("The chosen recipe's parts on the right; hidden while none is shown.")]
        public GameObject Details = null!;
        [Tooltip("The headers' labels, 'Result' and 'Ingredients'.")]
        public TMP_Text[] Headers = Array.Empty<TMP_Text>();
        [Tooltip("'Count', left of the field.")]
        public TMP_Text CountLabel = null!;
        [Tooltip("The result, its icon at twice a slot's size; its tooltip and card.")]
        public ItemSlotView Result = null!;
        [Tooltip("Under the result: '<name>  x<ResultCount>'.")]
        public TMP_Text ResultName = null!;
        [Tooltip("Right of 'Ingredients': the runs the stash allows now.")]
        public TMP_Text CanMake = null!;
        [Tooltip("RecipeBlob.MaxIngredients boxes, two columns.")]
        public IngredientBoxView[] Boxes = Array.Empty<IngredientBoxView>();
        public CountField Count = null!;
        [Tooltip("-1, right of the field.")]
        public Button Down = null!;
        [Tooltip("+1, right of Down.")]
        public Button Up = null!;
        public TextButton Max = null!;
        public TextButton Reset = null!;
        [Tooltip("The window's line, over Make: a refusal, or 'Made: N x <item>.'.")]
        public TMP_Text Message = null!;
        public TextButton Make = null!;
        [Tooltip("On Make: why it is off.")]
        public HoverTip MakeTip = null!;

        [Header("Dismantle")]
        [Tooltip("Over the grid: the item's name.")]
        public SearchField DismantleSearch = null!;
        [Tooltip("The stash's grid; it scrolls by whole rows (its step is the slots' pitch).")]
        public PixelScroll DismantleScroll = null!;
        [Tooltip("An inactive slot in the grid's content; the grid makes its slots from it.")]
        public ItemSlotView DismantleSlotTemplate = null!;
        [Tooltip("In the grid while it shows nothing: why.")]
        public TMP_Text DismantleEmpty = null!;
        [Tooltip("The list; it scrolls by whole rows (its step is the slots' pitch).")]
        public PixelScroll DismantleListScroll = null!;
        [Tooltip("An inactive slot in the list's content; the list makes its slots from it.")]
        public ItemSlotView DismantleListTemplate = null!;
        [Tooltip("From one slot to the next, right and down, on both grids.")]
        public float SlotPitch;
        [Tooltip("Over the list: its lines of its capacity, 'N/M'.")]
        public TMP_Text DismantleCount = null!;
        [Tooltip("'Crystals', under the list.")]
        public TMP_Text CrystalsLabel = null!;
        [Tooltip("The crystals the lines give, right aligned.")]
        public TMP_Text CrystalsAmount = null!;
        [Tooltip("The crystal item's icon, right of the amount.")]
        public Image CrystalsIcon = null!;
        [Tooltip("The window's line on Dismantle: a refusal, or a listed item that changed.")]
        public TMP_Text DismantleMessage = null!;
        [Tooltip("Asks first, then sends the list as one deal.")]
        public TextButton Dismantle = null!;
        [Tooltip("On Dismantle: why it is off.")]
        public HoverTip DismantleTip = null!;
        [Tooltip("Clears the list.")]
        public TextButton DismantleReset = null!;

        private readonly List<RecipeRowView> _rows = new List<RecipeRowView>();
        private readonly StringBuilder _text = new StringBuilder(48);
        private readonly TipForward _gridTips = new TipForward();
        private readonly TipForward _listTips = new TipForward();
        private PickListView _list = null!;
        private ItemCategory[] _categories = Array.Empty<ItemCategory>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private Tooltip _tooltip = null!;
        // What was drawn last; -1, nulls and 0 for nothing since the view was made or forgotten.
        private int _chosenFilter = -1;
        private uint _listVersion;
        private int _listCount = -1;
        private int _firstRow = -1;
        private ContentId _listChosen;
        private RecipeFacts? _detailsRecipe;
        private bool? _isDetailsShown;
        private int _detailsCount = -1;
        private uint _detailsVersion;
        private int _runs = -1;
        private string _empty = "";
        private string _message = "";
        private bool _isMessageSuccess;
        private bool _isMakeUsable = true;
        private string _whyNot = "";
        // Dismantle's, as last drawn; -1 and "" for nothing since the view was made or forgotten.
        private string _dismantleEmpty = "";
        private long _crystals = -1;
        private ContentId _crystalItem;
        private string _dismantleWhyNot = "";
        private bool _isDismantleUsable = true;
        private bool _mayReset = true;

        public ForgeTab Tab { get; private set; }

        /// <summary>The recipe the details show; none while they are blank.</summary>
        public ContentId Chosen => _detailsRecipe?.Id ?? default;

        /// <summary>The list's row views, made once; those past the shown recipes are hidden.</summary>
        public IReadOnlyList<RecipeRowView> Rows => _rows;

        /// <summary>The category tabs' categories, in their order.</summary>
        public IReadOnlyList<ItemCategory> Categories => _categories;

        public Action<ForgeTab>? TabClicked { get; set; }

        public Action<ItemCategory>? FilterClicked { get; set; }

        public Action<ContentId>? RowClicked { get; set; }

        /// <summary>A slot of the details was left clicked: -1 for the result, else the ingredient box's index.</summary>
        public Action<int>? SlotClicked { get; set; }

        public Action? DownClicked { get; set; }

        public Action? UpClicked { get; set; }

        public Action? MaxClicked { get; set; }

        public Action? ResetClicked { get; set; }

        public Action? MakeClicked { get; set; }

        /// <summary>Dismantle's grid.</summary>
        public SlotGrid DismantleGrid { get; private set; } = null!;

        /// <summary>Dismantle's list.</summary>
        public SlotGrid DismantleList => _list.Grid;

        /// <summary>A view of Dismantle's grid was clicked.</summary>
        public Action<int, PointerEventData.InputButton>? GoodClicked { get; set; }

        /// <summary>A view of Dismantle's list was clicked.</summary>
        public Action<int, PointerEventData.InputButton>? LineClicked { get; set; }

        public Action? DismantleClicked { get; set; }

        public Action? DismantleResetClicked { get; set; }

        /// <summary>Once, when the view is made: the list's rows, the slots, the buttons, the texts' colors.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemCategories categories)
        {
            _config = config;
            _assets = assets;
            _tooltip = tooltip;
            // No recipe makes a trophy, so the forge has no Other tab.
            _categories = categories.Row.Where(category => category != ItemCategory.Other).ToArray();
            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
            RowTemplate.gameObject.SetActive(false);
            for (int i = 0; i < config.RecipeRows; i++)
            {
                var row = Instantiate(RowTemplate, RowTemplate.transform.parent, false);
                row.name = $"Row{i}";
                row.Attach(config, tooltip);
                row.Button.onClick.AddListener(() => RowClicked?.Invoke(row.Recipe));
                row.gameObject.SetActive(false);
                _rows.Add(row);
            }

            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = (ForgeTab)i;
                Tabs[i].onClick.AddListener(() => TabClicked?.Invoke(tab));
            }

            for (int i = 0; i < Filters.Length; i++)
            {
                var category = _categories[i];
                Filters[i].onClick.AddListener(() => FilterClicked?.Invoke(category));
                FilterTips[i].Attach(tooltip, FilterNames[i], "", TipSide.Below, (RectTransform)Filters[i].transform);
                FilterGlyphs[i].color = config.TextColor;
            }

            Search.Attach(config);
            Count.Attach(config, config.CraftCountMax);
            Result.AttachShown(config, looks, tooltip, itemTooltip, null);
            Result.Slot.Clicked = button => OnSlotClicked(button, -1);
            for (int i = 0; i < Boxes.Length; i++)
            {
                int box = i;
                Boxes[i].Attach(config, looks, tooltip, itemTooltip);
                Boxes[i].Slot.Slot.Clicked = button => OnSlotClicked(button, box);
            }

            Down.onClick.AddListener(() => DownClicked?.Invoke());
            Up.onClick.AddListener(() => UpClicked?.Invoke());
            Max.Attach(config);
            Max.onClick.AddListener(() => MaxClicked?.Invoke());
            Reset.Attach(config);
            Reset.onClick.AddListener(() => ResetClicked?.Invoke());
            Make.Attach(config);
            Make.onClick.AddListener(() => MakeClicked?.Invoke());
            MakeTip.Attach(tooltip, "", "");
            DismantleGrid = new SlotGrid(DismantleScroll.content, DismantleSlotTemplate, SlotPitch, DismantleScroll);
            DismantleGrid.Attach(config.DismantleGridColumns, config.DismantleGridRows, (slot, view) =>
            {
                slot.Attach(config, looks, tooltip, itemTooltip, _gridTips, view);
                slot.Slot.Clicked = button => GoodClicked?.Invoke(view, button);
            });
            var list = new SlotGrid(DismantleListScroll.content, DismantleListTemplate, SlotPitch, DismantleListScroll);
            _list = new PickListView(list, DismantleCount, config.DismantleListColumns, config);
            list.Attach(config.DismantleListColumns, config.DismantleListRows, (slot, view) =>
            {
                slot.Attach(config, looks, tooltip, itemTooltip, _listTips, view);
                slot.Slot.Clicked = button => LineClicked?.Invoke(view, button);
            });
            DismantleSearch.Attach(config);
            Dismantle.Attach(config);
            Dismantle.onClick.AddListener(() => DismantleClicked?.Invoke());
            DismantleTip.Attach(tooltip, "", "");
            DismantleReset.Attach(config);
            DismantleReset.onClick.AddListener(() => DismantleResetClicked?.Invoke());
            DismantleEmpty.color = config.DisabledTextColor;
            DismantleMessage.color = config.WarningColor;
            CrystalsLabel.color = config.TextColor;
            CrystalsAmount.color = config.DigitColor;
            Empty.color = config.DisabledTextColor;
            Message.color = config.WarningColor;
            ResultName.color = config.TitleColor;
            CountLabel.color = config.TextColor;
            foreach (var header in Headers)
            {
                header.color = config.HotkeyColor;
            }

            Present(ForgeTab.Craft);
        }

        /// <summary>Nothing of the last opening: on Craft, nothing drawn, the search empty, the count 1, the list at its top.</summary>
        public void Forget()
        {
            TabClicked = null;
            FilterClicked = null;
            RowClicked = null;
            SlotClicked = null;
            DownClicked = null;
            UpClicked = null;
            MaxClicked = null;
            ResetClicked = null;
            MakeClicked = null;
            foreach (var row in _rows)
            {
                row.Forget();
                row.gameObject.SetActive(false);
            }

            Search.Forget();
            Count.Forget();
            Result.Forget();
            foreach (var box in Boxes)
            {
                box.Slot.Forget();
                box.Forget();
            }

            _chosenFilter = -1;
            _listVersion = 0;
            _listCount = -1;
            _firstRow = -1;
            _listChosen = default;
            _detailsRecipe = null;
            _isDetailsShown = null;
            _detailsCount = -1;
            _detailsVersion = 0;
            _runs = -1;
            _empty = "";
            Empty.gameObject.SetActive(false);
            DrawMessage("", false);
            _isMakeUsable = true;
            Make.interactable = true;
            _whyNot = "";
            MakeTip.Say("", "");
            GoodClicked = null;
            LineClicked = null;
            DismantleClicked = null;
            DismantleResetClicked = null;
            ShowTips(null, null);
            DismantleGrid.Forget();
            _list.Forget();
            DismantleSearch.Forget();
            _dismantleEmpty = "";
            DismantleEmpty.gameObject.SetActive(false);
            _crystals = -1;
            _crystalItem = default;
            CrystalsIcon.sprite = null;
            CrystalsIcon.enabled = false;
            _dismantleWhyNot = "";
            _isDismantleUsable = true;
            Dismantle.interactable = true;
            DismantleTip.Say("", "");
            _mayReset = true;
            DismantleReset.interactable = true;
            Present(ForgeTab.Craft);
        }

        /// <summary>Whose tooltip lines Dismantle's grids' slots show: the page's.</summary>
        public void ShowTips(IItemTipLines? grid, IItemTipLines? list)
        {
            _gridTips.Target = grid;
            _listTips.Target = list;
        }

        /// <summary>Dismantle's list: its lines, then empty slots to its places' end (the shop's list's rule, decision 26).</summary>
        public void DrawDismantleList(PickList list)
        {
            _list.Draw(list, ItemPlace.DismantleLine);
        }

        /// <summary>Scrolls Dismantle's list by the fewest whole rows that show a line.</summary>
        public void ShowDismantleLine(PickList list, int line)
        {
            _list.Reveal(list, line);
        }

        /// <summary>In Dismantle's grid while it shows nothing: why; empty hides it.</summary>
        public void DrawDismantleEmpty(string text)
        {
            if (ReferenceEquals(text, _dismantleEmpty))
            {
                return;
            }

            _dismantleEmpty = text;
            DismantleEmpty.gameObject.SetActive(text.Length > 0);
            DismantleEmpty.SetText(text);
        }

        /// <summary>The list's lines of its capacity, in the warning color while full.</summary>
        public void DrawDismantleCount(int lines, int capacity)
        {
            _list.DrawCount(lines, capacity);
        }

        /// <summary>The crystals the lines give, and the crystal item's icon; each written when it changed.</summary>
        public void DrawCrystals(long crystals, ContentId crystalItem)
        {
            if (crystals != _crystals)
            {
                _crystals = crystals;
                CrystalsAmount.SetText(default(NumberText).AppendAmount(_text.Clear(), crystals));
            }

            if (crystalItem != _crystalItem)
            {
                _crystalItem = crystalItem;
                var icon = crystalItem.IsNone ? null : _assets.ItemIcon(crystalItem);
                CrystalsIcon.sprite = icon;
                CrystalsIcon.enabled = icon != null;
            }
        }

        /// <summary>Dismantle: whether it can be clicked, the tooltip saying why not.</summary>
        public void DrawDismantle(string whyNot)
        {
            bool isUsable = whyNot.Length == 0;
            if (isUsable != _isDismantleUsable)
            {
                _isDismantleUsable = isUsable;
                Dismantle.interactable = isUsable;
            }

            if (!ReferenceEquals(whyNot, _dismantleWhyNot))
            {
                _dismantleWhyNot = whyNot;
                DismantleTip.Say(whyNot, "");
            }
        }

        public void DrawDismantleReset(bool mayReset)
        {
            if (mayReset != _mayReset)
            {
                _mayReset = mayReset;
                DismantleReset.interactable = mayReset;
            }
        }

        /// <summary>Shows a tab, its lists from the top, drawn at the next draw.</summary>
        public void ShowTab(ForgeTab tab)
        {
            if (tab != Tab)
            {
                Present(tab);
            }
        }

        /// <summary>The list from its top, as a new category or search shows it.</summary>
        public void RewindList()
        {
            ListScroll.Rewind();
            _firstRow = -1;
        }

        /// <summary>The chosen category's tab chosen, each glyph's plain or chosen tint; written only when it changed.</summary>
        public void DrawFilter(ItemCategory chosen)
        {
            int index = Array.IndexOf(_categories, chosen);
            if (index == _chosenFilter)
            {
                return;
            }

            _chosenFilter = index;
            for (int i = 0; i < Filters.Length; i++)
            {
                bool isChosen = i == index;
                Filters[i].Choose(isChosen);
                FilterGlyphs[i].color = isChosen ? _config.DigitColor : _config.TextColor;
            }
        }

        /// <summary>
        /// The shown recipes by whole rows from the list's scroll, never an empty row under the last; the chosen one chosen,
        /// one the stash can't make once dimmed. Drawn again only when the rows' version, the scroll's first row or the
        /// chosen recipe changed.
        /// </summary>
        /// <param name="shown">The shown recipes' indices in the read's recipes.</param>
        /// <param name="version">Moves whenever the shown rows or their runs changed.</param>
        public void DrawList(IReadOnlyList<int> shown, ForgeSnapshot read, ContentId chosen, uint version)
        {
            int count = shown.Count;
            var content = ListScroll.content;
            if (!Mathf.Approximately(content.sizeDelta.y, count * Pitch))
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, count * Pitch);
            }

            int lastFirst = Math.Max(count - _rows.Count, 0);
            int firstRow = Mathf.RoundToInt(content.anchoredPosition.y / Pitch);
            if (firstRow > lastFirst || firstRow < 0)
            {
                firstRow = Math.Clamp(firstRow, 0, lastFirst);
                ListScroll.StopMovement();
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, firstRow * Pitch);
            }

            if (count == _listCount && version == _listVersion && firstRow == _firstRow && chosen == _listChosen)
            {
                return;
            }

            _listCount = count;
            _listVersion = version;
            _firstRow = firstRow;
            _listChosen = chosen;
            for (int i = 0; i < _rows.Count; i++)
            {
                int place = firstRow + i;
                var view = _rows[i];
                if (place >= count)
                {
                    if (view.gameObject.activeSelf)
                    {
                        view.gameObject.SetActive(false);
                    }

                    continue;
                }

                var rect = (RectTransform)view.transform;
                var position = new Vector2(rect.anchoredPosition.x, -place * Pitch);
                if (rect.anchoredPosition != position)
                {
                    rect.anchoredPosition = position;
                }

                if (!view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(true);
                }

                int index = shown[place];
                var recipe = read.Recipes[index];
                view.Show(recipe.Id, _assets.ItemIcon(recipe.Result), _assets.ItemName(recipe.Result), read.Runs[index] < 1, recipe.Id == chosen);
            }
        }

        /// <summary>In the list while it shows nothing: why; empty hides it.</summary>
        public void DrawEmpty(string text)
        {
            if (ReferenceEquals(text, _empty))
            {
                return;
            }

            _empty = text;
            Empty.gameObject.SetActive(text.Length > 0);
            Empty.SetText(text);
        }

        /// <summary>
        /// The chosen recipe's details; blank (hidden, with the count row and Make) for none. The result and its name only
        /// when the recipe changed; "Can make", the boxes' amounts and the count only when the recipe, the count or the read
        /// changed, each text written only when its value did.
        /// </summary>
        /// <param name="haves">What the stash has of each ingredient, in the recipe's order.</param>
        public void DrawDetails(RecipeFacts? recipe, int runs, IReadOnlyList<int> haves, int count, uint version)
        {
            bool isShown = recipe != null;
            if (isShown != _isDetailsShown)
            {
                _isDetailsShown = isShown;
                Details.SetActive(isShown);
            }

            if (recipe == null)
            {
                _detailsRecipe = null;
                return;
            }

            bool isNew = recipe != _detailsRecipe;
            if (!isNew && count == _detailsCount && version == _detailsVersion)
            {
                return;
            }

            _detailsCount = count;
            _detailsVersion = version;
            if (isNew)
            {
                _detailsRecipe = recipe;
                Result.Show(new SlotItem(recipe.Result, 1, Entity.Null, 0, false));
                _text.Clear().Append(_assets.ItemName(recipe.Result)).Append("  x");
                default(NumberText).AppendAmount(_text, recipe.ResultCount);
                ResultName.SetText(_text);
                ResultName.color = _assets.TryGetItem(recipe.Result, out var item) ? _config.NameColorOf(item.Rarity) : _config.TitleColor;
            }

            if (runs != _runs)
            {
                _runs = runs;
                _text.Clear().Append("Can make: ");
                default(NumberText).AppendAmount(_text, runs);
                CanMake.SetText(_text);
                CanMake.color = runs > 0 ? _config.SuccessColor : _config.WarningColor;
            }

            var ingredients = recipe.Ingredients;
            for (int i = 0; i < Boxes.Length; i++)
            {
                if (i < ingredients.Count)
                {
                    var ingredient = ingredients[i];
                    Boxes[i].Show(ingredient.Item, _assets.ItemName(ingredient.Item), (long)ingredient.Count * count, haves[i]);
                }
                else
                {
                    Boxes[i].ShowNone();
                }
            }

            Count.Show(count);
        }

        /// <summary>Make: whether it can be clicked, the tooltip saying why not (empty while held).</summary>
        public void DrawMake(bool isUsable, string whyNot)
        {
            if (isUsable != _isMakeUsable)
            {
                _isMakeUsable = isUsable;
                Make.interactable = isUsable;
            }

            if (!ReferenceEquals(whyNot, _whyNot))
            {
                _whyNot = whyNot;
                MakeTip.Say(whyNot, "");
            }
        }

        /// <summary>The window's line, on either tab: a refusal in the warning color, a made item in the success color; empty for none.</summary>
        public void DrawMessage(string message, bool isSuccess)
        {
            if (string.Equals(message, _message, StringComparison.Ordinal) && isSuccess == _isMessageSuccess)
            {
                return;
            }

            _message = message;
            _isMessageSuccess = isSuccess;
            var color = isSuccess ? _config.SuccessColor : _config.WarningColor;
            // One line per window: each tab has its place for it.
            Message.SetText(message);
            Message.color = color;
            DismantleMessage.SetText(message);
            DismantleMessage.color = color;
        }

        private void OnSlotClicked(PointerEventData.InputButton button, int slot)
        {
            if (button == PointerEventData.InputButton.Left)
            {
                SlotClicked?.Invoke(slot);
            }
        }

        private void Present(ForgeTab tab)
        {
            Tab = tab;
            CraftPage.SetActive(tab == ForgeTab.Craft);
            DismantlePage.SetActive(tab == ForgeTab.Dismantle);
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool isChosen = i == (int)tab;
                Tabs[i].Choose(isChosen);
                TabLabels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
                // The chosen tab joins the panel under it; the others stand on its edge, higher.
                var rect = (RectTransform)Tabs[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, isChosen ? 0f : _config.TabLift);
            }

            RewindList();
            DismantleGrid.Rewind();
            DismantleList.Rewind();
            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered != null && _tooltip.Hovered.IsChildOf(transform))
            {
                _tooltip.Hide();
            }
        }
    }
}
