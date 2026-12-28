using NUnit.Framework;
using Pit.App;

namespace Pit.Tests.App
{
    /// <summary>Which slot is played and whether from its start; the scenes themselves are MenuFlowTests' (PlayMode).</summary>
    public sealed class GameFlowTests
    {
        private RecordingSwap _scenes = null!;
        private GameFlow _flow = null!;

        [SetUp]
        public void SetUp()
        {
            _scenes = new RecordingSwap();
            _flow = new GameFlow(_scenes);
        }

        /// <summary>Main opened directly, without the menu.</summary>
        [Test]
        public void AtStart_SlotOne_Continued()
        {
            Assert.That((_flow.Slot, _flow.IsNewGame), Is.EqualTo((1, false)));
            Assert.That((_scenes.Games, _scenes.Menus), Is.EqualTo((0, 0)));
        }

        [Test]
        public void ContinueAndStartNew_SetTheSlot_ThenLoadTheGame()
        {
            Assert.That(_flow.StartNew(3), Is.True);
            Assert.That((_flow.Slot, _flow.IsNewGame, _scenes.Games), Is.EqualTo((3, true, 1)));

            Assert.That(_flow.LeaveToMenu(), Is.True);
            Assert.That(_scenes.Menus, Is.EqualTo(1));

            Assert.That(_flow.Continue(2), Is.True);
            Assert.That((_flow.Slot, _flow.IsNewGame, _scenes.Games), Is.EqualTo((2, false, 2)));
        }

        /// <summary>A second click, or leaving while the game still loads: the game that loads keeps its slot.</summary>
        [Test]
        public void WhileScenesSwap_NothingElseStarts()
        {
            _flow.StartNew(3);
            _scenes.IsRunning = true;

            Assert.That((_flow.Continue(1), _flow.StartNew(2), _flow.LeaveToMenu()), Is.EqualTo((false, false, false)), "and it says so");

            Assert.That((_flow.Slot, _flow.IsNewGame, _scenes.Games, _scenes.Menus), Is.EqualTo((3, true, 1, 0)));
        }

        private sealed class RecordingSwap : ISceneSwap
        {
            public bool IsRunning { get; set; }

            public int Games { get; private set; }

            public int Menus { get; private set; }

            public void ToGame()
            {
                Games++;
            }

            public void ToMenu()
            {
                Menus++;
            }
        }
    }
}
