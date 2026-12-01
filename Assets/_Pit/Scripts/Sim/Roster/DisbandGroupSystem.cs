using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>Disbands a group that is in the hub: members return to the pool and the group is destroyed.</summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(CreateGroupSystem))]
    public partial struct DisbandGroupSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<DisbandGroupRequest>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<DisbandGroupRequest>>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                var group = request.ValueRO.Group;
                if (!groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (groups[group].Location != Entity.Null)
                {
                    rejections.Reject("Recall the group before disbanding it.");
                    continue;
                }

                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    commands.SetComponent(members[i].Character, new GroupMember { Group = Entity.Null });
                }

                commands.DestroyEntity(group);
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
