using NUnit.Framework;
using Pit.Tests.Support;

namespace Pit.Tests.UI
{
    public sealed class RejectionsTests
    {
        [Test]
        public void RefusedCommand_ReasonReadOnce_GoneAfterItsTick()
        {
            using var stage = new BottomBarStage();
            stage.Refresh();
            Assert.That(stage.Rejections.IsNew, Is.False, "precondition: nothing was refused");

            stage.Sim.SetSkillBarSlot(stage.Hero, 99, "battle_cry", null, isLooped: false);
            stage.Refresh();

            Assert.That(stage.Rejections.IsNew, Is.True);
            Assert.That(stage.Rejections.Reasons, Has.Count.EqualTo(1));
            Assert.That(stage.Rejections.Reasons[0], Is.Not.Empty);

            stage.Refresh();
            Assert.That(stage.Rejections.IsNew, Is.False, "read already");
            Assert.That(stage.Rejections.Reasons, Has.Count.EqualTo(1), "kept until the next tick");

            stage.Sim.Tick();
            stage.Refresh();
            Assert.That(stage.Rejections.IsNew, Is.False);
            Assert.That(stage.Rejections.Reasons, Is.Empty);
        }

        [Test]
        public void RefusedCommand_ShownOverTheBar_ForRejectionSeconds()
        {
            using var stage = new BottomBarStage();
            float seconds = stage.Ui.Config.RejectionSeconds;
            stage.Sim.SetSkillBarSlot(stage.Hero, 99, "battle_cry", null, isLooped: false);

            stage.Refresh(now: 10f);
            Assert.That(stage.View.Rejection.activeSelf, Is.True);
            Assert.That(stage.View.RejectionText.text, Is.EqualTo(stage.Rejections.Reasons[0]));

            stage.Refresh(now: 10f + seconds - 0.1f);
            Assert.That(stage.View.Rejection.activeSelf, Is.True);

            stage.Refresh(now: 10f + seconds + 0.1f);
            Assert.That(stage.View.Rejection.activeSelf, Is.False);
        }
    }
}
