using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sends a group from the hub into a location instantly: each member becomes a unit placed in formation around
    /// the location's entry point, with full health.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(DisbandGroupSystem))]
    public partial struct SendGroupSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SendGroupRequest>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var units = new UnitFactory(commands);

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<SendGroupRequest>>().WithEntityAccess())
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
                    rejections.Reject("Group is already in a location.");
                    continue;
                }

                // Members who died left the group; an empty group has nobody to send.
                if (entries[group].Length == 0)
                {
                    rejections.Reject("Group has no members.");
                    continue;
                }

                if (!registry.TryFindLocation(request.ValueRO.LocationId, locations, out var locationEntity))
                {
                    rejections.Reject("Unknown location.");
                    continue;
                }

                var location = locations[locationEntity];
                var map = new NavGridView(content, location.ContentIndex, location.Origin);
                var entry = location.Origin + content.Value.Locations[location.ContentIndex].EntryPosition;
                var members = entries[group];
                for (int k = 0; k < members.Length; k++)
                {
                    var character = members[k].Character;
                    ref var characterClass = ref content.Value.Classes[content.Value.FindClass(characters[character].ClassId)];
                    var position = PlaceInFormation(map, entry, k);
                    var collider = colliders.GetUnitSphere(characterClass.BodyRadius, TeamKind.Players);
                    units.AddUnitComponents(character, location.Index, position, entry, TeamKind.Players, characterClass.BodyRadius, collider, finalStats[character].Value.MaxHp);
                }

                commands.SetComponent(group, new Group { Location = locationEntity });
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Entry point plus the k-th formation offset; an offset on a wall falls back to the nearest walkable cell center.</summary>
        private float2 PlaceInFormation(in NavGridView map, float2 entry, int memberIndex)
        {
            var position = entry + FormationOffset(memberIndex);
            var cell = map.ToCell(position);
            if (map.IsWalkable(cell))
            {
                return position;
            }

            return map.TryFindWalkableCellNear(cell, out var walkableCell) ? map.ToWorld(walkableCell) : entry;
        }

        private float2 FormationOffset(int memberIndex)
        {
            switch (memberIndex % 8)
            {
                case 0: return new float2(0f, 0f);
                case 1: return new float2(-0.8f, 0f);
                case 2: return new float2(0f, -0.8f);
                case 3: return new float2(-0.8f, -0.8f);
                case 4: return new float2(0.8f, 0f);
                case 5: return new float2(0f, 0.8f);
                case 6: return new float2(0.8f, 0.8f);
                default: return new float2(-0.8f, 0.8f);
            }
        }
    }
}
