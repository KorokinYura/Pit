using Pit.UI.Menu;

namespace Pit.App
{
    /// <summary>
    /// Which slot is played and whether from its start, kept while the scenes change. At first slot 1 is continued: what
    /// Main.unity plays when it is opened directly, without the menu. Asked while the scenes change, it does nothing.
    /// </summary>
    public sealed class GameFlow : IGameFlow
    {
        private readonly ISceneSwap _scenes;

        public GameFlow(ISceneSwap scenes)
        {
            _scenes = scenes;
        }

        /// <summary>From 1.</summary>
        public int Slot { get; private set; } = 1;

        /// <summary>The slot's save, if any, is not loaded but replaced.</summary>
        public bool IsNewGame { get; private set; }

        public bool Continue(int slot)
        {
            return Play(slot, false);
        }

        public bool StartNew(int slot)
        {
            return Play(slot, true);
        }

        public bool LeaveToMenu()
        {
            if (_scenes.IsRunning)
            {
                return false;
            }

            _scenes.ToMenu();
            return true;
        }

        private bool Play(int slot, bool isNewGame)
        {
            if (_scenes.IsRunning)
            {
                return false;
            }

            Slot = slot;
            IsNewGame = isNewGame;
            _scenes.ToGame();
            return true;
        }
    }
}
