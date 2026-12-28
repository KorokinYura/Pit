#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>A test tool (Quick start): opens every location, the hub too. Only in the editor and development builds.</summary>
    public struct OpenLocationsRequest : IComponentData
    {
    }
}
#endif
