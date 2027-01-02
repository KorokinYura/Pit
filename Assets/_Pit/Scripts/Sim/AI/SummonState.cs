using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// How often an enemy has called others; only on enemies with a skill for it (EnemyBlob.CanSummon). Counted when the call lands
    /// (SkillImpactSystem), so one broken off before is made again (EnemyDecisionSystem). Never falls, whatever its health does.
    /// Not saved, as no enemy is.
    /// </summary>
    public struct SummonState : IComponentData
    {
        /// <summary>The first this many of its skill's HealthTriggers are used.</summary>
        public int Used;
    }
}
