#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>A test tool (the debug panel's Add gold): adds Amount gold to the wallet. Only in the editor and development builds.</summary>
    public struct GiveGoldRequest : IComponentData
    {
        public int Amount;
    }
}
#endif
