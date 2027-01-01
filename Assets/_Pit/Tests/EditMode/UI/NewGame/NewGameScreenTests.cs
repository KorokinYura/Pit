using System.Collections.Generic;
using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.NewGame;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.NewGame
{
    /// <summary>
    /// When a new game's creation screen is there: after the load, while the game has no character, once nothing else is to
    /// be answered first; it goes when the first character is where the player can go on. The stage's load is finished by
    /// hand, as SaveSession finishes it when it releases the held commands.
    /// </summary>
    public sealed class NewGameScreenTests
    {
        private const float FadeStep = 0.05f;

        private readonly List<Object> _copies = new List<Object>();
        private GroupPanelStage _stage = null!;
        private NewGameScreen _screen = null!;
        private float _now;

        [SetUp]
        public void SetUp()
        {
            var (catalog, content) = new TavernContent().Create(_copies);
            _stage = null!;
            try
            {
                _stage = new GroupPanelStage(hasWindows: true, catalog: catalog, content: content);
                _screen = _stage.CreateNewGame();
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        [Test]
        public void NoCharacter_OpensAfterLoad_UnderTheWindows()
        {
            Frame();
            Assert.That(_screen.IsOpen, Is.False, "the load not done yet");

            _stage.Load.Finish(true);
            Frame();

            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(_stage.Controls.HasScreen, Is.True);
            var view = _screen.View!;
            Assert.That(view.transform.parent, Is.SameAs(_stage.Ui.Canvas.transform));
            Assert.That(view.transform.GetSiblingIndex(), Is.EqualTo(_stage.Windows.Layer.GetSiblingIndex() - 1), "the settings and the tools' windows open over it");
            Assert.That(view.transform.GetSiblingIndex(), Is.GreaterThan(_stage.View.transform.GetSiblingIndex()), "over the game's own panels");
        }

        /// <summary>The background covers any screen, the frame stands in its middle on whole units.</summary>
        [Test]
        public void CoversScreen_FrameInTheMiddle_OnWholeUnits()
        {
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            _stage.Load.Finish(true);
            Frame();
            var view = _screen.View!;
            // The smallest canvas, one with odd sides, a wide one.
            foreach (var size in new[] { new Vector2(720f, 540f), new Vector2(961f, 541f), new Vector2(1280f, 540f) })
            {
                canvas.sizeDelta = size;
                Canvas.ForceUpdateCanvases();
                Frame();

                Assert.That(((RectTransform)view.transform).rect.size, Is.EqualTo(size));
                var place = view.Frame.anchoredPosition;
                Assert.That((place.x % 1f, place.y % 1f), Is.EqualTo((0f, 0f)), $"{size}");
                Assert.That((place.x, place.y), Is.EqualTo((Mathf.Floor((size.x - view.Frame.rect.width) / 2f), Mathf.Floor((size.y - view.Frame.rect.height) / 2f))), $"{size}");
                Assert.That(place.x >= 0f && place.y >= 0f, Is.True, $"{size}: the frame fits");
            }
        }

        /// <summary>A game with a character latches the check: no later frame opens the screen, even one with no character left.</summary>
        [Test]
        public void ACharacterExists_NeverOpens()
        {
            var mira = _stage.Sim.Hire("Mira", "warrior");
            _stage.Load.Finish(true);
            Frame();
            Assert.That(_screen.IsOpen, Is.False);

            // The last character is never dismissed in a game; here only to make every other check pass.
            _stage.Sim.EntityManager.DestroyEntity(mira);
            Frame();
            Assert.That(_stage.Roster.Snapshot.Value.CharacterCount, Is.Zero, "precondition: every check passes now");
            Frame();

            Assert.That(_screen.IsOpen, Is.False, "latched");
        }

        [Test]
        public void MessageOpen_WaitsThenOpens()
        {
            _stage.Load.Finish(true);
            // As the confirm dialog and the save's message hold the game's keys.
            _stage.Controls.OpenModal();
            Frame();
            Assert.That(_screen.IsOpen, Is.False, "a modal popup is open");

            _stage.Controls.CloseModal();
            Frame();
            Assert.That(_screen.IsOpen, Is.True, "then it opens");
        }

        /// <summary>A broken save is told before the new game begins, one left unread too: with no character there is nothing else to do.</summary>
        [Test]
        public void BrokenSave_MessageFirst([Values(false, true)] bool isLeftUnread)
        {
            Frame();
            var kind = isLeftUnread ? SaveNoticeKind.NotSaving : SaveNoticeKind.SetAsideNewGame;
            _stage.Parts.Notices.Post(new SaveNotice(kind, "saves", new[] { "save.json.broken" }));
            _stage.Load.Finish(!isLeftUnread);
            Frame();

            var message = _stage.Parts.Message;
            Assert.That(message.IsOpen, Is.True, "the message first");
            Frame();
            Assert.That(_screen.IsOpen, Is.False, "the screen waits while it is open");

            message.CloseButton.onClick.Invoke();
            Frame();
            Assert.That(_screen.IsOpen, Is.True, "after OK");
        }

        /// <summary>A notice that can't be shown yet (a drag is on) holds the screen too.</summary>
        [Test]
        public void PendingNotice_HoldsScreen()
        {
            _stage.Parts.Notices.Post(new SaveNotice(SaveNoticeKind.Repaired, "saves", new[] { "save.json.before-repair" }, new[] { "repaired" }));
            _stage.Load.Finish(true);
            _stage.Parts.Drag.Start(new TestDragSource(), _stage.View.gameObject, default, "name");
            Frame();
            Frame();
            Assert.That((_stage.Parts.Message.IsOpen, _screen.IsOpen), Is.EqualTo((false, false)));

            _stage.Parts.Drag.TryCancel();
            Frame();
            Assert.That((_stage.Parts.Message.IsOpen, _screen.IsOpen), Is.EqualTo((true, false)));
        }

        /// <summary>A save that failed on the way to the menu is told over the open screen.</summary>
        [Test]
        public void SaveMessage_ShowsOverOpenScreen()
        {
            _stage.Load.Finish(true);
            Frame();
            Assert.That(_screen.IsOpen, Is.True, "precondition");

            _stage.Parts.Notices.Post(new SaveNotice(SaveNoticeKind.WriteFailed, "saves", new string[0]));
            Frame();

            Assert.That(_stage.Parts.Message.IsOpen, Is.True);
            Assert.That(_stage.Parts.Message.transform.GetSiblingIndex(), Is.GreaterThan(_screen.View!.transform.GetSiblingIndex()));
            Assert.That(_screen.IsOpen, Is.True, "still there under it");
        }

        /// <summary>While the hub is closed the screen stays until the watched group stands in its location, then goes for good.</summary>
        [Test]
        public void Closes_OnceWatchedGroupIsInLocation()
        {
            _stage.Sim.CloseLocation("hub");
            _stage.Load.Finish(true);
            Frame();
            var view = _screen.View!;
            _stage.Hover(view.DieTip);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True, "precondition: a tooltip about the screen");

            var mira = _stage.Sim.Hire("Mira", "warrior");
            Frame();
            Assert.That(_stage.Roster.Snapshot.Value.CharacterCount, Is.EqualTo(1), "precondition");
            Assert.That(_screen.IsOpen, Is.True, "nobody stands anywhere yet");

            var group = _stage.Sim.CreateGroup(mira);
            _stage.Sim.SendGroup(group, "arena");
            _stage.Sim.Queue(new ObserveGroupRequest { Group = group });
            _stage.Sim.Tick();
            Frame();
            Frame();

            Assert.That(_stage.Watched.IsLocation, Is.True, "precondition: watched there");
            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(view == null, Is.True, "the view is gone");
            Assert.That(_stage.Controls.HasScreen, Is.False);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "and the tooltip about it");
        }

        /// <summary>
        /// The watch goes from the closed village to the outpost: the screen covers the village's picture until it is black, and
        /// the first place seen is the group's, coming out of the dark.
        /// </summary>
        [Test]
        public void GroupInLocation_StaysUntilTheVillagesPictureIsGone()
        {
            _stage.FieldConfig.VillageFade = new FadeTimes { OutSeconds = 0.25f, InSeconds = 0.25f };
            _stage.FieldConfig.MaxFadeStep = FadeStep;
            _stage.Sim.CloseLocation("hub");
            _stage.Load.Finish(true);
            for (int i = 0; i < 100 && (i == 0 || _stage.Fade.IsRunning); i++)
            {
                FadeFrame();
            }

            Assert.That((_screen.IsOpen, _stage.Fade.IsRunning), Is.EqualTo((true, false)), "precondition: the village lies lit under the screen");

            var group = _stage.Sim.CreateGroup(_stage.Sim.Hire("Mira", "warrior"));
            _stage.Sim.SendGroup(group, "arena");
            _stage.Sim.Queue(new ObserveGroupRequest { Group = group });
            _stage.Sim.Tick();
            FadeFrame();
            Assert.That((_stage.Watched.IsLocation, _stage.Fade.HoldsMap), Is.EqualTo((true, true)), "precondition: the village's picture is up");
            Assert.That(_screen.IsOpen, Is.True);

            for (int i = 0; i < 100 && _stage.Fade.HoldsMap; i++)
            {
                Assert.That(_screen.IsOpen, Is.True, "over the picture");
                FadeFrame();
            }

            Assert.That((_stage.Fade.HoldsMap, _screen.IsOpen), Is.EqualTo((false, false)));
            Assert.That(_stage.Fade.Darkness, Is.EqualTo(1f), "the new place comes out of the dark");
        }

        /// <summary>The windows opened while the save was loading don't stand over the screen.</summary>
        [Test]
        public void WindowsOpenedBefore_CloseWithItsOpening()
        {
            Frame();
            _stage.Windows.Open(WindowId.Settings);
            _stage.Windows.Open(WindowId.Groups);
            _stage.Load.Finish(true);
            Frame();

            Assert.That(_screen.IsOpen, Is.True);
            Assert.That((_stage.Windows.IsOpen(WindowId.Settings), _stage.Windows.IsOpen(WindowId.Groups)), Is.EqualTo((false, false)));
        }

        /// <summary>The pointer meets the background wherever the frame isn't: none of the game's panels under it is hit.</summary>
        [Test]
        public void Background_TakesThePointer_AtEveryCorner()
        {
            _stage.Load.Finish(true);
            Frame();
            Canvas.ForceUpdateCanvases();
            var background = _screen.View!.Background;
            var corners = new Vector3[4];
            ((RectTransform)_stage.Ui.Canvas.transform).GetWorldCorners(corners);
            var middle = (corners[0] + corners[2]) / 2f;

            Assert.That(background.raycastTarget, Is.True);
            foreach (var corner in corners)
            {
                var point = RectTransformUtility.WorldToScreenPoint(null, Vector3.Lerp(corner, middle, 0.01f));
                Assert.That(RectTransformUtility.RectangleContainsScreenPoint(background.rectTransform, point, null) && background.Raycast(point, null), Is.True, $"{corner}");
            }
        }

        /// <summary>The dev tools' hire with the hub open: the player has the hub to go on from.</summary>
        [Test]
        public void Closes_WithHubOpen_OnceSomeoneIsHired()
        {
            _stage.Load.Finish(true);
            Frame();
            Assert.That(_screen.IsOpen, Is.True, "precondition");

            _stage.Sim.Hire("Mira", "warrior");
            Frame();

            Assert.That(_screen.IsOpen, Is.False);
        }

        /// <summary>The game's keys wait under the screen, the tools' key doesn't; under a modal popup both wait.</summary>
        [Test]
        public void GameKeysWait_ToolsKeyDoesnt()
        {
            using var input = new EditModeInput();
            var controls = _stage.Controls;
            controls.Start();
            _stage.Load.Finish(true);
            Frame();
            Assert.That(controls.HasScreen, Is.True, "precondition");

            input.Press(Key.G);
            var key = controls.Actions!.Ui.OpenGroups;
            Assert.That(key.WasPerformedThisFrame(), Is.True, "precondition");
            Assert.That((controls.IsPressed(key), controls.IsPressedOverScreen(key)), Is.EqualTo((false, true)));

            controls.OpenModal();
            Assert.That(controls.IsPressedOverScreen(key), Is.False, "a modal popup");
            controls.CloseModal();
            controls.CloseScreen();
            Assert.That(controls.IsPressed(key), Is.True);
            input.Release();
        }

        [Test]
        public void Disposed_WhileOpen_LeavesNothing()
        {
            _stage.Load.Finish(true);
            Frame();
            var view = _screen.View!;

            _screen.Dispose();
            _screen.Dispose();

            Assert.That(view == null, Is.True);
            Assert.That(_stage.Controls.HasScreen, Is.False);
        }

        /// <summary>A frame with the fade synced where PresentationLoop does it: after the watched place is read, before the UI.</summary>
        private void FadeFrame()
        {
            _stage.Clock.Observe(0f);
            _stage.Refresh();
            _stage.Fade.Sync(FadeStep);
            _screen.Sync(_now);
        }

        /// <summary>A frame as UiLoop's: the presentation's reads, then the save's messages and the screen.</summary>
        private void Frame()
        {
            _now += 0.1f;
            _stage.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
            _stage.Parts.Messages.Sync();
            _screen.Sync(_now);
            _stage.Refresh();
        }
    }
}
