using NUnit.Framework;
using Pit.Commands;
using Pit.Tests.Support;
using Pit.UI.Stash;
using Pit.UI.Windowing;

namespace Pit.Tests.UI
{
    /// <summary>Decision 68: the save's notices are shown one at a time, each once, when no modal, drag or typed field is on.</summary>
    public sealed class SaveMessagesTests
    {
        private GroupPanelStage _stage = null!;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage(hasWindows: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Notice_ShownOnce_WaitsForModalDragAndTyping_QueuedShowInTurn()
        {
            var parts = _stage.Parts;
            var message = parts.Message;
            var repaired = new SaveNotice(SaveNoticeKind.Repaired, "saves", new[] { "save.json.before-repair" }, new[] { "repaired" });
            var failed = new SaveNotice(SaveNoticeKind.WriteFailed, "saves", reason: "disk full");
            parts.Notices.Post(repaired);
            parts.Notices.Post(failed);

            parts.Confirm.Ask(_stage.View, "Title", "Question?", () => { });
            parts.Messages.Sync();
            Assert.That(message.IsOpen, Is.False, "a question is open");
            parts.Confirm.TryCancel();

            parts.Drag.Start(new TestDragSource(), _stage.View.gameObject, default, "name");
            parts.Messages.Sync();
            Assert.That(message.IsOpen, Is.False, "a drag is on");
            parts.Drag.TryCancel();

            using var input = new EditModeInput();
            _stage.Windows.Open(WindowId.Stash);
            _stage.Refresh();
            input.Focus(_stage.Ui.Canvas.GetComponentInChildren<StashView>().Search.Field);
            _stage.Controls.Tick();
            Assert.That(_stage.Controls.IsTyping, Is.True, "precondition");
            parts.Messages.Sync();
            Assert.That(message.IsOpen, Is.False, "a field has the keyboard");
            Assert.That(_stage.Controls.TryLeaveField(), Is.True);
            _stage.Controls.Tick();

            parts.Messages.Sync();
            Assert.That(message.Shown, Is.SameAs(repaired), "the first posted, first");
            parts.Messages.Sync();
            Assert.That(message.Shown, Is.SameAs(repaired), "shown until closed");

            message.TryClose();
            parts.Messages.Sync();
            Assert.That(message.Shown, Is.SameAs(failed), "then the next");
            message.TryClose();
            parts.Messages.Sync();
            parts.Messages.Sync();
            Assert.That(message.IsOpen || parts.Notices.IsPending, Is.False, "each once");
        }
    }
}
