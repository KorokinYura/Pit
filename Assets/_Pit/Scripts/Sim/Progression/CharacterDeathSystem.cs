using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Turns dead characters into fallen members: they stop being units and lose effect modifiers, and their final stats
    /// are recalculated at once, so they can be sent or rejoin on the next tick with their real full health. Each stays
    /// in its group as fallen (Fallen, with this tick), its body lying where it died (FallenMembers.Fall), while another
    /// member of the group is alive in its location; when no member is, the whole group is back in the hub and nobody in
    /// it is fallen (FallenMembers.Raise removes the earlier bodies) or on its way back after a Rejoin (Rejoining). Level,
    /// experience and inventory are kept.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(EnemyDeathSystem))]
    public partial struct CharacterDeathSystem : ISystem
    {
        private EntityQuery _deadCharacters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deadCharacters = SystemAPI.QueryBuilder().WithAll<Character, GroupMember, Dead, StatModifier, LocalTransform, LocationId>().Build();
            state.RequireForUpdate(_deadCharacters);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<StatRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer and stats writes; the stat recalculation job uses both.
            state.CompleteDependency();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var rules = SystemAPI.GetSingleton<StatRules>();
            var groupMembers = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groupEntries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var baseStats = SystemAPI.GetComponentLookup<BaseStats>(true);
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>();
            var modifiers = SystemAPI.GetBufferLookup<StatModifier>();
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);
            var fallenMembers = new FallenMembers(commands, fallen);

            var characters = _deadCharacters.ToEntityArray(Allocator.Temp);
            var wipedGroups = new NativeHashSet<Entity>(characters.Length, Allocator.Temp);
            for (int i = 0; i < characters.Length; i++)
            {
                var character = characters[i];
                // Where it died, read before its unit components go.
                float2 position = transforms[character].Position.xy;
                int locationIndex = state.EntityManager.GetSharedComponent<LocationId>(character).Index;
                units.RemoveUnitComponents(character);
                var characterModifiers = modifiers[character];
                new StatModifierEditor(characterModifiers).RemoveEffectModifiers();
                finalStats[character] = new FinalStats { Value = rules.CalculateFinalStats(baseStats[character].Value, characterModifiers) };

                var group = groupMembers[character].Group;
                if (!groupEntries.HasBuffer(group))
                {
                    continue;
                }

                var members = groupEntries[group];
                if (!HasLivingMember(members, living))
                {
                    wipedGroups.Add(group);
                    continue;
                }

                fallenMembers.Fall(character, tick, locationIndex, position);
            }

            // Members of a wiped group that died in this tick never fell (no living member was left), so only those
            // fallen in earlier ticks have bodies to remove.
            foreach (var group in wipedGroups)
            {
                var members = groupEntries[group];
                for (int m = 0; m < members.Length; m++)
                {
                    if (fallen.IsComponentEnabled(members[m].Character))
                    {
                        fallenMembers.Raise(members[m].Character);
                    }

                    // The members dying now never fell, so Fall did not end their way back.
                    commands.SetComponentEnabled<Rejoining>(members[m].Character, false);
                }

                commands.SetComponent(group, new Group { Location = Entity.Null });
            }

            characters.Dispose();
            wipedGroups.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Whether a member is still a living unit (LivingUnits): dead members of this tick are units with Dead enabled
        /// until the command buffer plays back, fallen members are no units at all.
        /// </summary>
        private bool HasLivingMember(DynamicBuffer<GroupMemberEntry> members, in LivingUnits living)
        {
            for (int m = 0; m < members.Length; m++)
            {
                if (living.IsAlive(members[m].Character))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
