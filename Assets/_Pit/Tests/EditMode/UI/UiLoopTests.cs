using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Settings;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Utils;

namespace Pit.Tests.UI
{
    /// <summary>The UI loop's Esc and the settings window among the others (decision 60).</summary>
    public sealed class UiLoopTests
    {
        private GroupsWindowStage _stage = null!;

        private GroupPanelStage Panel => _stage.Panel;

        private WindowStack Windows => Panel.Windows;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupsWindowStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>Esc opens the settings only when nothing else takes it: the drag, the question, the card, a name field and every window go first.</summary>
        [Test]
        public void Esc_NothingOpen_OpensSettings_AfterCardFieldQuestionDrag()
        {
            using var input = new EditModeInput();
            using var bar = new BottomBarStage();
            var loop = _stage.CreateLoop(bar);
            var parts = Panel.Parts;
            Panel.Controls.Start();
            _stage.OpenSettings(Panel.CreateGroup(1));
            var field = _stage.View.Settings.Name.Field;
            input.Focus(field);
            parts.Card.Open(new TestCardSlot(_stage.View) { Item = new ShownItem(new ContentId("iron_sword")) });
            parts.Confirm.Ask(_stage.View, "Title", "Question?", () => Assert.Fail("not asked"));
            parts.Drag.Start(new TestDragSource(), _stage.View.gameObject, default, "name");
            (bool, bool, bool, bool, bool, bool) State() => (parts.Drag.IsOn, parts.Confirm.IsOpen, parts.Card.IsOpen, field.isFocused, Windows.IsOpen(WindowId.Groups), Windows.IsOpen(WindowId.Settings));

            var expected = new[]
            {
                (false, true, true, true, true, false), (false, false, true, true, true, false), (false, false, true, false, true, false),
                (false, false, false, false, true, false), (false, false, false, false, false, false), (false, false, false, false, false, true),
            };
            for (int press = 0; press < expected.Length; press++)
            {
                input.Press(Key.Escape);
                loop.LateTick();
                input.Release();
                Assert.That(State(), Is.EqualTo(expected[press]), $"after {press + 1}");
                Panel.Controls.Tick();
            }
        }

        /// <summary>Decision 68: with the save message open, Esc answers it first; the drag, the question, the field, the card and the window wait for the next presses.</summary>
        [Test]
        public void Esc_MessageOpen_AnsweredBeforeDragQuestionFieldCardWindow()
        {
            using var input = new EditModeInput();
            using var bar = new BottomBarStage();
            var loop = _stage.CreateLoop(bar);
            var parts = Panel.Parts;
            Panel.Controls.Start();
            _stage.OpenSettings(Panel.CreateGroup(1));
            var field = _stage.View.Settings.Name.Field;
            input.Focus(field);
            parts.Card.Open(new TestCardSlot(_stage.View) { Item = new ShownItem(new ContentId("iron_sword")) });
            parts.Confirm.Ask(_stage.View, "Title", "Question?", () => Assert.Fail("not asked"));
            parts.Drag.Start(new TestDragSource(), _stage.View.gameObject, default, "name");
            parts.Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, "saves"));

            input.Press(Key.Escape);
            loop.LateTick();
            input.Release();
            Assert.That(
                (parts.Message.IsOpen, parts.Drag.IsOn, parts.Confirm.IsOpen, parts.Card.IsOpen, field.isFocused, Windows.IsOpen(WindowId.Groups)),
                Is.EqualTo((false, true, true, true, true, true)));
            Panel.Controls.Tick();
            input.Press(Key.Escape);
            loop.LateTick();
            Assert.That((parts.Drag.IsOn, parts.Confirm.IsOpen), Is.EqualTo((false, true)), "then the drag, as without the message");
        }

        /// <summary>The loop's frame drives the counter in the corner, which follows its setting.</summary>
        [Test]
        public void Frame_ShowsAndHidesTheStatistics_AsTheSettingSays()
        {
            using var bar = new BottomBarStage();
            var loop = _stage.CreateLoop(bar);
            loop.LateTick();
            Assert.That(Panel.Statistics.gameObject.activeSelf, Is.False, "off at first");

            Panel.Settings.Statistics = Pit.Presentation.Settings.StatisticsDisplay.Fps;
            loop.LateTick();
            Assert.That(Panel.Statistics.gameObject.activeSelf, Is.True);

            Panel.Settings.Statistics = Pit.Presentation.Settings.StatisticsDisplay.Off;
            loop.LateTick();
            Assert.That(Panel.Statistics.gameObject.activeSelf, Is.False);
        }

        /// <summary>The settings window is closed by Esc as any window, in focus order; once nothing is open Esc opens it again.</summary>
        [Test]
        public void Esc_SettingsOpen_ClosesItInFocusOrder()
        {
            using var input = new EditModeInput();
            using var bar = new BottomBarStage();
            var loop = _stage.CreateLoop(bar);
            Panel.Controls.Start();
            _stage.Open();
            Windows.Open(WindowId.Settings);
            Windows.Open(WindowId.Quests);
            Windows.Open(WindowId.Settings);
            (bool, bool, bool) State() => (Windows.IsOpen(WindowId.Groups), Windows.IsOpen(WindowId.Quests), Windows.IsOpen(WindowId.Settings));

            foreach (var expected in new[] { (true, true, false), (true, false, false), (false, false, false), (false, false, true), (false, false, false) })
            {
                input.Press(Key.Escape);
                loop.LateTick();
                input.Release();
                Assert.That(State(), Is.EqualTo(expected));
                Panel.Controls.Tick();
            }
        }

        /// <summary>A free window: it opens beside a building's window and closes none, and a building's window opened after it closes it not; it opens in the middle of the screen.</summary>
        [Test]
        public void Settings_StandsBesideBuildingWindow_ClosesNothing()
        {
            var opener = new BuildingWindows(Windows, Panel.Assets);
            Panel.Refresh();
            opener.Open(BuildingKind.Shop);
            Windows.Open(WindowId.Settings);
            Panel.Refresh();
            Assert.That((Windows.IsOpen(WindowId.Shop), Windows.IsOpen(WindowId.Settings)), Is.EqualTo((true, true)), "it closed nothing");
            Assert.That(Windows.IsOpen(WindowId.Groups), Is.False);

            opener.Open(BuildingKind.Storehouse);
            Panel.Refresh();
            Assert.That((Windows.IsOpen(WindowId.Shop), Windows.IsOpen(WindowId.Stash), Windows.IsOpen(WindowId.Settings)), Is.EqualTo((false, true, true)), "a global window closes the global one only");

            var view = Panel.Ui.Canvas.GetComponentsInChildren<SettingsView>().Single();
            var window = view.Frame.Rect;
            var canvas = (RectTransform)Panel.Ui.Canvas.transform;
            var center = canvas.InverseTransformPoint(window.TransformPoint(window.rect.center));
            // The offset against zero: the comparer's error is relative to the larger value, at least 1, so near zero it is half a unit.
            Assert.That(new Vector2(center.x, center.y) - canvas.rect.center, Is.EqualTo(Vector2.zero).Using(new Vector2EqualityComparer(0.5f)), "in the middle of the screen");
            Assert.That(Windows.IsOpen(WindowId.Settings, Entity.Null), Is.True);
        }
    }
}
