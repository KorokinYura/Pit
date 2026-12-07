using System;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Applies the tick's heals, then its damage. Heals restore living targets up to their MaxHp. Damage is subtracted
    /// from living targets (never below 0) and remembers who dealt it, so the kill can be credited. Each kind is handled
    /// in a stable order (see OrderDamage): per target, requests with a source first, then those without one, so a living
    /// attacker's blow takes a kill that sourceless damage over time would also make in the same tick. Once a target's
    /// health reaches 0, later requests are ignored, so the killing blow keeps the credit. Amounts below 1 are ignored.
    /// Each applied damage request emits a HitEvent and each heal that restored at least 1 HP a HealEvent (with SimEvent,
    /// in the same order), so presentation can show the numbers. Requests are destroyed.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(RecalculateStatsSystem))]
    public partial struct ApplyDamageSystem : ISystem
    {
        /// <summary>The location index of an event whose target is in no location, like the hub view's: nothing draws it.</summary>
        private const int NoLocation = -1;

        private EntityQuery _requests;
        private EntityQuery _heals;
        private EntityArchetype _hitEventArchetype;
        private EntityArchetype _healEventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<DamageRequest>().Build();
            _heals = SystemAPI.QueryBuilder().WithAll<HealRequest>().Build();
            state.RequireForUpdate(SystemAPI.QueryBuilder().WithAny<DamageRequest, HealRequest>().Build());
            // An event entity is created with its whole archetype: one structural change instead of three.
            _hitEventArchetype = CreateEventArchetype<HitEvent>(ref state);
            _healEventArchetype = CreateEventArchetype<HealEvent>(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RecalculateStatsSystem's job writes Health earlier in this tick.
            state.CompleteDependency();
            var healths = SystemAPI.GetComponentLookup<Health>();
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var lastDamagedBy = SystemAPI.GetComponentLookup<LastDamagedBy>();
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            var heals = OrderHeals(persistentIds);
            for (int i = 0; i < heals.Length; i++)
            {
                var heal = heals[i];
                if (heal.Amount <= 0 || !IsAlive(heal.Target, healths, dead) || !finalStats.HasComponent(heal.Target))
                {
                    continue;
                }

                int current = healths[heal.Target].Current;
                int maxHp = finalStats[heal.Target].Value.MaxHp;
                // In long: a huge heal (CalculateHeal allows up to int.MaxValue) would overflow and heal nothing.
                long healed = math.min((long)maxHp, (long)current + heal.Amount);
                int restored = (int)(math.max(current, healed) - current);
                if (restored < 1)
                {
                    continue;
                }

                healths[heal.Target] = new Health { Current = current + restored };
                var healEvent = commands.CreateEntity(_healEventArchetype);
                commands.SetComponent(healEvent, new HealEvent
                {
                    Target = heal.Target,
                    Amount = restored,
                    LocationIndex = LocationOf(ref state, heal.Target),
                    Position = PositionOf(heal.Target, transforms),
                });
            }

            var damages = OrderDamage(persistentIds);
            for (int i = 0; i < damages.Length; i++)
            {
                var damage = damages[i];
                if (damage.Amount <= 0 || !IsAlive(damage.Target, healths, dead) || !lastDamagedBy.HasComponent(damage.Target))
                {
                    continue;
                }

                healths[damage.Target] = new Health { Current = math.max(0, healths[damage.Target].Current - damage.Amount) };
                lastDamagedBy[damage.Target] = new LastDamagedBy { Source = damage.Source };
                var hitEvent = commands.CreateEntity(_hitEventArchetype);
                commands.SetComponent(hitEvent, new HitEvent
                {
                    Target = damage.Target,
                    Source = damage.Source,
                    Amount = damage.Amount,
                    IsCritical = damage.IsCritical,
                    TargetTeam = teams.TryGetComponent(damage.Target, out var team) ? team.Value : default,
                    LocationIndex = LocationOf(ref state, damage.Target),
                    Position = PositionOf(damage.Target, transforms),
                });
            }

            heals.Dispose();
            damages.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.DestroyEntity(_heals, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Has health left and is not marked Dead (DeathSystem marks it later in the tick).</summary>
        private bool IsAlive(Entity target, ComponentLookup<Health> healths, ComponentLookup<Dead> dead)
        {
            return healths.HasComponent(target) && healths[target].Current > 0
                && dead.HasComponent(target) && !dead.IsComponentEnabled(target);
        }

        /// <summary>An event component with the SimEvent tag.</summary>
        private EntityArchetype CreateEventArchetype<T>(ref SystemState state) where T : unmanaged, IComponentData
        {
            var types = new NativeArray<ComponentType>(2, Allocator.Temp);
            types[0] = ComponentType.ReadWrite<T>();
            types[1] = ComponentType.ReadWrite<SimEvent>();
            var archetype = state.EntityManager.CreateArchetype(types);
            types.Dispose();
            return archetype;
        }

        private int LocationOf(ref SystemState state, Entity target)
        {
            return state.EntityManager.HasComponent<LocationId>(target) ? state.EntityManager.GetSharedComponent<LocationId>(target).Index : NoLocation;
        }

        private float2 PositionOf(Entity target, ComponentLookup<LocalTransform> transforms)
        {
            return transforms.TryGetComponent(target, out var transform) ? transform.Position.xy : float2.zero;
        }

        /// <summary>
        /// Damage in an order that depends only on its content (target, source, amount), never on entity indices,
        /// which are reused and would let unrelated entity churn change who gets the kill: by target id, then source id,
        /// then amount. Sources without a PersistentId (none, or already destroyed) sort after every source with one
        /// (SourcelessId), so sourceless damage comes last per target; targets are independent, so that is the same as
        /// after all damage with a source in the tick. Sourceless requests of equal amount on one target (Entity.Null or a
        /// destroyed source) may come in either order; none of them is credited, so the result is the same.
        /// </summary>
        private NativeArray<HealthChange> OrderDamage(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<DamageRequest>(Allocator.Temp);
            var ordered = new NativeArray<HealthChange>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new HealthChange(requests[i].Target, requests[i].Source, requests[i].Amount, requests[i].IsCritical, persistentIds);
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        /// <summary>Heals in the same content-derived order as damage.</summary>
        private NativeArray<HealthChange> OrderHeals(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _heals.ToComponentDataArray<HealRequest>(Allocator.Temp);
            var ordered = new NativeArray<HealthChange>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new HealthChange(requests[i].Target, requests[i].Source, requests[i].Amount, false, persistentIds);
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        /// <summary>
        /// A damage or heal request with the PersistentIds it is ordered by. Heals share the damage order, so sourceless
        /// heals sort last too; heals commute under the MaxHp clamp, so their order never changes the result. A crit sorts
        /// after an equal plain hit, so even the events of such a pair come in a content-derived order.
        /// </summary>
        private struct HealthChange : IComparable<HealthChange>
        {
            /// <summary>The source id of a request whose source has no PersistentId: after every real id.</summary>
            private const ulong SourcelessId = ulong.MaxValue;

            public ulong TargetId;
            public ulong SourceId;
            public Entity Target;
            public Entity Source;
            public int Amount;
            public bool IsCritical;

            public HealthChange(Entity target, Entity source, int amount, bool isCritical, ComponentLookup<PersistentId> persistentIds)
            {
                TargetId = persistentIds.HasComponent(target) ? persistentIds[target].Value : 0;
                SourceId = persistentIds.HasComponent(source) ? persistentIds[source].Value : SourcelessId;
                Target = target;
                Source = source;
                Amount = amount;
                IsCritical = isCritical;
            }

            public int CompareTo(HealthChange other)
            {
                int order = TargetId.CompareTo(other.TargetId);
                if (order == 0)
                {
                    order = SourceId.CompareTo(other.SourceId);
                }

                if (order == 0)
                {
                    order = Amount.CompareTo(other.Amount);
                }

                return order != 0 ? order : IsCritical.CompareTo(other.IsCritical);
            }
        }
    }
}
