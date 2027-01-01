using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// The level a use of a skill counts at, the one reader of it: the swing start asks it once per swing (Swing.Level), and
    /// what the swing lands, cools down and applies follows from that level; SkillUsability asks it for the mana cost on every
    /// check of a ready skill whose user has mana; hand use and autobattle ask it for the level a buff would land at
    /// (ExclusiveEffects). It only reads the KnownSkill buffer, through KnownLevels. A system creates it in OnCreate and
    /// updates it at the start of every OnUpdate; pass it by ref.
    /// </summary>
    public struct SkillLevels
    {
        private BufferLookup<KnownSkill> _known;

        /// <summary>Takes the read-only lookup it needs; call in the system's OnCreate.</summary>
        public SkillLevels(ref SystemState state)
        {
            _known = state.GetBufferLookup<KnownSkill>(true);
        }

        /// <summary>Brings the lookup up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _known.Update(ref state);
        }

        /// <summary>
        /// The level the unit knows the skill at, always within 1…the skill's MaxLevel (KnownLevels); 1 for a unit without
        /// KnownSkill (an enemy, whose skills count as level 1), for its basic attack (never a known skill), for a skill it
        /// doesn't know and for an entry never given a level.
        /// </summary>
        public int LevelOf(Entity unit, ref SkillBlob skill)
        {
            return _known.TryGetBuffer(unit, out var known) ? default(KnownLevels).LevelIn(known, ref skill) : 1;
        }

        /// <summary>Whether the unit knows the skill, at any level; false for a unit without KnownSkill (an enemy).</summary>
        public bool Knows(Entity unit, ContentId skillId)
        {
            return _known.TryGetBuffer(unit, out var known) && default(KnownLevels).IndexOf(known, skillId) >= 0;
        }

        /// <summary>
        /// The level a use counts at: with <paramref name="itemId"/> (a consumable used up) its item's EffectPriority, the
        /// priority of its buff among exclusive effects (its use skill keeps one level, so its values stay level 1's,
        /// SkillBlob.AtLevel); 1 for an item gone from content; without an item, LevelOf.
        /// </summary>
        public int LevelOfUse(Entity unit, ref SkillBlob skill, ContentId itemId, ref ContentBlob content)
        {
            if (itemId.IsNone)
            {
                return LevelOf(unit, ref skill);
            }

            int itemIndex = content.FindItem(itemId);
            return itemIndex >= 0 ? content.Items[itemIndex].EffectPriority : 1;
        }
    }
}
