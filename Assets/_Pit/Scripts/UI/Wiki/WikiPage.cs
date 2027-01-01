using Pit.Sim.Content;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>The page of a tab's open entry: its head on the prefab, the rest laid out in the window's column.</summary>
    public abstract class WikiPage : MonoBehaviour
    {
        public WikiColumn Column = null!;

        /// <summary>Draws the whole page.</summary>
        public abstract void Show(ContentId entry);

        /// <summary>Each frame after it was shown: draws what changes without <see cref="WikiKnowledge.OpenVersion"/>, only when it did.</summary>
        public abstract void Refresh();
    }
}
