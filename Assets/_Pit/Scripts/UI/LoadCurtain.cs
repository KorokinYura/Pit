using Pit.Commands;
using UnityEngine;

namespace Pit.UI
{
    /// <summary>
    /// Hides the interface, and keeps clicks from it, from its making until the save's load is done: before that nothing says
    /// whose game it is and what the training shows of it. Hidden by a group, not by switching the canvas off, which would take the texts
    /// their canvas while the windows are made. Lifted by <see cref="UiLoop"/>, for good, after a failed load too; a build whose
    /// baked scene never brings the player's state never loads and stays hidden.
    /// </summary>
    public sealed class LoadCurtain
    {
        private readonly LoadStatus _load;
        private readonly CanvasGroup _shown;
        private bool _isLifted;

        public LoadCurtain(LoadStatus load, Canvas canvas)
        {
            _load = load;
            _shown = canvas.gameObject.AddComponent<CanvasGroup>();
            _shown.alpha = 0f;
            _shown.blocksRaycasts = false;
        }

        /// <summary>Call once a new game's creation screen had its turn in the frame, so that it covers what is shown.</summary>
        public void Sync()
        {
            if (_isLifted || !_load.IsDone)
            {
                return;
            }

            _isLifted = true;
            _shown.alpha = 1f;
            _shown.blocksRaycasts = true;
        }
    }
}
