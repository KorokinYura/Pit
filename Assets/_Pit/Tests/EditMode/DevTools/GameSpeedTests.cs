using NUnit.Framework;
using Pit.DevTools;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.DevTools
{
    /// <summary>Decision 76: the game's speed is written once, when the player chooses one.</summary>
    public sealed class GameSpeedTests
    {
        [Test]
        public void Choice_SetsTimeScale_X1AtStart_NotSaved()
        {
            var time = new RecordingTimeScale();
            var speed = new GameSpeed(time);
            Assert.That(speed.Chosen, Is.EqualTo(1), "at the start of a session");

            speed.Choose(4);

            Assert.That(speed.Chosen, Is.EqualTo(4));
            Assert.That(time.Written, Is.EqualTo(new[] { 4f }), "once");
            Assert.That(new GameSpeed(time).Chosen, Is.EqualTo(1), "the next session starts at x1");
        }

        /// <summary>Nothing else touches the time scale: a test or a debugger that sets its own keeps it.</summary>
        [Test]
        public void NoWriteWithoutChoice()
        {
            using var stage = new DebugStage();
            stage.Start();
            var view = stage.Open();
            stage.Frame(ticks: 2);
            stage.Windows.Close(Pit.UI.Windowing.WindowId.Debug);
            stage.Frame(ticks: 2);
            stage.Open();
            Assert.That(stage.TimeScale.Written, Is.Empty, "opening, frames and closing write nothing");

            stage.Click(view.Speeds[1]);
            stage.Frame(ticks: 2);
            Assert.That(stage.TimeScale.Written, Is.EqualTo(new[] { (float)stage.Config.Speeds[1] }), "a click does, once");
        }

        /// <summary>The scope rebuilt starts at x1 again, so the game must too; a speed nobody chose is not touched.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ScopeEnds_AfterAChoice_BackToX1(bool isChosen)
        {
            RecordingTimeScale time;
            using (var stage = new DebugStage())
            {
                time = stage.TimeScale;
                stage.Start();
                var view = stage.Open();
                if (isChosen)
                {
                    stage.Click(view.Speeds[2]);
                }
            }

            Assert.That(time.Written, Is.EqualTo(isChosen ? new[] { 4f, 1f } : new float[0]));
        }

        [Test]
        public void ShippedSpeeds_PositiveAscendingFirstOne()
        {
            var config = AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath);

            Assert.That(config.Speeds, Is.EqualTo(new[] { 1, 2, 4, 8 }), "Yura, 2026-12-18");
            Assert.That(config.CheckSpeeds(), Is.Empty);
        }

        [Test]
        public void CheckSpeeds_SaysWhatIsWrong_NamingTheAsset()
        {
            var config = ScriptableObject.CreateInstance<DevToolsConfig>();
            try
            {
                config.name = "TestTools";
                foreach (var speeds in new[] { new int[0], new[] { 2, 4 }, new[] { 0, 1 }, new[] { 1, 4, 2 }, new[] { 1, 2, 2 } })
                {
                    config.Speeds = speeds;
                    Assert.That(config.CheckSpeeds(), Does.Contain("TestTools"), string.Join(" ", speeds));
                }

                config.Speeds = new[] { 1, 3 };
                Assert.That(config.CheckSpeeds(), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
