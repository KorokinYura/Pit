using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Sends dead characters back to the hub: they stop being units and lose effect modifiers, and their final stats are
    /// recalculated at once, so they can be sent or rejoin on the next tick with their real full health. Each stays in its
    /// group as fallen (Fallen, with this tick) while another member of the group is alive in a location; when no member
    /// is, the whole group is back in the hub and nobody in it is fallen. Level, experience and inventory are kept.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(EnemyDeathSystem))]
    public partial struct CharacterDeathSystem : ISystem
    {
        private EntityQuery _deadCharacters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deadCharacters = SystemAPI.QueryBuilder().WithAll<Character, GroupMember, Dead, StatModifier>().Build();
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
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);

            var characters = _deadCharacters.ToEntityArray(Allocator.Temp);
            var wipedGroups = new NativeHashSet<Entity>(characters.Length, Allocator.Temp);
            for (int i = 0; i < characters.Length; i++)
            {
                var character = characters[i];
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

                commands.SetComponent(character, new Fallen { Tick = tick });
                commands.SetComponentEnabled<Fallen>(character, true);
            }

            foreach (var group in wipedGroups)
            {
                var members = groupEntries[group];
                for (int m = 0; m < members.Length; m++)
                {
                    commands.SetComponentEnabled<Fallen>(members[m].Character, false);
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
