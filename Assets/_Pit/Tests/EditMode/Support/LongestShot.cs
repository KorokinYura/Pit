using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>
    /// From how far an enemy of a location can be shot with a content's skills and classes: the farthest shot at enemies of any level,
    /// with all the ShotRange a class can learn, between the centers of the widest shooter and the widest enemy that lives there.
    /// Left out: a burst (<see cref="SkillBlob.ExtraAreaRadius"/>, bursting_shot), which hits an enemy from farther still. The share of the
    /// chase time that ShippedWaterTests leaves over is for that one too.
    /// </summary>
    public sealed class LongestShot
    {
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly CombatRules _rules;

        public LongestShot(BlobAssetReference<ContentBlob> content, CombatRules rules)
        {
            _content = content;
            _rules = rules;
        }

        public float ReachIn(int locationIndex)
        {
            ref var content = ref _content.Value;
            var stats = new StatBlock { ShotRange = MostShotRange(ref content) };
            float range = 0f;
            for (int i = 0; i < content.Skills.Length; i++)
            {
                ref var skill = ref content.Skills[i];
                for (int level = 1; skill.IsShot && skill.IsUsedOnEnemies && level <= skill.MaxLevel; level++)
                {
                    range = math.max(range, _rules.ReachOf(ref skill, level, stats).Range);
                }
            }

            float shooter = 0f;
            for (int i = 0; i < content.Classes.Length; i++)
            {
                shooter = math.max(shooter, content.Classes[i].BodyRadius);
            }

            float enemy = 0f;
            ref var zones = ref content.Locations[locationIndex].SpawnZones;
            for (int i = 0; i < zones.Length; i++)
            {
                enemy = math.max(enemy, content.Enemies[content.FindEnemy(zones[i].EnemyId)].BodyRadius);
            }

            return range + shooter + enemy;
        }

        /// <summary>What the passive skills one class can learn add at their highest levels, in tenths of a tile.</summary>
        private int MostShotRange(ref ContentBlob content)
        {
            int most = 0;
            for (int i = 0; i < content.Classes.Length; i++)
            {
                ref var learnable = ref content.Classes[i].Learnable;
                int learned = 0;
                for (int j = 0; j < learnable.Length; j++)
                {
                    ref var skill = ref content.Skills[content.FindSkill(learnable[j].SkillId)];
                    if (skill.IsPassive)
                    {
                        learned += ShotRangeOf(ref skill.AtLevel(skill.MaxLevel));
                    }
                }

                most = math.max(most, learned);
            }

            return most;
        }

        private int ShotRangeOf(ref SkillLevelBlob level)
        {
            int added = 0;
            for (int i = 0; i < level.PassiveModifiers.Length; i++)
            {
                added += level.PassiveModifiers[i].Stat == StatType.ShotRange ? level.PassiveModifiers[i].Flat : 0;
            }

            return added;
        }
    }
}
