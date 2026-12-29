using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Menu;
using Pit.UI.Settings;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Menu
{
    /// <summary>What the player does in the shipped main menu and what it asks for: a flow that loads nothing and slots of the test's own.</summary>
    public sealed class MenuControllerTests
    {
        private readonly DateTime _date = new DateTime(2026, 12, 28, 17, 5, 0, DateTimeKind.Local).ToUniversalTime();
        private readonly List<SlotSummary> _slots = new List<SlotSummary>();
        private UiStage _ui = null!;
        private Controls _controls = null!;
        private ConfirmDialog _confirm = null!;
        private MenuView _view = null!;
        private SettingsView _settingsView = null!;
        private GameSettings _settings = null!;
        private RecordingSettingsStore _store = null!;
        private RecordingGameFlow _flow = null!;
        private CountingQuit _quit = null!;
        private RecordingLinkOpener _links = null!;
        private CreditsAsset _credits = null!;
        private MenuController _menu = null!;
        private CanvasGroup _clicks = null!;
        private Tooltip _tooltip = null!;
        private ContentAssetIndex _assets = null!;

        [SetUp]
        public void SetUp()
        {
            _ui = new UiStage();
            try
            {
                _clicks = _ui.Canvas.gameObject.AddComponent<CanvasGroup>();
                _controls = new Controls();
                _settings = TestSettings.Make();
                _store = new RecordingSettingsStore();
                _flow = new RecordingGameFlow();
                _quit = new CountingQuit();
                _links = new RecordingLinkOpener();
                _credits = ScriptableObject.CreateInstance<CreditsAsset>();
                _credits.Rows.Add(Credit("Font"));
                _assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
                _slots.Clear();
                for (int slot = 1; slot <= 5; slot++)
                {
                    _slots.Add(new SlotSummary(slot, SlotState.Free));
                }
            }
            catch
            {
                // NUnit skips the tear-down when the set-up throws: the stage would leak its world and scene.
                _ui.Dispose();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_credits);
            _controls.Dispose();
            _ui.Dispose();
        }

        [Test]
        public void NoSave_ContinueOff()
        {
            Open();

            Assert.That((_menu.Page, _view.Main.gameObject.activeSelf, _view.Slots.gameObject.activeSelf, _settingsView.gameObject.activeSelf), Is.EqualTo((MenuPage.Main, true, false, false)));
            Assert.That(_view.Continue.interactable, Is.False);
            Assert.That(new[] { _view.NewGame, _view.Settings, _view.CreditsButton, _view.Exit }.Select(button => button.interactable), Is.All.True);
            _view.Continue.onClick.Invoke();
            Assert.That(_flow.Continued, Is.Empty);
            Hover(_view.Continue.gameObject);
            Assert.That((_tooltip.gameObject.activeSelf, _tooltip.Name.text), Is.EqualTo((true, "No saved game to continue.")), "why it is off");
        }

        [Test]
        public void Continue_On_HasNoTip()
        {
            Save(1, _date);
            Open();

            Hover(_view.Continue.gameObject);

            Assert.That(_tooltip.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Continue_LoadsTheNewestSlot_OnceForADoubleClick()
        {
            Save(1, _date);
            Save(4, _date.AddDays(1));
            Open();

            _view.Continue.onClick.Invoke();
            _view.Continue.onClick.Invoke();
            _view.NewGame.onClick.Invoke();

            Assert.That(_flow.Continued, Is.EqualTo(new[] { 4 }));
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Main), "nothing else is pressed while the game loads");
            Assert.That(_view.GetComponentsInChildren<TextButton>(true).Select(button => button.interactable), Is.All.False, "and every button looks so");
        }

        /// <summary>Asked while the scenes still change, the flow starts nothing: the menu stays usable.</summary>
        [Test]
        public void FlowDoesNotStart_TheMenuStaysUsable()
        {
            Save(1, _date);
            Open();
            _flow.IsBusy = true;
            _view.Continue.onClick.Invoke();
            Assert.That(_view.Continue.interactable, Is.True);

            _flow.IsBusy = false;
            _view.Continue.onClick.Invoke();

            Assert.That(_flow.Continued, Is.EqualTo(new[] { 1 }));
        }

        /// <summary>The second click of a double click must not land on what the first one brought under the pointer.</summary>
        [Test]
        public void WhatJustAppeared_TakesNoClicks_ForAMoment()
        {
            Save(1, _date);
            float delay = _ui.Config.MenuClickDelaySeconds;
            Assert.That(delay, Is.GreaterThan(0f));
            Open();
            _menu.Refresh(0f);
            _menu.Refresh(delay);
            Assert.That(_clicks.blocksRaycasts, Is.True, "precondition: usable");

            _view.Settings.onClick.Invoke();
            AssertBlockedFrom(10f, delay, "the settings");
            _settingsView.Frame.CloseButton.onClick.Invoke();
            AssertBlockedFrom(20f, delay, "back on the first page");
            _view.CreditsButton.onClick.Invoke();
            AssertBlockedFrom(24f, delay, "the credits");
            _view.Credits.Back.onClick.Invoke();
            AssertBlockedFrom(27f, delay, "back from the credits");
            _view.NewGame.onClick.Invoke();
            AssertBlockedFrom(30f, delay, "the slots");
            _view.Rows[0].NewGame.onClick.Invoke();
            AssertBlockedFrom(40f, delay, "the question");
            _confirm.Outside.Clicked!();
            AssertBlockedFrom(50f, delay, "the slots under the closed question");
        }

        [Test]
        public void WhatJustAppeared_EscStillWorks()
        {
            Save(1, _date);
            Open();
            _view.NewGame.onClick.Invoke();
            _view.Rows[0].NewGame.onClick.Invoke();
            _menu.Refresh(1f);
            Assert.That(_clicks.blocksRaycasts, Is.False, "precondition");

            Assert.That((_menu.TryGoBack(), _confirm.IsOpen), Is.EqualTo((true, false)));
            _menu.Refresh(1f);
            Assert.That((_menu.TryGoBack(), _menu.Page), Is.EqualTo((true, MenuPage.Main)));
        }

        [Test]
        public void NewGame_ShowsTheFiveSlots()
        {
            _slots[1] = new SlotSummary(2, SlotState.Saved, "Bran <b>", new ContentId("warrior"), 3, _date);
            _slots[2] = new SlotSummary(3, SlotState.Unreadable);
            Open();

            _view.NewGame.onClick.Invoke();

            Assert.That((_menu.Page, _view.Main.gameObject.activeSelf, _view.Slots.gameObject.activeSelf), Is.EqualTo((MenuPage.Slots, false, true)));
            Assert.That(_view.Rows.Select(row => row.Number.text), Is.EqualTo(new[] { "1", "2", "3", "4", "5" }));
            Assert.That(_view.Rows.Select(row => row.Name.text), Is.EqualTo(new[] { "Free slot", "Bran <b>", "The save can't be read", "Free slot", "Free slot" }));
            var saved = _view.Rows[1];
            Assert.That((saved.Details.text, saved.Date.text, saved.Name.richText), Is.EqualTo(("Warrior, level 3", "28 Dec 2026, 17:05", false)));
            Assert.That(_view.Rows.Select(row => row.Continue.gameObject.activeSelf), Is.EqualTo(new[] { false, true, false, false, false }));
            Assert.That(_view.Rows.Select(row => row.NewGame.interactable), Is.All.True);
            Assert.That(_view.Rows.Select(row => row.Name.rectTransform.anchoredPosition.y == row.Number.rectTransform.anchoredPosition.y), Is.EqualTo(new[] { true, false, true, true, true }), "a line alone in the row's middle");
        }

        [Test]
        public void FreeSlot_StartsAtOnce_ASavedOneContinuesFromTheList()
        {
            Save(2, _date);
            Save(5, _date.AddDays(1));
            Open();
            _view.NewGame.onClick.Invoke();
            _view.Rows[2].NewGame.onClick.Invoke();
            _view.Rows[2].NewGame.onClick.Invoke();
            Assert.That(_flow.Started, Is.EqualTo(new[] { 3 }), "a double click starts one");
            Assert.That(_confirm.IsOpen, Is.False);

            Open();
            _view.NewGame.onClick.Invoke();
            _view.Rows[1].Continue.onClick.Invoke();
            Assert.That(_flow.Continued, Is.EqualTo(new[] { 2 }), "the row's own slot, not the newest");
        }

        [Test]
        public void TakenSlot_AsksFirst([Values(SlotState.Saved, SlotState.Unreadable)] SlotState state)
        {
            _slots[1] = new SlotSummary(2, state, "Bran", new ContentId("warrior"), 3, _date);
            Open();
            _view.NewGame.onClick.Invoke();

            _view.Rows[1].NewGame.onClick.Invoke();
            Assert.That((_confirm.IsOpen, _flow.Started.Count), Is.EqualTo((true, 0)));
            Assert.That(_confirm.Question.text, Does.Contain("slot 2"));
            _confirm.Question.ForceMeshUpdate();
            Assert.That(_confirm.Question.textInfo.lineCount, Is.EqualTo(2), "the question, then what becomes of the old save");
            Assert.That(_confirm.Question.text, Does.Contain("?\n"));
            _confirm.NoButton.onClick.Invoke();
            Assert.That((_flow.Started.Count, _menu.Page), Is.EqualTo((0, MenuPage.Slots)), "No");

            _view.Rows[1].NewGame.onClick.Invoke();
            _confirm.YesButton.onClick.Invoke();
            Assert.That(_flow.Started, Is.EqualTo(new[] { 2 }), "Yes");
        }

        [Test]
        public void Esc_ClosesTheQuestion_ThenThePage_ThenNothing()
        {
            Save(1, _date);
            Open();
            _view.NewGame.onClick.Invoke();
            _view.Rows[0].NewGame.onClick.Invoke();

            Assert.That((_menu.TryGoBack(), _confirm.IsOpen, _menu.Page), Is.EqualTo((true, false, MenuPage.Slots)));
            Assert.That((_menu.TryGoBack(), _menu.Page), Is.EqualTo((true, MenuPage.Main)));
            Assert.That((_menu.TryGoBack(), _menu.Page), Is.EqualTo((false, MenuPage.Main)));

            _view.NewGame.onClick.Invoke();
            _view.Back.onClick.Invoke();
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Main), "Back");
        }

        /// <summary>The game's own settings window, its changes saved at once, without the ways out of a game.</summary>
        [Test]
        public void Settings_TheSameWindow_WithoutTheExits()
        {
            Open();
            _view.Settings.onClick.Invoke();
            _menu.Refresh(0f);

            Assert.That((_menu.Page, _settingsView.gameObject.activeSelf, _view.Main.gameObject.activeSelf), Is.EqualTo((MenuPage.Settings, true, false)));
            Assert.That((_settingsView.Quit.gameObject.activeSelf, _settingsView.Leave.gameObject.activeSelf, _settingsView.Reset.gameObject.activeSelf), Is.EqualTo((false, false, true)));
            var damage = _settingsView.LinesOf(0).First(line => line.Line.Label == "Damage numbers");
            damage.Switch!.onClick.Invoke();
            _menu.Refresh(0f);
            Assert.That((_settings.ShowDamageNumbers, _store.Saved.Count, damage.Switch.IsOn), Is.EqualTo((false, 1, false)));

            _settingsView.Frame.CloseButton.onClick.Invoke();
            Assert.That((_menu.Page, _settingsView.gameObject.activeSelf), Is.EqualTo((MenuPage.Main, false)));
        }

        [Test]
        public void Credits_ShowTheirRows_BackAndEscReturn()
        {
            _credits.Rows.Add(Credit("Song <b>"));
            _credits.Rows[1].Changes = "Cut to a loop <i>";
            Open();
            Assert.That(_view.Credits.gameObject.activeSelf, Is.False);

            _view.CreditsButton.onClick.Invoke();

            Assert.That((_menu.Page, _view.Credits.gameObject.activeSelf, _view.Main.gameObject.activeSelf), Is.EqualTo((MenuPage.Credits, true, false)));
            var rows = _view.Credits.Rows;
            Assert.That(rows.Select(row => row.Title.text), Is.EqualTo(new[] { "Font", "Song <b>" }), "in the asset's order");
            Assert.That((rows[1].Author.text, rows[1].License.Label.text, rows[1].Changes.text), Is.EqualTo(("by Someone", "CC BY 4.0", "Changes: Cut to a loop <i>")));
            Assert.That(rows[1].GetComponentsInChildren<TMP_Text>(true).Select(text => text.richText), Is.All.False, "content is no markup");

            _view.Credits.Back.onClick.Invoke();
            Assert.That((_menu.Page, _view.Credits.gameObject.activeSelf), Is.EqualTo((MenuPage.Main, false)), "Back");
            _view.CreditsButton.onClick.Invoke();
            Assert.That(_view.Credits.Rows, Has.Count.EqualTo(2), "drawn once");
            Assert.That((_menu.TryGoBack(), _menu.Page), Is.EqualTo((true, MenuPage.Main)), "Esc");
        }

        [Test]
        public void CreditLinks_OpenTheirAddresses_SaidInTheTooltip()
        {
            Open();
            _view.CreditsButton.onClick.Invoke();
            var row = _view.Credits.Rows[0];

            row.License.onClick.Invoke();
            row.Source.onClick.Invoke();

            Assert.That(_links.Opened, Is.EqualTo(new[] { "https://example.org/license", "https://example.org/font" }));
            Hover(row.Source.gameObject);
            Assert.That((_tooltip.gameObject.activeSelf, _tooltip.Name.text), Is.EqualTo((true, "https://example.org/font")));
        }

        [TestCase("http://example.org/")]
        [TestCase("file:///C:/Windows/notepad.exe")]
        [TestCase("javascript:alert(1)")]
        [TestCase("example.org")]
        [TestCase("")]
        public void CreditLink_NotHttps_OpensNothing(string address)
        {
            _credits.Rows[0].LicenseUrl = address;
            _credits.Rows[0].SourceUrl = address;
            Open();
            _view.CreditsButton.onClick.Invoke();

            _view.Credits.Rows[0].License.onClick.Invoke();
            _view.Credits.Rows[0].Source.onClick.Invoke();

            Assert.That(_links.Opened, Is.Empty);
        }

        [Test]
        public void CreditWithoutChanges_IsLower_TheNextRightUnderIt()
        {
            _credits.Rows.Add(Credit("Changed"));
            _credits.Rows[1].Changes = "Shorter.";
            _credits.Rows.Add(Credit("Last"));
            Open();
            _view.CreditsButton.onClick.Invoke();

            var rows = _view.Credits.Rows;
            Assert.That(rows.Select(row => row.Changes.gameObject.activeSelf), Is.EqualTo(new[] { false, true, false }));
            Assert.That(HeightOf(rows[0]), Is.EqualTo(((RectTransform)_view.Credits.RowTemplate.transform).rect.height));
            Assert.That(HeightOf(rows[1]), Is.GreaterThan(HeightOf(rows[0])));
            for (int i = 1; i < rows.Count; i++)
            {
                Assert.That(TopOf(rows[i]), Is.EqualTo(TopOf(rows[i - 1]) + HeightOf(rows[i - 1]) + _view.Credits.RowGap), $"row {i}");
            }
        }

        /// <summary>As many as the game may come to have, with long words in every field.</summary>
        [Test]
        public void FortyCredits_ScrollToTheLast_NothingOverflows()
        {
            ((RectTransform)_ui.Canvas.transform).sizeDelta = new Vector2(_ui.Config.ReferenceHeight * 4f / 3f, _ui.Config.ReferenceHeight);
            _credits.Rows.Clear();
            for (int i = 1; i <= 40; i++)
            {
                var credit = Credit($"Work {i}" + (i % 2 == 0 ? " with a title that is far too long to fit in its place" : ""));
                credit.Author = i % 2 == 0 ? new string('W', 60) : credit.Author;
                credit.License = i % 2 == 0 ? "Creative Commons Attribution-ShareAlike 4.0 International" : credit.License;
                credit.Changes = i % 3 == 0 ? string.Join(" ", Enumerable.Repeat("Cut, made quieter and looped.", 8)) : "";
                _credits.Rows.Add(credit);
            }

            Open();
            _view.CreditsButton.onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            var list = _view.Credits.List;
            var rows = _view.Credits.Rows;
            Assert.That(rows, Has.Count.EqualTo(40));
            Assert.That(IsInside(Bounds(list.viewport), Bounds((RectTransform)rows[0].transform)), Is.True, "opens at the top");
            foreach (var row in rows)
            {
                AssertRowWhole(row);
            }

            list.verticalNormalizedPosition = 0f;
            Canvas.ForceUpdateCanvases();
            Assert.That(IsInside(Bounds(list.viewport), Bounds((RectTransform)rows[39].transform)), Is.True, "the last one is reached");
            Assert.That(list.verticalScrollbar.gameObject.activeSelf, Is.True);
            Enter(rows[1].License.gameObject);
            Assert.That(_tooltip.Name.text, Is.EqualTo(_credits.Rows[1].LicenseUrl), "a link's own tooltip, also in a row that is cut");
            Enter(rows[1].Title.gameObject);
            Assert.That(_tooltip.Name.text, Is.EqualTo(_credits.Rows[1].Title), "a cut title whole in the tooltip");

            _view.Credits.Back.onClick.Invoke();
            _view.CreditsButton.onClick.Invoke();
            Assert.That(list.content.anchoredPosition.y, Is.Zero, "at the top again");
        }

        [Test]
        public void ShippedCredits_FitWithoutCuts()
        {
            Object.DestroyImmediate(_credits);
            _credits = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<CreditsAsset>(Content.CreditsContentTests.CreditsPath));
            Open();
            _view.CreditsButton.onClick.Invoke();
            Canvas.ForceUpdateCanvases();

            foreach (var row in _view.Credits.Rows)
            {
                AssertRowWhole(row);
                foreach (var text in new[] { row.Title, row.Author, row.License.Label })
                {
                    Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width), $"'{text.text}' is not cut");
                }
            }
        }

        [Test]
        public void Exit_ClosesTheGame_Once()
        {
            Open();

            _view.Exit.onClick.Invoke();
            _view.Exit.onClick.Invoke();

            Assert.That(_quit.Quits, Is.EqualTo(1));
        }

        /// <summary>On the lowest canvas a scale leaves (UiConfig.ReferenceHeight), with a name of the longest kind and the class with the longest name.</summary>
        [Test]
        public void EveryPage_WholeAtTheSmallestCanvas()
        {
            ((RectTransform)_ui.Canvas.transform).sizeDelta = new Vector2(_ui.Config.ReferenceHeight * 4f / 3f, _ui.Config.ReferenceHeight);
            var longest = _assets.ClassIds.OrderByDescending(id => _assets.ClassName(id).Length).First();
            string name = new string('W', _ui.Config.NameMaxLength);
            for (int slot = 1; slot <= 3; slot++)
            {
                _slots[slot - 1] = new SlotSummary(slot, SlotState.Saved, name, longest, 100, _date);
            }

            _slots[3] = new SlotSummary(4, SlotState.Unreadable);
            Open();
            AssertWhole();
            _view.CreditsButton.onClick.Invoke();
            AssertWhole();
            _view.Credits.Back.onClick.Invoke();
            _view.NewGame.onClick.Invoke();
            AssertWhole();
            var row = _view.Rows[0];
            Assert.That((row.Name.overflowMode, row.Name.isTextTruncated), Is.EqualTo((TextOverflowModes.Ellipsis, true)), "the name is cut with an ellipsis");
            Assert.That(row.Details.preferredWidth, Is.LessThanOrEqualTo(row.Details.rectTransform.rect.width), "the class and the level are whole");
            Hover(row.gameObject);
            Assert.That((_tooltip.gameObject.activeSelf, _tooltip.Name.text), Is.EqualTo((true, name)), "the whole name in the tooltip");
        }

        [Test]
        public void SlotRow_NothingCut_NoTip()
        {
            Save(1, _date);
            Open();
            _view.NewGame.onClick.Invoke();

            Hover(_view.Rows[0].gameObject);

            Assert.That(_tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>After what was just clicked, in the frame at this time.</summary>
        private void AssertBlockedFrom(float now, float delay, string what)
        {
            _menu.Refresh(now);
            Assert.That(_clicks.blocksRaycasts, Is.False, $"{what}: just there");
            _menu.Refresh(now + delay * 0.9f);
            Assert.That(_clicks.blocksRaycasts, Is.False, $"{what}: still");
            _menu.Refresh(now + delay * 1.1f);
            Assert.That(_clicks.blocksRaycasts, Is.True, $"{what}: usable");
        }

        /// <summary>As the event system when the pointer comes from outside: what is under it, then everything around that.</summary>
        private void Enter(GameObject entered)
        {
            for (var part = entered.transform; part != null; part = part.parent)
            {
                Hover(part.gameObject);
            }
        }

        private void AssertRowWhole(CreditRowView row)
        {
            var bounds = Bounds((RectTransform)row.transform);
            foreach (var text in row.GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate();
                Assert.That(IsInside(bounds, Bounds(text.rectTransform)), Is.True, $"{row.Title.text}: {text.name} in its row");
                Assert.That(text.isTextOverflowing && text.overflowMode != TextOverflowModes.Ellipsis, Is.False, $"{row.Title.text}: {text.name}");
            }
        }

        private float TopOf(CreditRowView row)
        {
            return -((RectTransform)row.transform).anchoredPosition.y;
        }

        private float HeightOf(CreditRowView row)
        {
            return ((RectTransform)row.transform).rect.height;
        }

        private bool IsInside(Rect outer, Rect inner)
        {
            const float Rounding = 0.01f;
            return inner.xMin >= outer.xMin - Rounding && inner.xMax <= outer.xMax + Rounding && inner.yMin >= outer.yMin - Rounding && inner.yMax <= outer.yMax + Rounding;
        }

        private CreditEntry Credit(string title)
        {
            return new CreditEntry { Title = title, Author = "Someone", License = "CC BY 4.0", LicenseUrl = "https://example.org/license", SourceUrl = "https://example.org/font" };
        }

        private void Hover(GameObject hovered)
        {
            ExecuteEvents.Execute(hovered, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
        }

        private void AssertWhole()
        {
            Canvas.ForceUpdateCanvases();
            var screen = Bounds((RectTransform)_ui.Canvas.transform);
            foreach (var text in _view.GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate();
                Assert.That(text.isTextOverflowing && text.overflowMode != TextOverflowModes.Ellipsis, Is.False, $"{text.name} '{text.text}'");
                if (text.overflowMode != TextOverflowModes.Ellipsis)
                {
                    Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.01f), $"{text.name} '{text.text}'");
                }

                var bounds = Bounds(text.rectTransform);
                Assert.That(screen.Contains(bounds.min) && screen.Contains(bounds.max), Is.True, $"{text.name} on the screen");
            }
        }

        private Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private void Save(int slot, DateTime date)
        {
            _slots[slot - 1] = new SlotSummary(slot, SlotState.Saved, "Bran", new ContentId("warrior"), 3, date);
        }

        /// <summary>The menu as its installer builds it, over the slots as they are now.</summary>
        private void Open()
        {
            var canvas = _ui.Canvas.transform;
            _ui.UseShippedWindows();
            _tooltip = Object.Instantiate(_ui.Config.TooltipPrefab, canvas, false);
            _tooltip.Attach(_ui.Config);
            _confirm = Object.Instantiate(_ui.Config.ConfirmDialogPrefab, canvas, false);
            _confirm.Attach(_ui.Config, _controls, _tooltip);
            Assert.That(_ui.Config.MenuPrefab, Is.Not.Null, "the menu's prefab is shipped");
            _view = Object.Instantiate(_ui.Config.MenuPrefab, canvas, false);
            _view.Attach(_ui.Config, _tooltip);
            var catalog = new SettingsCatalog(_settings, new SettingsDefaults(TestSettings.Make()), new FakeScreen(FullScreenMode.FullScreenWindow));
            _settingsView = Object.Instantiate(_ui.Config.WindowPrefabs.Single(window => window.Id == WindowId.Settings).Prefab, canvas, false).GetComponent<SettingsView>();
            _settingsView.Attach(_ui.Config, _tooltip, catalog.Categories);
            _settingsView.HideExits();
            _menu = new MenuController(_view, _settingsView, new SettingsEdits(_settingsView, catalog, new SettingsPage(), _settings, _store), _confirm, new FixedSlots(_slots), _flow, _quit, _assets, _credits, _links, _clicks, _ui.Config);
            _menu.Open();
        }

        private sealed class FixedSlots : ISaveSlots
        {
            private readonly IReadOnlyList<SlotSummary> _summaries;

            public FixedSlots(IReadOnlyList<SlotSummary> summaries)
            {
                _summaries = summaries;
            }

            public IReadOnlyList<SlotSummary> ReadAll()
            {
                return _summaries;
            }

            public SlotSummary? Newest(IReadOnlyList<SlotSummary> slots)
            {
                return slots.Where(slot => slot.State == SlotState.Saved).OrderByDescending(slot => slot.Date).FirstOrDefault();
            }
        }
    }
}
