using System;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The wiki window's content, on its prefab (manifest wiki): the tabs, "Show all" over the body's right end in the builds that
    /// have it, the tab's search and list at the left (the items' under their category filter) and the chosen entry's page at the
    /// right. It writes only what changed, tells <see cref="WikiController"/> what the player did, and decides nothing.
    /// </summary>
    public sealed class WikiView : MonoBehaviour, IViewReset
    {
        private const string Title = "Wiki";
        private const string NoEnemies = "No enemies met yet.";
        private const string NoItems = "No items found yet.";

        // The tabs, in the prefab's order.
        private readonly WikiTab[] _order = { WikiTab.Enemies, WikiTab.Items };

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Enemies, then Items; no navigation.")]
        public ChoiceButton[] Tabs = Array.Empty<ChoiceButton>();
        public TMP_Text[] TabLabels = Array.Empty<TMP_Text>();
        [Tooltip("Inactive: only the dev tools' builds show it.")]
        public CheckBox ShowAll = null!;
        public TMP_Text ShowAllLabel = null!;
        public WikiListView Enemies = null!;
        [Tooltip("Inactive until its tab is chosen; the filter is in it.")]
        public WikiListView Items = null!;
        [Tooltip("The items' category tabs in ItemCategories.Row's order; no navigation.")]
        public ChoiceButton[] Filters = Array.Empty<ChoiceButton>();
        public Image[] FilterGlyphs = Array.Empty<Image>();
        public HoverTip[] FilterTips = Array.Empty<HoverTip>();
        [Tooltip("The categories' names, from the manifest's shop.filter.categories, in the same order.")]
        public string[] FilterNames = Array.Empty<string>();
        [Tooltip("The chosen entry's page, as high as the enemies' tab has it.")]
        public WikiColumn Details = null!;
        [Tooltip("How much lower the page begins on the items' tab, beside the filter (manifest wiki.items.details.y less the enemies').")]
        public float ItemsDrop;
        public EnemyPage EnemyPage = null!;
        [Tooltip("Inactive until its tab is chosen.")]
        public ItemPage ItemPage = null!;
        [Tooltip("In the page's place while nothing is chosen: why there is nothing to choose.")]
        public TMP_Text Nothing = null!;

        private TabStrip _tabs = null!;
        private FilterStrip _filter = null!;
        // The page's top and that of what stands in its place, on the enemies' tab.
        private float _detailsTop;
        private float _nothingTop;
        // What is shown, as drawn; None and none for nothing.
        private WikiTab _tab;
        private ContentId _entry;
        private uint _openVersion;

        public Action? ShowAllClicked { get; set; }

        public Action<WikiTab>? TabClicked { get; set; }

        public Action<ItemCategory>? FilterClicked
        {
            get => _filter.Clicked;
            set => _filter.Clicked = value;
        }

        private WikiPage Page => _tab == WikiTab.Items ? ItemPage : EnemyPage;

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, WikiFacts facts, WikiKnowledge knowledge, EnemyNumbersReader numbers, ItemCategories categories, ItemText itemText, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
            _tabs = new TabStrip(Tabs, TabLabels, config);
            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = _order[i];
                Tabs[i].onClick.AddListener(() => TabClicked?.Invoke(tab));
            }

            _filter = new FilterStrip(Filters, FilterGlyphs, FilterTips, FilterNames, null, categories.Row, config, tooltip);
            ShowAll.onClick.AddListener(() => ShowAllClicked?.Invoke());
            ShowAll.Set(false);
            ShowAll.gameObject.SetActive(false);
            ShowAllLabel.color = config.HotkeyColor;
            Nothing.color = config.DisabledTextColor;
            _detailsTop = ((RectTransform)Details.transform).offsetMax.y;
            _nothingTop = Nothing.rectTransform.anchoredPosition.y;
            Enemies.Attach(config, looks, tooltip, itemTooltip, config.WikiEnemyRows);
            Items.Attach(config, looks, tooltip, itemTooltip, config.WikiItemRows);
            Details.Attach(config, looks, tooltip, itemTooltip);
            EnemyPage.Attach(config, assets, facts, knowledge, numbers);
            ItemPage.Attach(config, assets, facts, knowledge, looks, itemText, tooltip);
            DrawTab(WikiTab.Enemies);
        }

        public WikiListView ListOf(WikiTab tab)
        {
            return tab == WikiTab.Items ? Items : Enemies;
        }

        /// <summary>Nothing of the last opening: no search, no filter, nothing chosen, the lists and the page at their top.</summary>
        public void Forget()
        {
            ShowAllClicked = null;
            TabClicked = null;
            _filter.Forget();
            Enemies.Forget();
            Items.Forget();
            Details.Forget();
            HideDetails();
        }

        public void DrawShowAll(bool isOffered, bool isOn)
        {
            SetActive(ShowAll.gameObject, isOffered);
            if (isOn != ShowAll.IsOn)
            {
                ShowAll.Set(isOn);
            }
        }

        /// <summary>The tab's own parts in place of the other's; its page is drawn after.</summary>
        public void DrawTab(WikiTab tab)
        {
            if (tab == _tab)
            {
                return;
            }

            _tab = tab;
            bool isItems = tab == WikiTab.Items;
            _tabs.Choose(Array.IndexOf(_order, tab));
            Enemies.gameObject.SetActive(!isItems);
            Items.gameObject.SetActive(isItems);
            EnemyPage.gameObject.SetActive(!isItems);
            ItemPage.gameObject.SetActive(isItems);
            float drop = isItems ? ItemsDrop : 0f;
            var details = (RectTransform)Details.transform;
            // Its bottom stays.
            details.offsetMax = new Vector2(details.offsetMax.x, _detailsTop - drop);
            Nothing.rectTransform.anchoredPosition = new Vector2(Nothing.rectTransform.anchoredPosition.x, _nothingTop - drop);
            Nothing.SetText(isItems ? NoItems : NoEnemies);
            HideDetails();
        }

        public void DrawFilter(ItemCategory chosen)
        {
            _filter.Draw(chosen);
        }

        /// <summary>The page of the tab's chosen entry, another one from its top; for none, whether any could be chosen.</summary>
        /// <param name="openVersion">Another one when something else may be open than before.</param>
        public void DrawPage(ContentId entry, uint openVersion, bool isAnyOpen)
        {
            SetActive(Nothing.gameObject, entry.IsNone && !isAnyOpen);
            if (entry.IsNone)
            {
                HideDetails();
                return;
            }

            bool isAnother = entry != _entry;
            if (isAnother)
            {
                Details.Scroll.Rewind();
            }

            if (isAnother || openVersion != _openVersion)
            {
                _entry = entry;
                _openVersion = openVersion;
                // Before the texts are measured.
                SetActive(Details.gameObject, true);
                Page.Show(entry);
            }

            Page.Refresh();
        }

        private void HideDetails()
        {
            _entry = default;
            SetActive(Details.gameObject, false);
        }

        private void SetActive(GameObject part, bool isActive)
        {
            if (isActive != part.activeSelf)
            {
                part.SetActive(isActive);
            }
        }
    }
}
