using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Which upgrades work and what those in a KnownSkill buffer add to a skill, the one place of both rules: SkillUpgrades
    /// asks it for a use, the UI for its tooltips and names. Stateless; call it through default.
    /// </summary>
    public readonly struct KnownUpgrades
    {
        /// <summary>
        /// Whether a known passive upgrades the skill now: its own requirements are met by the gear (SkillRequirements), as a
        /// passive's modifiers work.
        /// </summary>
        public bool IsWorking(ref SkillBlob upgrade, ContentId skillId, GearTypes gear)
        {
            return upgrade.UpgradedSkillId == skillId && default(SkillRequirements).AreMet(ref upgrade, gear);
        }

        /// <summary>The sum over every known upgrade of the skill that works (<see cref="IsWorking"/>), with the one that adds an effect.</summary>
        public SkillBonus BonusOf(ContentId skillId, DynamicBuffer<KnownSkill> known, GearTypes gear, ref ContentBlob content)
        {
            var bonus = default(SkillBonus);
            for (int i = 0; i < known.Length; i++)
            {
                int index = content.FindSkill(known[i].SkillId);
                if (index < 0)
                {
                    continue;
                }

                ref var upgrade = ref content.Skills[index];
                if (IsWorking(ref upgrade, skillId, gear))
                {
                    bonus.Hits += upgrade.ExtraHits;
                    bonus.AreaRadius += upgrade.ExtraAreaRadius;
                    bonus.EffectUpgradeId = upgrade.ExtraEffectId.IsNone ? bonus.EffectUpgradeId : upgrade.Id;
                }
            }

            return bonus;
        }
    }
}
