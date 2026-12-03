using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Creates a group in the hub from pool characters. Rejected when a character is missing or already in a
    /// group, or when the characters in groups would exceed the ActiveCharacterLimit.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(HireCharacterSystem))]
    public partial struct CreateGroupSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<CreateGroupRequest>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<ActiveCharacterLimit>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            int limit = SystemAPI.GetSingleton<ActiveCharacterLimit>().Value;
            var ids = SystemAPI.GetSingletonRW<PersistentIdAllocator>();
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            int activeCount = 0;
            foreach (var member in SystemAPI.Query<RefRO<GroupMember>>().WithAll<Character>())
            {
                if (member.ValueRO.Group != Entity.Null)
                {
                    activeCount++;
                }
            }

            // Characters placed into groups by earlier requests in this same tick.
            var assigned = new NativeHashSet<Entity>(8, Allocator.Temp);
            foreach (var (requested, requestEntity) in SystemAPI.Query<DynamicBuffer<CreateGroupRequestMember>>().WithAll<CreateGroupRequest>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                if (!CanForm(requested, members, assigned, out var reason))
                {
                    rejections.Reject(reason);
                    continue;
                }

                if (activeCount + requested.Length > limit)
                {
                    rejections.Reject("Too many active characters.");
                    continue;
                }

                var group = commands.CreateEntity();
                commands.AddComponent(group, new PersistentId { Value = ids.ValueRW.Allocate() });
                commands.AddComponent(group, new Group { Location = Entity.Null });
                var entries = commands.AddBuffer<GroupMemberEntry>(group);
                for (int i = 0; i < requested.Length; i++)
                {
                    var character = requested[i].Character;
                    entries.Add(new GroupMemberEntry { Character = character });
                    commands.SetComponent(character, new GroupMember { Group = group });
                    assigned.Add(character);
                }

                activeCount += requested.Length;
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
            assigned.Dispose();
        }

        private bool CanForm(DynamicBuffer<CreateGroupRequestMember> requested, ComponentLookup<GroupMember> members, NativeHashSet<Entity> assigned, out FixedString128Bytes reason)
        {
            reason = default;
            if (requested.Length == 0)
            {
                reason = "A group needs at least one character.";
                return false;
            }

            for (int i = 0; i < requested.Length; i++)
            {
                var character = requested[i].Character;
                if (!members.HasComponent(character))
                {
                    reason = "Character does not exist.";
                    return false;
                }

                if (members[character].Group != Entity.Null || assigned.Contains(character))
                {
                    reason = "Character is already in a group.";
                    return false;
                }

                for (int j = 0; j < i; j++)
                {
                    if (requested[j].Character == character)
                    {
                        reason = "Character is listed twice.";
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
