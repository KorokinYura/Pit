using Pit.Sim.Combat;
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
    /// Rebuilds the permanent stat modifiers, the HeldWeapons and the Parry of characters whose PermanentStatsChanged is enabled: drops the
    /// old ones, adds what PermanentStats collects from the equipment, at each instance's enhancement level, and the known
    /// skills, marks the stats dirty and disables the flag. Effect modifiers are left alone. Only entities with equipment and a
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

            private void Execute(DynamicBuffer<StatModifier> modifiers, ref HeldWeapons weapons, ref Parry parry, in DynamicBuffer<EquipmentSlot> equipment, in DynamicBuffer<KnownSkill> knownSkills, EnabledRefRW<PermanentStatsChanged> changed, EnabledRefRW<StatsDirty> dirty)
            {
                new StatModifierEditor(modifiers).RemovePermanentModifiers();
                var levels = new NativeArray<int>(equipment.Length, Allocator.Temp);
                for (int slot = 0; slot < equipment.Length; slot++)
                {
                    // A fresh item has no instance, so level 0.
                    levels[slot] = Enhancements.TryGetComponent(equipment[slot].Instance, out var enhancement) ? enhancement.Level : 0;
                }

                var permanent = new NativeList<StatModifier>(Allocator.Temp);
                weapons = default(PermanentStats).Collect(equipment.AsNativeArray(), levels, knownSkills.AsNativeArray(), ref Content.Value, permanent, out parry);
                modifiers.AddRange(permanent.AsArray());
                dirty.ValueRW = true;
                changed.ValueRW = false;
            }
        }
    }
}
