using Pit.Sim.Content;
using Pit.Sim.Effects;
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
        private ComponentLookup<Stunned> _stunned;
        private SkillLevels _levels;

        /// <summary>Takes the read-only lookups it needs; call in the system's OnCreate.</summary>
        public SkillUsability(ref SystemState state)
        {
            _cooldowns = state.GetBufferLookup<SkillCooldown>(true);
            _inventories = state.GetBufferLookup<InventorySlot>(true);
            _equipment = state.GetBufferLookup<EquipmentSlot>(true);
            _mana = state.GetComponentLookup<Mana>(true);
            _stunned = state.GetComponentLookup<Stunned>(true);
            _levels = new SkillLevels(ref state);
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _cooldowns.Update(ref state);
            _inventories.Update(ref state);
            _equipment.Update(ref state);
            _mana.Update(ref state);
            _stunned.Update(ref state);
            _levels.Update(ref state);
        }

        /// <summary>
        /// None when nothing refuses the use, else the first refusal: Stunned (whatever the skill), IsToggle (a toggle is
        /// switched, never used, so no order, slot or autobattle starts one), RequirementsNotMet (SkillRequirements; waiting
        /// doesn't cure it, so it comes before the cooldown), OnCooldown (a basic attack while any basic attack of the user
        /// is on cooldown: they share one), NoMana (the cost of the level the user knows the skill at; waiting cures it too),
        /// then the item's (CheckItem). A user without equipment (an enemy) holds and wears nothing; one without mana (an
        /// enemy too) pays nothing, and nor does a consumable's use, whose skill has no cost (the bake refuses one).
        /// <paramref name="itemId"/> is the consumable the use takes one of; none for a plain skill.
        /// </summary>
        public SkillUseResult Check(Entity user, ref SkillBlob skill, ContentId itemId, BlobAssetReference<ContentBlob> content, uint tick)
        {
            if (IsStunned(user))
            {
                return SkillUseResult.Stunned;
            }

            var lasting = CheckLasting(user, ref skill, content);
            if (lasting != SkillUseResult.None)
            {
                return lasting;
            }

            var cooldowns = new SkillCooldownEditor(_cooldowns[user]);
            bool isReady = skill.IsBasicAttack ? cooldowns.IsBasicAttackReady(tick, ref content.Value) : cooldowns.IsReady(skill.Id, tick);
            if (!isReady)
            {
                return SkillUseResult.OnCooldown;
            }

            var passing = CheckPassing(user, ref skill);
            return passing != SkillUseResult.None ? passing : CheckItem(user, skill.Id, itemId, content);
        }

        /// <summary>
        /// Check of a plain skill as if it were ready: None when nothing but its cooldown can refuse it now, so a user that waits
        /// will get to use it; a stunned one gets to use nothing now.
        /// </summary>
        public SkillUseResult CheckBesidesCooldown(Entity user, ref SkillBlob skill, BlobAssetReference<ContentBlob> content)
        {
            if (IsStunned(user))
            {
                return SkillUseResult.Stunned;
            }

            var lasting = CheckLasting(user, ref skill, content);
            return lasting != SkillUseResult.None ? lasting : CheckPassing(user, ref skill);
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
        /// ToggleUpkeepSystem), so a stunned unit's stance stays on. The gear is read only for a skill that needs a type, so the
        /// skills of most checks cost nothing more.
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

        /// <summary>A character that is in no location is no unit, so it has no stun to ask for.</summary>
        private bool IsStunned(Entity user)
        {
            return _stunned.HasComponent(user) && _stunned.IsComponentEnabled(user);
        }

        /// <summary>The refusals waiting doesn't cure: IsToggle, then RequirementsNotMet.</summary>
        private SkillUseResult CheckLasting(Entity user, ref SkillBlob skill, BlobAssetReference<ContentBlob> content)
        {
            if (skill.IsToggle)
            {
                return SkillUseResult.IsToggle;
            }

            return AreRequirementsMet(user, ref skill, content) ? SkillUseResult.None : SkillUseResult.RequirementsNotMet;
        }

        /// <summary>
        /// The refusals waiting may cure, asked after the cooldown: NoMana, without the mana of the level the user knows the skill
        /// at (a user without mana pays nothing).
        /// </summary>
        private SkillUseResult CheckPassing(Entity user, ref SkillBlob skill)
        {
            bool isShort = _mana.TryGetComponent(user, out var mana) && !skill.AtLevel(_levels.LevelOf(user, ref skill)).IsAffordable(mana.Current);
            return isShort ? SkillUseResult.NoMana : SkillUseResult.None;
        }
    }
}
