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
    /// Sends dead characters back to the pool (spec 5.2): they stop being units, lose effect modifiers and leave their
    /// group; a group left without members is back in no location. Level, experience and inventory are kept.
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
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; the stat recalculation job reads modifiers.
            state.CompleteDependency();
            var groupEntries = SystemAPI.GetBufferLookup<GroupMemberEntry>();
            var modifiers = SystemAPI.GetBufferLookup<StatModifier>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);

            var characters = _deadCharacters.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < characters.Length; i++)
            {
                var character = characters[i];
                units.RemoveUnitComponents(character);
                new StatModifierEditor(modifiers[character]).RemoveEffectModifiers();
                commands.SetComponentEnabled<StatsDirty>(character, true);

                var group = SystemAPI.GetComponent<GroupMember>(character).Group;
                commands.SetComponent(character, new GroupMember { Group = Entity.Null });
                if (!groupEntries.HasBuffer(group))
                {
                    continue;
                }

                var members = groupEntries[group];
                RemoveMember(members, character);
                if (members.Length == 0)
                {
                    commands.SetComponent(group, new Group { Location = Entity.Null });
                }
            }

            characters.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void RemoveMember(DynamicBuffer<GroupMemberEntry> members, Entity character)
        {
            for (int i = members.Length - 1; i >= 0; i--)
            {
                if (members[i].Character == character)
                {
                    members.RemoveAt(i);
                }
            }
        }
    }
}
