using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Progression;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Ends the runs that BossRuns begins. A run's end is set SimConfig.BossRunLootTicks after its enemies are all dead, and
    /// BossRunWipeTicks after nobody of the group lives, is getting up or is about to (a ReviveRequest waits); the sooner holds. In
    /// that tick it sends a group that came through a passage, with somebody alive, back there (LeaveRunRequest), and asks for any
    /// other's recall, at once or as soon as the hub is open. Once the group is elsewhere, by whatever way,
    /// everything that is left there goes in the same tick, the enemies without a slot too, and the location waits for the next
    /// entry. After the tick's deaths, so that a boss and a last member who die in one tick end the run once.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(CharacterDeathSystem))]
    [UpdateBefore(typeof(LevelUpSystem))]
    public partial struct BossRunSystem : ISystem
    {
        private EntityQuery _runs;
        private EntityQuery _leftovers;
        private EntityQuery _revives;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _runs = SystemAPI.QueryBuilder().WithAll<BossRun, Location>().Build();
            // What FreezeLocationsSystem holds still; a group that leaves takes its bodies along.
            _leftovers = SystemAPI.QueryBuilder().WithAll<LocationId>().WithAny<EnemyUnit, GroundItem, Projectile>().Build();
            _revives = SystemAPI.QueryBuilder().WithAll<ReviveRequest>().Build();
            state.RequireForUpdate(_runs);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocations>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (_runs.IsEmpty)
            {
                return;
            }

            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var config = SystemAPI.GetSingleton<SimConfig>();
            bool isHubOpen = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true)).IsHubOpen(ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var members = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var bodies = SystemAPI.GetComponentLookup<FallenBody>(true);
            var seenSlots = SystemAPI.GetBufferLookup<SpawnSlotState>(true);
            var slots = SystemAPI.GetBufferLookup<SpawnSlotState>();
            var revives = _revives.ToComponentDataArray<ReviveRequest>(Allocator.Temp);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (begun, location, entity) in SystemAPI.Query<RefRO<BossRun>, RefRO<Location>>().WithEntityAccess())
            {
                var run = begun.ValueRO;
                if (!groups.TryGetComponent(run.Group, out var place) || place.Location != entity)
                {
                    Empty(location.ValueRO.Index, slots[entity], commands);
                    commands.SetComponentEnabled<BossRun>(entity, false);
                    continue;
                }

                uint end = run.EndTick;
                bool hasLiving = HasLiving(members[run.Group], fallen, bodies, revives);
                if (!hasLiving)
                {
                    uint wipeEnd = tick + (uint)config.BossRunWipeTicks;
                    end = end == 0 ? wipeEnd : math.min(end, wipeEnd);
                }
                else if (end == 0 && AreAllDead(seenSlots[entity]))
                {
                    end = tick + (uint)config.BossRunLootTicks;
                }

                if (end != run.EndTick)
                {
                    run.EndTick = end;
                    commands.SetComponent(entity, run);
                }

                if (end == 0 || tick < end)
                {
                    continue;
                }

                if (hasLiving && run.ReturnIndex != BossRun.FromHub)
                {
                    commands.AddComponent(commands.CreateEntity(), new LeaveRunRequest { Group = run.Group });
                }
                else if (isHubOpen)
                {
                    // Asked for only when it can be done: a refusal each tick would reach the player.
                    commands.AddComponent(commands.CreateEntity(), new RecallGroupRequest { Group = run.Group });
                }
            }

            revives.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void Empty(int locationIndex, DynamicBuffer<SpawnSlotState> slots, EntityCommandBuffer commands)
        {
            _leftovers.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            var leftovers = _leftovers.ToEntityArray(Allocator.Temp);
            commands.DestroyEntity(leftovers);
            leftovers.Dispose();
            _leftovers.ResetFilter();
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new SpawnSlotState { Zone = slots[i].Zone, RespawnTick = SpawnSlotState.Never };
            }
        }

        /// <summary>Whether a member lives, is getting up or has a raise waiting for the next tick.</summary>
        private bool HasLiving(DynamicBuffer<GroupMemberEntry> members, in ComponentLookup<Fallen> fallen, in ComponentLookup<FallenBody> bodies, in NativeArray<ReviveRequest> revives)
        {
            for (int i = 0; i < members.Length; i++)
            {
                var character = members[i].Character;
                if (!fallen.IsComponentEnabled(character) || (bodies.TryGetComponent(fallen[character].Body, out var body) && body.IsRising))
                {
                    return true;
                }

                for (int r = 0; r < revives.Length; r++)
                {
                    if (revives[r].Character == character)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Every slot's enemy has come and died: a death leaves the slot waiting for ever, and a new run's are due.</summary>
        private bool AreAllDead(DynamicBuffer<SpawnSlotState> slots)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].AliveEnemy != Entity.Null || slots[i].RespawnTick != SpawnSlotState.Never)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
