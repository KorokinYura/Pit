using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.App
{
    /// <summary>Decision 69: Save and quit quits only when the save worked; a failed one stays open and says so, every time.</summary>
    public sealed class GameExitTests
    {
        private GroupPanelStage _stage = null!;
        private FakeSaves _saves = null!;
        private SaveSession _session = null!;
        private CountingQuit _quit = null!;
        private RecordingGameFlow _flow = null!;
        private GameExit _exit = null!;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage();
            try
            {
                _saves = new FakeSaves();
                _session = new SaveSession(_stage.Sim.World, _saves, new Pit.Commands.SimRequestWriter(_stage.Sim.World), new LoadStatus(), _stage.Parts.Notices, TestSettings.Make(), new TestSaveClock(), SaveSessionRig.Folder, false);
                _quit = new CountingQuit();
                _flow = new RecordingGameFlow();
                _exit = new GameExit(_session, _quit, _flow);
                _stage.Sim.Hire("a", "warrior");
                _session.Tick();
            }
            catch
            {
                // NUnit skips the tear-down when the set-up throws: the stage would leak its world and scene.
                _stage.Dispose();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>Review Focus 3 of M5c: never silent.</summary>
        [Test]
        public void SaveAndQuit_WriteFails_ShowsMessage_DoesNotQuit()
        {
            _saves.SaveError = new IOException("disk full");

            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            _exit.SaveAndQuit();
            _stage.Parts.Messages.Sync();

            var message = _stage.Parts.Message;
            Assert.That(_quit.Quits, Is.Zero, "the game stays open");
            Assert.That(message.IsOpen, Is.True);
            Assert.That((message.Shown!.Kind, message.Shown.Exit, message.Shown.Reason), Is.EqualTo((SaveNoticeKind.WriteFailed, SaveNoticeExit.Quit, "disk full")));
            Assert.That((message.ActionButton.Label.text, message.CloseButton.Label.text), Is.EqualTo(("Quit without saving", "Stay")));

            message.CloseButton.onClick.Invoke();
            _stage.Sim.Tick();
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            _exit.SaveAndQuit();
            _stage.Parts.Messages.Sync();
            Assert.That((message.IsOpen, _quit.Quits), Is.EqualTo((true, 0)), "told again: a failed Save and quit always is");
        }

        [Test]
        public void SaveAndQuit_Saved_QuitsAndQuitSaveSkipped()
        {
            _exit.SaveAndQuit();
            Assert.That((_saves.Saves, _quit.Quits), Is.EqualTo((1, 1)));

            // What Application.quitting does next, in the same tick.
            _session.SaveIfLoaded();
            Assert.That(_saves.Saves, Is.EqualTo(1), "the quit's save skipped: nothing changed");
            Assert.That(_stage.Parts.Notices.IsPending, Is.False);
        }

        [Test]
        public void QuitWithoutSaving_QuitSaveOff()
        {
            _stage.Sim.Tick();
            _exit.QuitWithoutSaving();
            _session.SaveIfLoaded();

            Assert.That((_saves.Saves, _quit.Quits), Is.EqualTo((0, 1)));
        }

        [Test]
        public void SaveAndLeave_Saved_GoesToTheMenu()
        {
            _exit.SaveAndLeave();

            Assert.That((_saves.Saves, _flow.Leaves, _quit.Quits), Is.EqualTo((1, 1, 0)));
            Assert.That(_stage.Parts.Notices.IsPending, Is.False);
        }

        [Test]
        public void SaveAndLeave_WriteFails_StaysInTheGame_OffersToLeaveWithoutSaving()
        {
            _saves.SaveError = new IOException("disk full");

            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            _exit.SaveAndLeave();
            _stage.Parts.Messages.Sync();

            var message = _stage.Parts.Message;
            Assert.That((_flow.Leaves, _quit.Quits), Is.EqualTo((0, 0)), "the game stays open");
            Assert.That((message.Shown!.Kind, message.Shown.Exit, message.Shown.Reason), Is.EqualTo((SaveNoticeKind.WriteFailed, SaveNoticeExit.Menu, "disk full")));
            Assert.That((message.ActionButton.Label.text, message.CloseButton.Label.text), Is.EqualTo(("Leave without saving", "Stay")));
        }

        [Test]
        public void LeaveWithoutSaving_SavesNothingFromThenOn()
        {
            _exit.LeaveWithoutSaving();
            _stage.Sim.Tick();
            _session.SaveIfLoaded();

            Assert.That((_saves.Saves, _flow.Leaves, _quit.Quits), Is.EqualTo((0, 1, 0)));
        }

        [Test]
        public void LeaveWithoutSaving_NotLeft_GoesOnSaving()
        {
            _flow.IsBusy = true;
            _exit.LeaveWithoutSaving();
            _stage.Sim.Tick();
            _session.SaveIfLoaded();

            Assert.That((_saves.Saves, _flow.Leaves), Is.EqualTo((1, 0)));
        }
    }
}
