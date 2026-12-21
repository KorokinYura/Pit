using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// The level a skill is known at in a KnownSkill buffer, the one place of that rule: SkillLevels asks it for a use, the
    /// UI for what it shows (the bar's cooldown length). Stateless; call it through default.
    /// </summary>
    public readonly struct KnownLevels
    {
        /// <summary>
        /// The skill's level in <paramref name="known"/>, cut into 1…MaxLevel (SkillBlob.ClampLevel): 1 for a skill not in
        /// it and for an entry never given a level (0), the maximum for a level the skill no longer has.
        /// </summary>
        public int LevelIn(DynamicBuffer<KnownSkill> known, ref SkillBlob skill)
        {
            for (int i = 0; i < known.Length; i++)
            {
                if (known[i].SkillId == skill.Id)
                {
                    return skill.ClampLevel(known[i].Level);
                }
            }

            return 1;
        }
    }
}
