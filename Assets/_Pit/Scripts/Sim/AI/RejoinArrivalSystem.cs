using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Ends the way of the members a Rejoin or a resurrection brought back, or who joined a group that is out (Rejoining), once they are with their group: a living
    /// member on its way is back when it is its group's leader (GroupLeaders falls back to it only when every living
    /// member of its group is on its way) or within regroup distance of the leader (DecisionRules.IsWithinRegroup, edge
    /// distance, as regrouping measures). Per location it fills a GroupLeaders from the tags as the tick started and
    /// collects every member that is back, and only then disables their tags, so the result never depends on iteration
    /// order. Runs after enemy decisions and before character decisions, so a member back with its group leads in that
    /// tick's decisions.
    /// While no member is on its way it costs one IsEmpty check, which scans the enabled bits of the character chunks
    /// (fine for a tag only characters carry; not a pattern for a tag thousands of enemies carry).
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup))]
    [UpdateAfter(typeof(EnemyDecisionSystem))]
    [UpdateBefore(typeof(CharacterDecisionSystem))]
    public partial struct RejoinArrivalSystem : ISystem
    {
        private EntityQuery _rejoining;
        private EntityQuery _groups;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _rejoining = SystemAPI.QueryBuilder()
                .WithAll<Rejoining, GroupMember, LocalTransform, BodyRadius, LocationId>()
                .WithDisabled<Dead>()
                .Build();
            _groups = SystemAPI.QueryBuilder().WithAll<Group, GroupMemberEntry>().Build();
            // Skips a world without living characters; enabled bits are checked in OnUpdate (guidelines 4.2).
            state.RequireForUpdate(_rejoining);
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<LocationRegistry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (_rejoining.IsEmpty)
            {
                return;
            }

            // Main-thread reads of bodies the previous tick's physics moved.
            state.CompleteDependency();

            var rules = SystemAPI.GetSingleton<DecisionRules>();
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var groupMembers = SystemAPI.GetComponentLookup<GroupMember>(true);
            var rejoining = SystemAPI.GetComponentLookup<Rejoining>();
            var groupData = SystemAPI.GetComponentLookup<Group>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var groups = _groups.ToEntityArray(Allocator.Temp);
            var leaders = new GroupLeaders(groups.Length, Allocator.Temp);
            var back = new NativeList<Entity>(8, Allocator.Temp);
            for (int index = 0; index < registry.Count; index++)
            {
                var locationEntity = registry.GetLocation(index);
                var location = locations[locationEntity];
                _rejoining.SetSharedComponentFilter(new LocationId { Index = location.Index });
                if (_rejoining.IsEmpty)
                {
                    continue;
                }

                leaders.Fill(locationEntity, location.Index, groups, groupData, entries, living, rejoining);
                var characters = _rejoining.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < characters.Length; i++)
                {
                    var character = characters[i];
                    var leader = leaders.LeaderOf(groupMembers[character].Group);
                    bool isBack = leader == character
                        || (leader != Entity.Null && rules.IsWithinRegroup(Body(character, transforms, radii).EdgeDistanceTo(Body(leader, transforms, radii))));
                    if (isBack)
                    {
                        back.Add(character);
                    }
                }

                characters.Dispose();
            }

            _rejoining.ResetFilter();
            // Written only after every member was measured: one coming back this tick changes no other's leader.
            for (int i = 0; i < back.Length; i++)
            {
                rejoining.SetComponentEnabled(back[i], false);
            }

            back.Dispose();
            leaders.Dispose();
            groups.Dispose();
        }

        private UnitBody Body(Entity unit, in ComponentLookup<LocalTransform> transforms, in ComponentLookup<BodyRadius> radii)
        {
            return new UnitBody(transforms[unit].Position.xy, radii[unit].Value);
        }
    }
}
