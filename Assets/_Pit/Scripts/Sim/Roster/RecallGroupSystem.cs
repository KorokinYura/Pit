using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Brings a group back to the hub instantly: members stop being units, lose modifiers from active effects
    /// (permanent ones stay) and get their stats recalculated. The group itself is kept.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SendGroupSystem))]
    public partial struct RecallGroupSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<RecallGroupRequest>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var modifiers = SystemAPI.GetBufferLookup<StatModifier>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var units = new UnitFactory(commands);

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<RecallGroupRequest>>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                var group = request.ValueRO.Group;
                if (!groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (groups[group].Location == Entity.Null)
                {
                    rejections.Reject("Group is already in the hub.");
                    continue;
                }

                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    var character = members[i].Character;
                    units.RemoveUnitComponents(character);
                    RemoveEffectModifiers(modifiers[character]);
                    commands.SetComponentEnabled<StatsDirty>(character, true);
                }

                commands.SetComponent(group, new Group { Location = Entity.Null });
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void RemoveEffectModifiers(DynamicBuffer<StatModifier> modifiers)
        {
            for (int i = modifiers.Length - 1; i >= 0; i--)
            {
                if (!modifiers[i].SourceEffectId.IsNone)
                {
                    modifiers.RemoveAt(i);
                }
            }
        }
    }
}
