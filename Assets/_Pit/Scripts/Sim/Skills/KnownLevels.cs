using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Whether and at what level a skill is known in a KnownSkill buffer, the one place of that rule: SkillLevels asks it for a
    /// use, the systems that change a character's skills and bar whether it knows one, the UI for what it shows (the bar's
    /// cooldown length). Stateless; call it through default.
    /// </summary>
    public readonly struct KnownLevels
    {
        /// <summary>
        /// The skill's level in <paramref name="known"/>, cut into 1…MaxLevel (SkillBlob.ClampLevel): 1 for a skill not in
        /// it and for an entry never given a level (0), the maximum for a level the skill no longer has.
        /// </summary>
        public int LevelIn(DynamicBuffer<KnownSkill> known, ref SkillBlob skill)
        {
            int index = IndexOf(known, skill.Id);
            return index >= 0 ? skill.ClampLevel(known[index].Level) : 1;
        }

        /// <summary>The skill's place in <paramref name="known"/>; -1 when it isn't known.</summary>
        public int IndexOf(DynamicBuffer<KnownSkill> known, ContentId skillId)
        {
            for (int i = 0; i < known.Length; i++)
            {
                if (known[i].SkillId == skillId)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
