using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// A way from its location to another, with a LocationId and a LocalTransform and nothing of a unit. A group goes through it
    /// once its target is open (OpenedLocation), which is also what "found" means; nothing of it is saved.
    /// </summary>
    public struct Passage : IComponentData
    {
        /// <summary>Where it leads; one to the hub is a recall.</summary>
        public ContentId Target;
        /// <summary>Where its entrance is drawn, for a click; the simulation never asks.</summary>
        public PassageArea Area;
        /// <summary>The first living character that comes near opens the target (FindPassageSystem).</summary>
        public bool IsFoundByWalking;
        /// <summary>Its place in the location's list in content.</summary>
        public int Index;
    }
}
