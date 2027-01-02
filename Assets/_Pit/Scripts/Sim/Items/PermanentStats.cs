using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Mathematics;

namespace Pit.Sim.Items
{
    /// <summary>
    /// What a character's equipment and known skills give for as long as it has them, the one place of that rule: the modifiers of
    /// every equipped item in slot order (an item missing from content adds nothing) and its enhancement modifiers times its
    /// level, a weapon's flat attacks to its hand instead (they are its holder's base, no bonus to it), then the reached steps of
    /// every worn armor set (SetPieces), then the passive modifiers of every known skill in learning order, at the level it is
    /// known at, whose requirements the equipment meets (SkillRequirements: a passive bound to heavy armor gives nothing in a robe).
    /// Those passives' chances to parry and to strike back add up beside the modifiers (Parry).
    /// </summary>
    public readonly struct PermanentStats
    {
        /// <summary>Adds the modifiers and returns what the hands hold.</summary>
        /// <param name="parry">The chances of the passives that work with this equipment.</param>
        /// <param name="levels">Each slot's enhancement level; a slot past its end has none.</param>
        public HeldWeapons Collect(NativeArray<EquipmentSlot> equipment, NativeArray<int> levels, NativeArray<KnownSkill> knownSkills, ref ContentBlob content, NativeList<StatModifier> modifiers, out Parry parry)
        {
            var weapons = AddItems(equipment, levels, ref content, modifiers);
            default(SetPieces).AddReachedSteps(modifiers, equipment, ref content);
            parry = AddPassives(equipment, knownSkills, ref content, modifiers);
            return weapons;
        }

        private HeldWeapons AddItems(NativeArray<EquipmentSlot> equipment, NativeArray<int> levels, ref ContentBlob content, NativeList<StatModifier> modifiers)
        {
            var layout = default(EquipmentLayout);
            var weapons = default(HeldWeapons);
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                int itemIndex = equipment[slot].IsEmpty ? -1 : content.FindItem(equipment[slot].ItemId);
                if (itemIndex < 0)
                {
                    continue;
                }

                ref var item = ref content.Items[itemIndex];
                var weapon = new HeldWeapon { AttackSpeed = item.AttackSpeed };
                for (int m = 0; m < item.Modifiers.Length; m++)
                {
                    AddItemModifier(modifiers, ref weapon, item.Modifiers[m]);
                }

                int level = slot < levels.Length ? levels[slot] : 0;
                for (int m = 0; level > 0 && m < item.EnhancementModifiers.Length; m++)
                {
                    AddItemModifier(modifiers, ref weapon, default(EnhancementGain).CalculateEnhancedModifier(item.EnhancementModifiers[m], level));
                }

                if (layout.KindAt(slot) == EquipmentSlotKind.MainHand)
                {
                    weapons.MainHand = weapon;
                }
                else if (layout.KindAt(slot) == EquipmentSlotKind.OffHand)
                {
                    weapons.OffHand = weapon;
                }
            }

            return weapons;
        }

        private Parry AddPassives(NativeArray<EquipmentSlot> equipment, NativeArray<KnownSkill> knownSkills, ref ContentBlob content, NativeList<StatModifier> modifiers)
        {
            var requirements = default(SkillRequirements);
            var gear = requirements.GearOf(equipment, ref content);
            var parry = default(Parry);
            for (int s = 0; s < knownSkills.Length; s++)
            {
                int skillIndex = content.FindSkill(knownSkills[s].SkillId);
                if (skillIndex < 0)
                {
                    continue;
                }

                ref var skill = ref content.Skills[skillIndex];
                if (!requirements.AreMet(ref skill, gear))
                {
                    continue;
                }

                // AtLevel reads an entry never given a level (0) as level 1, as SkillLevels does.
                ref var passive = ref skill.AtLevel(knownSkills[s].Level).PassiveModifiers;
                for (int m = 0; m < passive.Length; m++)
                {
                    modifiers.Add(passive[m]);
                }

                parry.ChancePermille = math.min(parry.ChancePermille + skill.ParryChancePermille, Parry.MaxPermille);
                parry.CounterPermille = math.min(parry.CounterPermille + skill.CounterChancePermille, Parry.MaxPermille);
            }

            return parry;
        }

        private void AddItemModifier(NativeList<StatModifier> modifiers, ref HeldWeapon weapon, StatModifier modifier)
        {
            if (weapon.IsWeapon && modifier.Stat == StatType.Attack)
            {
                weapon.Attack += modifier.Flat;
                modifier.Flat = 0;
            }
            else if (weapon.IsWeapon && modifier.Stat == StatType.MagicAttack)
            {
                weapon.MagicAttack += modifier.Flat;
                modifier.Flat = 0;
            }

            if (modifier.Flat != 0 || modifier.Percent != 0)
            {
                modifiers.Add(modifier);
            }
        }
    }
}
