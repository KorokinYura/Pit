using System.Collections.Generic;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A character class definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Class")]
    public sealed class ClassAsset : ScriptableObject
    {
        [Tooltip("Self-sufficient solo; only a starter class can be picked for the first character.")]
        public bool IsStarter;
        public StatBlock BaseStats;
        public StatBlock GrowthPerLevel;
        public float BodyRadius = 0.3f;
        public SkillAsset? BasicAttack;
        [Tooltip("All class skills, the basic attack included.")]
        public List<SkillAsset> Skills = new List<SkillAsset>();
        [Tooltip("Skills learned later in the hub.")]
        public List<LearnableSkillEntry> Learnable = new List<LearnableSkillEntry>();
    }
}
