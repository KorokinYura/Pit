using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Menu
{
    /// <summary>The main menu, on its prefab (manifest menu): its first page with the buttons, the page of the save slots and the credits. It decides nothing.</summary>
    public sealed class MenuView : MonoBehaviour
    {
        [Tooltip("Over the whole screen, under everything.")]
        public Image Background = null!;
        [Tooltip("The game's name, over the first page.")]
        public TMP_Text Title = null!;
        [Tooltip("The first page: the buttons.")]
        public RectTransform Main = null!;
        public TMP_Text MainTitle = null!;
        [Tooltip("Off while no slot has a save.")]
        public TextButton Continue = null!;
        public HoverTip ContinueTip = null!;
        public TextButton NewGame = null!;
        public TextButton Settings = null!;
        public TextButton CreditsButton = null!;
        public TextButton Exit = null!;
        [Tooltip("The save slots' page.")]
        public RectTransform Slots = null!;
        public TMP_Text SlotsTitle = null!;
        [Tooltip("An inactive row; the list makes one per slot from it, RowPitch apart.")]
        public SlotRowView RowTemplate = null!;
        [Tooltip("From one row to the next, down.")]
        public float RowPitch;
        public TextButton Back = null!;
        [Tooltip("The page of the works of others.")]
        public CreditsView Credits = null!;

        private readonly List<SlotRowView> _rows = new List<SlotRowView>();
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;

        /// <summary>A row per slot, the first first; after <see cref="DrawSlots"/>.</summary>
        public IReadOnlyList<SlotRowView> Rows => _rows;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _config = config;
            _tooltip = tooltip;
            Background.color = config.MenuBackgroundColor;
            Title.color = config.TitleColor;
            MainTitle.color = config.TitleColor;
            SlotsTitle.color = config.TitleColor;
            RowTemplate.gameObject.SetActive(false);
            foreach (var button in new[] { Continue, NewGame, Settings, CreditsButton, Exit, Back })
            {
                button.Attach(config);
            }

            Credits.Attach(config);
            ContinueTip.Attach(tooltip, "", "");
        }

        /// <summary>Usable, or off with the reason in its tooltip.</summary>
        public void DrawContinue(bool isUsable)
        {
            Continue.interactable = isUsable;
            ContinueTip.Say(isUsable ? "" : "No saved game to continue.", "");
        }

        /// <summary>Every button, while a game loads or the application closes.</summary>
        public void TurnOff()
        {
            foreach (var button in GetComponentsInChildren<TextButton>(true))
            {
                button.interactable = false;
            }
        }

        /// <summary>Once, after <see cref="Attach"/>: a row per slot.</summary>
        public void DrawSlots(IReadOnlyList<SlotSummary> slots, ContentAssetIndex assets, Action<SlotSummary> continued, Action<SlotSummary> started)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var row = Instantiate(RowTemplate, RowTemplate.transform.parent, false);
                row.name = $"Slot{slots[i].Slot}";
                ((RectTransform)row.transform).anchoredPosition += new Vector2(0f, -i * RowPitch);
                row.Draw(slots[i], assets, _config, _tooltip, continued, started);
                row.gameObject.SetActive(true);
                _rows.Add(row);
            }
        }

        /// <summary>From the top, while their page is shown; the rows are made the first time.</summary>
        /// <param name="opened">Gets the address of a clicked link.</param>
        public void DrawCredits(IReadOnlyList<CreditEntry> credits, Action<string> opened)
        {
            if (Credits.Rows.Count == 0)
            {
                Credits.Draw(credits, _config, _tooltip, opened);
            }

            Credits.List.Rewind();
        }

        /// <summary>The settings are a window of their own over the empty background.</summary>
        public void Show(MenuPage page)
        {
            Title.gameObject.SetActive(page == MenuPage.Main);
            Main.gameObject.SetActive(page == MenuPage.Main);
            Slots.gameObject.SetActive(page == MenuPage.Slots);
            Credits.gameObject.SetActive(page == MenuPage.Credits);
        }
    }
}
