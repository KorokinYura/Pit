using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Village
{
    /// <summary>
    /// The building with a window under the pointer in the hub view, as <see cref="Input.PlayerOrders.Hover"/> sampled it in this
    /// frame's Update: the one read of it, for the hover's lit strips and the UI's name at the pointer. None outside the
    /// hub view and over the UI. Two write it: <see cref="Input.PlayerOrders.Hover"/> samples it, and BuildingHover drops a
    /// sample taken against a drawn map that has since gone (<see cref="Drop"/>), until the next sample.
    /// </summary>
    public sealed class HoveredBuilding
    {
        public BuildingKind Kind { get; private set; }

        /// <summary>The pointer's screen point at the sample.</summary>
        public Vector2 Point { get; private set; }

        public void Set(BuildingKind kind, Vector2 point)
        {
            Kind = kind;
            Point = point;
        }

        /// <summary>Nothing hovered until the next sample; the point stays.</summary>
        public void Drop()
        {
            Kind = BuildingKind.None;
        }
    }
}
