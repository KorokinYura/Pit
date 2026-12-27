using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Rebuilds the permanent stat modifiers of characters whose PermanentStatsChanged is enabled: drops the old ones,
    /// adds the modifiers of every equipped item in slot order (an item missing from content adds nothing) and its
    /// enhancement modifiers times the instance's level, a weapon's flat attacks to HeldWeapons instead (they are its holder's
    /// base, no bonus to it), then the reached steps of every worn armor set (SetPieces),
    /// then the passive modifiers of every known skill in learning order, at the level it is known at, whose
    /// requirements the equipment meets (SkillRequirements: a passive bound to heavy armor gives nothing in a robe),
    /// marks the stats dirty and disables the flag. Effect modifiers are left alone. Only entities with equipment and a
    /// KnownSkill buffer are handled, so characters are always made by CharacterFactory.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(ApplyEffectSystem))]
    [UpdateBefore(typeof(RecalculateStatsSystem))]
    public partial struct ApplyPermanentStatsSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PermanentStatsChanged>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new ApplyJob
            {
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
                Enhancements = SystemAPI.GetComponentLookup<Enhancement>(true),
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        [WithPresent(typeof(StatsDirty))]
        private partial struct ApplyJob : IJobEntity
        {
            public BlobAssetReference<ContentBlob> Content;
            [ReadOnly]
            public ComponentLookup<Enhancement> Enhancements;

            private void Execute(DynamicBuffer<StatModifier> modifiers, ref HeldWeapons weapons, in DynamicBuffer<EquipmentSlot> equipment, in DynamicBuffer<KnownSkill> knownSkills, EnabledRefRW<PermanentStatsChanged> changed, EnabledRefRW<StatsDirty> dirty)
            {
                new StatModifierEditor(modifiers).RemovePermanentModifiers();
                var layout = default(EquipmentLayout);
                weapons = default;
                for (int slot = 0; slot < equipment.Length; slot++)
                {
                    int itemIndex = equipment[slot].IsEmpty ? -1 : Content.Value.FindItem(equipment[slot].ItemId);
                    if (itemIndex < 0)
                    {
                        continue;
                    }

                    ref var item = ref Content.Value.Items[itemIndex];
                    var weapon = new HeldWeapon { AttackSpeed = item.AttackSpeed };
                    for (int m = 0; m < item.Modifiers.Length; m++)
                    {
                        AddItemModifier(modifiers, ref weapon, item.Modifiers[m]);
                    }

                    // A fresh item has no instance, so level 0.
                    int level = Enhancements.TryGetComponent(equipment[slot].Instance, out var enhancement) ? enhancement.Level : 0;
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

                default(SetPieces).AddReachedSteps(modifiers, equipment, ref Content.Value);

                var requirements = default(SkillRequirements);
                var gear = requirements.GearOf(equipment, ref Content.Value);
                for (int s = 0; s < knownSkills.Length; s++)
                {
                    int skillIndex = Content.Value.FindSkill(knownSkills[s].SkillId);
                    if (skillIndex < 0)
                    {
                        continue;
                    }

                    ref var skill = ref Content.Value.Skills[skillIndex];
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
                }

                dirty.ValueRW = true;
                changed.ValueRW = false;
            }

            private void AddItemModifier(DynamicBuffer<StatModifier> modifiers, ref HeldWeapon weapon, StatModifier modifier)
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
}
