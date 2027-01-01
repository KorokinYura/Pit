using System;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The wiki window's content, on its prefab (manifest wiki): the tabs, "Show all" over the body's right end in the builds that
    /// have it, the tab's search and list at the left and the chosen entry's page at the right. It writes only what changed, tells
    /// <see cref="WikiController"/> what the player did, and decides nothing.
    /// </summary>
    public sealed class WikiView : MonoBehaviour, IViewReset
    {
        private const string Title = "Wiki";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("No navigation.")]
        public ChoiceButton[] Tabs = Array.Empty<ChoiceButton>();
        public TMP_Text[] TabLabels = Array.Empty<TMP_Text>();
        [Tooltip("Inactive: only the dev tools' builds show it.")]
        public CheckBox ShowAll = null!;
        public TMP_Text ShowAllLabel = null!;
        public WikiListView Enemies = null!;
        [Tooltip("The chosen entry's page.")]
        public WikiColumn Details = null!;
        public EnemyPage EnemyPage = null!;
        [Tooltip("In the page's place while nothing is chosen: why there is nothing to choose.")]
        public TMP_Text Nothing = null!;

        // What the details show, as drawn; none for nothing.
        private ContentId _enemy;
        private uint _openVersion;

        public Action? ShowAllClicked { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, WikiFacts facts, WikiKnowledge knowledge, EnemyNumbersReader numbers, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
            new TabStrip(Tabs, TabLabels, config).Choose(0);
            ShowAll.onClick.AddListener(() => ShowAllClicked?.Invoke());
            ShowAll.Set(false);
            ShowAll.gameObject.SetActive(false);
            ShowAllLabel.color = config.HotkeyColor;
            Nothing.color = config.DisabledTextColor;
            Enemies.Attach(config, tooltip, config.WikiEnemyRows);
            Details.Attach(config, looks, tooltip, itemTooltip);
            EnemyPage.Attach(config, assets, facts, knowledge, numbers);
            HideDetails();
        }

        /// <summary>Nothing of the last opening: no search, nothing chosen, the list and the page at their top.</summary>
        public void Forget()
        {
            ShowAllClicked = null;
            Enemies.Forget();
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

        /// <summary>The chosen enemy's page, another one from its top; for none, whether any could be chosen.</summary>
        /// <param name="openVersion">Another one when the page may say something else than its kills.</param>
        public void DrawEnemy(ContentId enemy, int kills, uint openVersion, bool isAnyOpen)
        {
            SetActive(Nothing.gameObject, enemy.IsNone && !isAnyOpen);
            if (enemy.IsNone)
            {
                HideDetails();
                return;
            }

            bool isAnother = enemy != _enemy;
            if (isAnother)
            {
                Details.Scroll.Rewind();
            }

            if (isAnother || openVersion != _openVersion)
            {
                _enemy = enemy;
                _openVersion = openVersion;
                // Before the texts are measured.
                SetActive(Details.gameObject, true);
                EnemyPage.Show(enemy);
            }

            EnemyPage.DrawKills(kills);
        }

        private void HideDetails()
        {
            _enemy = default;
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
