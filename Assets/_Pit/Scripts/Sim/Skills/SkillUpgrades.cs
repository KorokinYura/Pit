using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// What a unit's upgrade passives add to a use of a skill: the swing start asks it once per swing (Swing.HitsLeft,
    /// Swing.ExtraAreaRadius), so an upgrade learned, or lost with the gear, mid-swing changes nothing until the next one.
    /// Whether a target is in reach never depends on it. It only reads, through KnownUpgrades. A system creates it in OnCreate
    /// and updates it at the start of every OnUpdate; pass it by ref.
    /// </summary>
    public struct SkillUpgrades
    {
        private BufferLookup<KnownSkill> _known;
        private BufferLookup<EquipmentSlot> _equipment;

        /// <summary>Takes the read-only lookups it needs; call in the system's OnCreate.</summary>
        public SkillUpgrades(ref SystemState state)
        {
            _known = state.GetBufferLookup<KnownSkill>(true);
            _equipment = state.GetBufferLookup<EquipmentSlot>(true);
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _known.Update(ref state);
            _equipment.Update(ref state);
        }

        /// <summary>
        /// The working upgrades' sum; none for a unit without KnownSkill or equipment (an enemy) and for a basic attack, which
        /// nothing upgrades.
        /// </summary>
        public SkillBonus Of(Entity user, ref SkillBlob skill, BlobAssetReference<ContentBlob> content)
        {
            if (skill.IsBasicAttack || !_known.TryGetBuffer(user, out var known) || !_equipment.TryGetBuffer(user, out var equipment))
            {
                return default;
            }

            var gear = default(SkillRequirements).GearOf(equipment, ref content.Value);
            return default(KnownUpgrades).BonusOf(skill.Id, known, gear, ref content.Value);
        }
    }
}
