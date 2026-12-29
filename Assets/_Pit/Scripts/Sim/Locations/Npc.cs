using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// Somebody who stands in a location for good, with a LocationId and a LocalTransform and nothing of a unit: no team, health or
    /// collider, so nothing targets or harms it. Its cell is baked blocked and low (LocationContentBuilder).
    /// </summary>
    public struct Npc : IComponentData
    {
        public ContentId DefinitionId;
        /// <summary>Which way it looks, on the ground; not zero.</summary>
        public float2 Faces;
    }
}
