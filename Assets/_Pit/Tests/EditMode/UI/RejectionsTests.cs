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

        /// <summary>The UI's own reason in a frame that also read a tick's: both are new, the tick's first.</summary>
        [Test]
        public void Say_InFrameThatReadTick_AppendedAfterTheTicks()
        {
            using var stage = new BottomBarStage();
            stage.Refresh();
            stage.Sim.SetSkillBarSlot(stage.Hero, 99, "battle_cry", null, isLooped: false);

            stage.Rejections.Say("Select a character in the village");
            stage.Refresh();

            Assert.That(stage.Rejections.IsNew, Is.True);
            Assert.That(stage.Rejections.Reasons, Has.Count.EqualTo(2));
            Assert.That(stage.Rejections.Reasons[0], Is.Not.Empty.And.Not.EqualTo("Select a character in the village"), "the tick's");
            Assert.That(stage.Rejections.Reasons[1], Is.EqualTo("Select a character in the village"));
        }

        /// <summary>What reads refused commands alone (Quick start, the Debug window's list) doesn't see the UI's own reason, nor count it.</summary>
        [Test]
        public void TickReasons_LeaveOutWhatTheUiSaid()
        {
            using var stage = new BottomBarStage();
            stage.Refresh();
            uint before = stage.Rejections.TickVersion;

            stage.Rejections.Say("Select a character in the village");
            stage.Refresh();
            Assert.That(stage.Rejections.Reasons, Has.Count.EqualTo(1), "precondition: said");
            Assert.That(stage.Rejections.TickReasons, Is.Empty);
            Assert.That(stage.Rejections.TickVersion, Is.EqualTo(before));

            stage.Sim.SetSkillBarSlot(stage.Hero, 99, "battle_cry", null, isLooped: false);
            stage.Rejections.Say("Select a character in the village");
            stage.Refresh();
            Assert.That(stage.Rejections.TickReasons, Is.EqualTo(new[] { stage.Rejections.Reasons[0] }));
            Assert.That(stage.Rejections.TickVersion, Is.EqualTo(before + 1));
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

        /// <summary>Version grows once in a frame with new reasons, however many, and not in a frame with none.</summary>
        [Test]
        public void Version_GrowsOncePerFrameWithNewReasons_NotOnEmptyFrame()
        {
            using var stage = new BottomBarStage();
            stage.Refresh();
            uint before = stage.Rejections.Version;

            stage.Refresh();
            Assert.That(stage.Rejections.Version, Is.EqualTo(before), "an empty frame");

            stage.Sim.SetSkillBarSlot(stage.Hero, 99, "battle_cry", null, isLooped: false);
            stage.Rejections.Say("Select a character in the village");
            stage.Refresh();
            Assert.That(stage.Rejections.Reasons, Has.Count.EqualTo(2), "precondition: two new reasons");
            Assert.That(stage.Rejections.Version, Is.EqualTo(before + 1), "two reasons, one frame");

            stage.Refresh();
            Assert.That(stage.Rejections.Version, Is.EqualTo(before + 1), "read already");
        }
    }
}
