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
    /// Brings the fallen members of a group that is in a location back to life there: each one fallen for at least
    /// SimConfig.RejoinDelayTicks becomes a unit placed in formation around the entry point with full health, as a sent
    /// group arrives, its body gone, and starts on its way back to its group (RejoinRaise; the way back is Rejoining,
    /// ended by RejoinArrivalSystem), so it does not lead before it is back; in a group with nobody
    /// alive (a wiped group lies in its location until Recall) the first of them leads at once (GroupLeaders). Members
    /// fallen more recently stay fallen. Rejected when the group is in the hub or in a boss location, has no fallen
    /// member or none past the delay. Runs after sends, recalls and passages (UsePassageSystem), so it sees where their groups ended up, and before every other command of
    /// the tick (ObserveGroupSystem comes right after it), so hub-only commands see the rejoined members out in the
    /// location and nothing changes their stats before they arrive with full health. Requests are handled in group
    /// PersistentId order; a second request for a group this tick is rejected.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(UsePassageSystem))]
    public partial struct RejoinGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<RejoinGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            int delay = SystemAPI.GetSingleton<SimConfig>().RejoinDelayTicks;
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var bossRuns = SystemAPI.GetComponentLookup<BossRun>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var formation = new EntryFormation(
                SystemAPI.GetSingleton<ContentDatabase>().Blob,
                new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>()),
                new UnitFactory(commands),
                SystemAPI.GetComponentLookup<Character>(true),
                SystemAPI.GetComponentLookup<FinalStats>(true),
                SystemAPI.GetSingleton<MovementRules>().FormationGap);
            var raise = new RejoinRaise(commands, formation, new FallenMembers(commands, fallen), SystemAPI.GetBufferLookup<ActiveToggle>(true), SystemAPI.GetBufferLookup<ActiveToggle>());

            var requests = _requests.ToComponentDataArray<RejoinGroupRequest>(Allocator.Temp);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, 0, i, persistentIds);
            }

            keys.Sort();
            // The lookups show the state before this tick's rejoins play back.
            var rejoined = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            var arriving = new NativeList<Entity>(8, Allocator.Temp);
            for (int k = 0; k < keys.Length; k++)
            {
                var group = requests[keys[k].Index].Group;
                if (!groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (rejoined.Contains(group))
                {
                    rejections.Reject("Group already rejoined this tick.");
                    continue;
                }

                var locationEntity = groups[group].Location;
                if (!locations.HasComponent(locationEntity))
                {
                    rejections.Reject("Group is in the village; send it instead.");
                    continue;
                }

                if (bossRuns.HasComponent(locationEntity))
                {
                    rejections.Reject(LocationRefusals.NoRejoinInDen);
                    continue;
                }

                arriving.Clear();
                bool hasFallen = false;
                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    var character = members[i].Character;
                    if (!fallen.IsComponentEnabled(character))
                    {
                        continue;
                    }

                    hasFallen = true;
                    if (fallen[character].IsPastRejoinDelay(tick, delay))
                    {
                        arriving.Add(character);
                    }
                }

                if (!hasFallen)
                {
                    rejections.Reject("Group has no fallen member.");
                    continue;
                }

                if (arriving.Length == 0)
                {
                    rejections.Reject("No fallen member is ready to rejoin yet.");
                    continue;
                }

                raise.Raise(arriving.AsArray(), locations[locationEntity]);
                rejoined.Add(group);
            }

            requests.Dispose();
            keys.Dispose();
            rejoined.Dispose();
            arriving.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
