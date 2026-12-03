using System.Collections.Generic;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>An enemy definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Enemy")]
    public sealed class EnemyAsset : ScriptableObject
    {
        [Tooltip("Enemies crit only when given a crit chance (permille); powers are percent of a normal hit.")]
        public StatBlock Stats = new StatBlock { BasicCritPower = 200, PhysicalCritPower = 200, MagicCritPower = 200 };
        public float BodyRadius = 0.3f;
        public SkillAsset? BasicAttack;
        public List<SkillAsset> Skills = new List<SkillAsset>();
        public int XpReward;
        public int GoldMin;
        public int GoldMax;
        public LootTableAsset? LootTable;
        public float AggroRange;
    }
}
