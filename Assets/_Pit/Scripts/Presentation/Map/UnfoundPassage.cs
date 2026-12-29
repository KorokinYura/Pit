using Pit.Sim.Content;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>A passage of the watched location that is to be found by walking and wasn't yet. Nothing shown may tell it from the ground.</summary>
    public readonly struct UnfoundPassage
    {
        /// <summary>Its place, local to the watched location, in tiles.</summary>
        public readonly float2 LocalPosition;
        /// <summary>Where its entrance is drawn.</summary>
        public readonly PassageArea Area;

        public UnfoundPassage(float2 localPosition, in PassageArea area)
        {
            LocalPosition = localPosition;
            Area = area;
        }
    }
}
