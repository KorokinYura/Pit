using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>The rectangle a meadow's roots stand in, in the view root's space, and the height of its highest blades, in units.</summary>
    internal struct MeadowArea
    {
        public float2 Low;
        public float2 High;
        public float Highest;
    }
}
