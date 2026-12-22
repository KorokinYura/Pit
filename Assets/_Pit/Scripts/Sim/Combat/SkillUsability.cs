using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Whether a unit can use a skill now, the one place of that rule: the swing start, autobattle, hand use and enemies
    /// all ask it, so a new condition on using a skill goes here and never into a caller. What switches and works a toggle
    /// asks its requirements part alone (AreRequirementsMet). It only reads; what it reads is current, also when the asking
    /// system wrote it earlier in the same update through a lookup of its own.
    /// Not asked here: whether the unit swings and whether the skill exists (the callers), and whether the skill reaches a
    /// target (SkillHits). A system creates it in OnCreate and updates it at the start of every OnUpdate; pass it by ref.
    /// </summary>
    public struct SkillUsability
    {
        private BufferLookup<SkillCooldown> _cooldowns;
        private BufferLookup<InventorySlot> _inventories;
        private BufferLookup<EquipmentSlot> _equipment;
        private ComponentLookup<Mana> _mana;
        private SkillLevels _levels;

        /// <summary>Takes the read-only lookups it needs; call in the system's OnCreate.</summary>
        public SkillUsability(ref SystemState state)
        {
            _cooldowns = state.GetBufferLookup<SkillCooldown>(true);
            _inventories = state.GetBufferLookup<InventorySlot>(true);
            _equipment = state.GetBufferLookup<EquipmentSlot>(true);
            _mana = state.GetComponentLookup<Mana>(true);
            _levels = new SkillLevels(ref state);
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _cooldowns.Update(ref state);
            _inventories.Update(ref state);
            _equipment.Update(ref state);
            _mana.Update(ref state);
            _levels.Update(ref state);
        }

        /// <summary>
        /// None when nothing refuses the use, else the first refusal: IsToggle (a toggle is switched, never used, so no order,
        /// slot or autobattle starts one), RequirementsNotMet (SkillRequirements; waiting doesn't cure it, so it comes before the
        /// cooldown), OnCooldown (a basic attack while any basic attack of the user is on cooldown: they share one), NoMana
        /// (the cost of the level the user knows the skill at; waiting cures it too), then the item's (CheckItem).
        /// A user without equipment (an enemy) holds and wears nothing; one without mana (an enemy too) pays nothing, and nor
        /// does a consumable's use, whose skill has no cost (the bake refuses one). <paramref name="itemId"/> is the
        /// consumable the use takes one of; none for a plain skill.
        /// </summary>
        public SkillUseResult Check(Entity user, ref SkillBlob skill, ContentId itemId, BlobAssetReference<ContentBlob> content, uint tick)
        {
            if (skill.IsToggle)
            {
                return SkillUseResult.IsToggle;
            }

            if (!AreRequirementsMet(user, ref skill, content))
            {
                return SkillUseResult.RequirementsNotMet;
            }

            var cooldowns = new SkillCooldownEditor(_cooldowns[user]);
            bool isReady = skill.IsBasicAttack ? cooldowns.IsBasicAttackReady(tick, ref content.Value) : cooldowns.IsReady(skill.Id, tick);
            if (!isReady)
            {
                return SkillUseResult.OnCooldown;
            }

            if (_mana.TryGetComponent(user, out var mana) && !skill.AtLevel(_levels.LevelOf(user, ref skill)).IsAffordable(mana.Current))
            {
                return SkillUseResult.NoMana;
            }

            return CheckItem(user, skill.Id, itemId, content);
        }

        /// <summary>
        /// The item's part of Check, for a caller that asks for the item first: None without an item or when the user holds
        /// one, InvalidTarget when the item's use skill is not <paramref name="skillId"/> (so a potion is never spent on
        /// another skill), NoItem when the user holds none.
        /// </summary>
        public SkillUseResult CheckItem(Entity user, ContentId skillId, ContentId itemId, BlobAssetReference<ContentBlob> content)
        {
            if (itemId.IsNone)
            {
                return SkillUseResult.None;
            }

            if (content.Value.UsedSkill(default, itemId) != skillId)
            {
                return SkillUseResult.InvalidTarget;
            }

            bool isHeld = _inventories.TryGetBuffer(user, out var slots) && new InventoryEditor(slots, content).CountOf(itemId) > 0;
            return isHeld ? SkillUseResult.None : SkillUseResult.NoItem;
        }

        /// <summary>
        /// The weapon and armor part of Check (SkillRequirements), asked alone for a toggle (SwitchToggleSystem,
        /// ToggleUpkeepSystem). The gear is read only for a skill that needs a type, so the skills of most checks cost nothing
        /// more.
        /// </summary>
        public bool AreRequirementsMet(Entity user, ref SkillBlob skill, BlobAssetReference<ContentBlob> content)
        {
            var requirements = default(SkillRequirements);
            if (!requirements.IsBound(ref skill))
            {
                return true;
            }

            var gear = _equipment.TryGetBuffer(user, out var equipment) ? requirements.GearOf(equipment, ref content.Value) : default;
            return requirements.AreMet(ref skill, gear);
        }
    }
}
