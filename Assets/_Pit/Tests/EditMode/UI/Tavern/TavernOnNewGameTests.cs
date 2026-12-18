using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Tavern;
using Pit.UI.Windowing;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Tavern
{
    /// <summary>
    /// Decision 54: a new game opens the tavern window on Hire by itself, once, when the load is done and did not fail, the
    /// hub view is watched, no character exists and no modal window is open. The stage's load is finished by hand, as
    /// SaveSession finishes it when it releases the held commands.
    /// </summary>
    public sealed class TavernOnNewGameTests
    {
        private readonly List<Object> _copies = new List<Object>();
        private GroupPanelStage _stage = null!;
        private TavernOnNewGame _newGame = null!;

        private WindowStack Windows => _stage.Windows;

        [SetUp]
        public void SetUp()
        {
            var (catalog, content) = new TavernContent().Create(_copies);
            _stage = new GroupPanelStage(hasWindows: true, catalog: catalog, content: content);
            _newGame = _stage.CreateNewGame();
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        [Test]
        public void NoCharacter_AfterLoad_HubView_OpensHireOnce_ClosedStaysClosed()
        {
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "the load not done yet");

            _stage.Load.Finish(false, true);
            Frame();

            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.True);
            var view = _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
            Assert.That(view.Tab, Is.EqualTo(TavernTab.Hire));
            Assert.That(view.Name.Text, Is.Not.Empty, "a fresh opening");

            Windows.TryCloseFocused();
            for (int i = 0; i < 5; i++)
            {
                Frame();
            }

            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "closed, it stays closed");
        }

        [Test]
        public void ACharacterExists_OrStillLoading_OrLoadFailed_OpensNothing()
        {
            Frame();
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "still loading");

            _stage.Load.Finish(true, false);
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "the save left unread");

            Restage();
            _stage.Sim.Hire("Mira", "warrior");
            _stage.Load.Finish(false, true);
            Frame();
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "a character exists");
        }

        /// <summary>A game with a character latches the check: no later frame opens the window, even one with no character left.</summary>
        [Test]
        public void ACharacterExists_AfterLoad_Latches_LaterChecksPassingOpenNothing()
        {
            var mira = _stage.Sim.Hire("Mira", "warrior");
            _stage.Load.Finish(false, true);
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "precondition: a character exists");

            // Characters are never destroyed in a game; here only to make every other check pass.
            _stage.Sim.EntityManager.DestroyEntity(mira);
            Frame();
            Assert.That(_stage.Roster.Snapshot.Value.CharacterCount, Is.Zero, "precondition: every check passes now");
            Frame();

            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "latched");
        }

        [Test]
        public void HubViewNotKnownYet_OrMessageOpen_WaitsThenOpens()
        {
            _stage.Load.Finish(false, true);
            _newGame.Sync();
            Assert.That(_stage.Watched.IsHub, Is.False, "precondition: nothing watched read yet");
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "the hub view not known yet");

            // As the confirm dialog (and M5c's message) holds the game's keys.
            _stage.Controls.IsModal = true;
            Frame();
            Assert.That(_stage.Watched.IsHub, Is.True, "precondition");
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.False, "a modal window is open");

            _stage.Controls.IsModal = false;
            Frame();
            Assert.That(Windows.IsOpen(WindowId.Tavern), Is.True, "then it opens");
        }

        private void Restage()
        {
            _stage.Dispose();
            _stage = null!;
            SetUp();
        }

        /// <summary>A frame as UiLoop's: the presentation's reads, then the new game's check, then the windows.</summary>
        private void Frame()
        {
            _stage.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
            _newGame.Sync();
            _stage.Refresh();
        }
    }
}
