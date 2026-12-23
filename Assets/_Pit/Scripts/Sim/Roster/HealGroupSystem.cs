#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// A test tool, only in the editor and development builds: makes a group that is in a location whole. Every living
    /// member gets its full health and mana (its effects stay) and every fallen one is raised as RejoinGroupSystem raises it
    /// (RejoinRaise), without waiting for SimConfig.RejoinDelayTicks. Rejected: a missing group, one in the hub, a group
    /// whose members are all alive at full health and mana, and a second request for a group this tick. It has Rejoin's slot: right
    /// after it, so a member Rejoin raised this tick is found up, and before every later command of the tick (ReviveSystem
    /// comes next, so a heal ends a rise as a Rejoin does). Requests are handled in group PersistentId order.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RejoinGroupSystem))]
    [UpdateBefore(typeof(ReviveSystem))]
    public partial struct HealGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<HealGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread health and mana writes; the stat recalculation job writes them too.
            state.CompleteDependency();
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var healths = SystemAPI.GetComponentLookup<Health>();
            var manas = SystemAPI.GetComponentLookup<Mana>();
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var formation = new EntryFormation(
                SystemAPI.GetSingleton<ContentDatabase>().Blob,
                new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>()),
                new UnitFactory(commands),
                SystemAPI.GetComponentLookup<Character>(true),
                finalStats,
                SystemAPI.GetSingleton<MovementRules>().FormationGap);
            var raise = new RejoinRaise(commands, formation, new FallenMembers(commands, fallen), SystemAPI.GetBufferLookup<ActiveToggle>(true), SystemAPI.GetBufferLookup<ActiveToggle>());

            var requests = _requests.ToComponentDataArray<HealGroupRequest>(Allocator.Temp);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, 0, i, persistentIds);
            }

            keys.Sort();
            // The Fallen lookup shows the state before this tick's raises play back.
            var healed = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            var raised = new NativeList<Entity>(8, Allocator.Temp);
            for (int k = 0; k < keys.Length; k++)
            {
                var group = requests[keys[k].Index].Group;
                if (!groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (healed.Contains(group))
                {
                    rejections.Reject("Group already healed this tick.");
                    continue;
                }

                var locationEntity = groups[group].Location;
                if (!locations.HasComponent(locationEntity))
                {
                    rejections.Reject(TestToolRefusals.GroupInVillage);
                    continue;
                }

                raised.Clear();
                bool anyLacks = false;
                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    var character = members[i].Character;
                    if (fallen.IsComponentEnabled(character))
                    {
                        raised.Add(character);
                        continue;
                    }

                    if (!living.IsAlive(character))
                    {
                        continue;
                    }

                    var stats = finalStats[character].Value;
                    if (healths[character].Current < stats.MaxHp)
                    {
                        healths[character] = new Health { Current = stats.MaxHp };
                        anyLacks = true;
                    }

                    if (manas[character].Current < stats.MaxMana)
                    {
                        manas[character] = new Mana { Current = stats.MaxMana };
                        anyLacks = true;
                    }
                }

                if (!anyLacks && raised.Length == 0)
                {
                    rejections.Reject(TestToolRefusals.EveryoneWhole);
                    continue;
                }

                if (raised.Length > 0)
                {
                    raise.Raise(raised.AsArray(), locations[locationEntity]);
                }

                healed.Add(group);
            }

            requests.Dispose();
            keys.Dispose();
            healed.Dispose();
            raised.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
#endif
