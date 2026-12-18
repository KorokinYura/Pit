#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// A test tool (the debug panel's Add XP and To next level): adds Amount (1 to GiveXpRules.MaxAmount) to the
    /// character's experience, anywhere, a dead character's too. Only in the editor and development builds.
    /// </summary>
    public struct GiveXpRequest : IComponentData
    {
        public Entity Character;
        public long Amount;
    }
}
#endif
