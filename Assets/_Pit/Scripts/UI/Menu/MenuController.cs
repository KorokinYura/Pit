using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.UI.Common;
using Pit.UI.Settings;
using UnityEngine;

namespace Pit.UI.Menu
{
    /// <summary>
    /// The main menu: Continue loads the slot played last; New game shows the slots, where a free one starts at once, a taken
    /// one asks first, and a save can be continued too; Settings shows the game's own settings window, Credits the works of others with their links. Once a game loads or
    /// the application closes, nothing more is pressed. What has just appeared takes no clicks for a moment
    /// (<see cref="UiConfig.MenuClickDelaySeconds"/>), or the second click of a double click would land on it.
    /// </summary>
    public sealed class MenuController
    {
        private readonly MenuView _view;
        private readonly SettingsView _settingsView;
        private readonly SettingsEdits _settings;
        private readonly ConfirmDialog _confirm;
        private readonly ISaveSlots _slots;
        private readonly IGameFlow _flow;
        private readonly IAppQuit _quit;
        private readonly ContentAssetIndex _assets;
        private readonly CreditsAsset _credits;
        private readonly ILinkOpener _links;
        private readonly CanvasGroup _clicks;
        private readonly UiConfig _config;
        private IReadOnlyList<SlotSummary> _summaries = Array.Empty<SlotSummary>();
        private SlotSummary? _newest;
        private bool _isLeaving;
        // What the last frame showed, and until when it takes no clicks.
        private (MenuPage Page, bool IsAsking)? _shown;
        private float _heldUntil;

        /// <param name="clicks">Over the whole menu, its windows and the question.</param>
        public MenuController(MenuView view, SettingsView settingsView, SettingsEdits settings, ConfirmDialog confirm, ISaveSlots slots, IGameFlow flow, IAppQuit quit, ContentAssetIndex assets, CreditsAsset credits, ILinkOpener links, CanvasGroup clicks, UiConfig config)
        {
            _view = view;
            _settingsView = settingsView;
            _settings = settings;
            _confirm = confirm;
            _slots = slots;
            _flow = flow;
            _quit = quit;
            _assets = assets;
            _credits = credits;
            _links = links;
            _clicks = clicks;
            _config = config;
        }

        public MenuPage Page { get; private set; }

        /// <summary>Once, when the menu's scene starts: reads the slots and shows the first page.</summary>
        public void Open()
        {
            _summaries = _slots.ReadAll();
            _newest = _slots.Newest(_summaries);
            _view.DrawContinue(_newest != null);
            _view.Continue.onClick.AddListener(ContinueNewest);
            _view.NewGame.onClick.AddListener(() => Show(MenuPage.Slots));
            _view.Settings.onClick.AddListener(() => Show(MenuPage.Settings));
            _view.CreditsButton.onClick.AddListener(ShowCredits);
            _view.Credits.Back.onClick.AddListener(() => Show(MenuPage.Main));
            _view.Exit.onClick.AddListener(Exit);
            _view.Back.onClick.AddListener(() => Show(MenuPage.Main));
            _view.DrawSlots(_summaries, _assets, slot => Leave(() => _flow.Continue(slot.Slot)), StartNew);
            _settingsView.Frame.SetClose(() => Show(MenuPage.Main));
            Show(MenuPage.Main);
        }

        /// <summary>Esc: closes the question, else the page over the first one; false when there is nothing to close.</summary>
        public bool TryGoBack()
        {
            if (_confirm.TryCancel())
            {
                return true;
            }

            if (Page == MenuPage.Main || _isLeaving)
            {
                return false;
            }

            Show(MenuPage.Main);
            return true;
        }

        /// <summary>Every frame, after its clicks.</summary>
        /// <param name="now">Unscaled time.</param>
        public void Refresh(float now)
        {
            if (Page == MenuPage.Settings)
            {
                _settings.Refresh();
            }

            _confirm.Sync();
            HoldClicks(now);
        }

        /// <summary>The question's closing counts too: under it are the slots' buttons.</summary>
        private void HoldClicks(float now)
        {
            var shown = (Page, _confirm.IsOpen);
            if (_shown != shown)
            {
                _shown = shown;
                _heldUntil = now + _config.MenuClickDelaySeconds;
            }

            _clicks.blocksRaycasts = now >= _heldUntil;
        }

        private void Show(MenuPage page)
        {
            if (_isLeaving)
            {
                return;
            }

            Page = page;
            _view.Show(page);
            _settingsView.gameObject.SetActive(page == MenuPage.Settings);
        }

        private void ShowCredits()
        {
            Show(MenuPage.Credits);
            if (Page == MenuPage.Credits)
            {
                _view.DrawCredits(_credits.Rows, OpenLink);
            }
        }

        /// <summary>Only a web page: the system would run a file or another program for any other address.</summary>
        private void OpenLink(string address)
        {
            if (Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            {
                _links.Open(uri);
            }
            else
            {
                Debug.LogWarning($"Credits: '{address}' is no https address; it was not opened.");
            }
        }

        private void ContinueNewest()
        {
            if (_newest != null)
            {
                Leave(() => _flow.Continue(_newest.Slot));
            }
        }

        private void StartNew(SlotSummary slot)
        {
            if (_isLeaving)
            {
                return;
            }

            if (slot.State == SlotState.Free)
            {
                Leave(() => _flow.StartNew(slot.Slot));
                return;
            }

            string old = slot.State == SlotState.Saved ? "Its saved game is replaced." : "Its broken save is kept aside.";
            _confirm.Ask(_view, "New game", $"Start a new game in slot {slot.Slot}?\n{old}", () => Leave(() => _flow.StartNew(slot.Slot)));
        }

        private void Exit()
        {
            Leave(() =>
            {
                _quit.Quit();
                return true;
            });
        }

        /// <param name="leave">Whether it started.</param>
        private void Leave(Func<bool> leave)
        {
            if (_isLeaving)
            {
                return;
            }

            _isLeaving = leave();
            if (_isLeaving)
            {
                _view.TurnOff();
            }
        }
    }
}
