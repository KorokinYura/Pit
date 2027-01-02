using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Request to make the enemies that another called, around it (SummonSystem). The impact of a skill that summons creates it
    /// (SkillImpactSystem); it is dropped without a word when the caller has died or is gone by the next tick.
    /// </summary>
    public struct SummonRequest : IComponentData
    {
        public Entity Caller;
        public ContentId EnemyId;
        /// <summary>At least 1.</summary>
        public int Count;
        /// <summary>SkillBlob.SummonMinDistance and SummonMaxDistance.</summary>
        public float MinDistance;
        public float MaxDistance;
    }
}
