using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// What the upgrades in a KnownSkill buffer add to a skill, the one place of that rule: SkillUpgrades asks it for a use,
    /// the UI for its tooltips. Stateless; call it through default.
    /// </summary>
    public readonly struct KnownUpgrades
    {
        /// <summary>
        /// The sum over every known upgrade of the skill whose own requirements the gear meets (SkillRequirements), as a
        /// passive's modifiers work.
        /// </summary>
        public SkillBonus BonusOf(ContentId skillId, DynamicBuffer<KnownSkill> known, GearTypes gear, ref ContentBlob content)
        {
            var requirements = default(SkillRequirements);
            var bonus = default(SkillBonus);
            for (int i = 0; i < known.Length; i++)
            {
                int index = content.FindSkill(known[i].SkillId);
                if (index < 0)
                {
                    continue;
                }

                ref var upgrade = ref content.Skills[index];
                if (upgrade.UpgradedSkillId == skillId && requirements.AreMet(ref upgrade, gear))
                {
                    bonus.Hits += upgrade.ExtraHits;
                    bonus.AreaRadius += upgrade.ExtraAreaRadius;
                }
            }

            return bonus;
        }
    }
}
