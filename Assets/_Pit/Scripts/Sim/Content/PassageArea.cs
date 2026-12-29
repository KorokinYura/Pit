#nullable enable
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    /// <summary>Where a passage's entrance is drawn, for a click on it: a rectangle of the ground, local to the location, on any cells and past the map's edge too.</summary>
    public struct PassageArea
    {
        public float2 Min;
        public float2 Size;

        public readonly bool Contains(float2 localPosition)
        {
            return math.all(localPosition >= Min) && math.all(localPosition < Min + Size);
        }
    }
}
