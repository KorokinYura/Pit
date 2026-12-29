using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>The marked passage under the pointer, as <see cref="PlayerOrders.Hover"/> sampled it in this frame's Update, for the UI's name at the pointer; none over the UI.</summary>
    public sealed class HoveredPassage
    {
        /// <summary>The location it leads to; the default when there is none.</summary>
        public ContentId Target { get; private set; }

        /// <summary>The pointer's screen point at the sample.</summary>
        public Vector2 Point { get; private set; }

        public bool IsAny => Target != default;

        /// <param name="target">The default for no passage.</param>
        public void Set(ContentId target, Vector2 point)
        {
            Target = target;
            Point = point;
        }
    }
}
