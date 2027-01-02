using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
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
    /// health reaches 0, later requests are ignored, so the killing blow keeps the credit. Amounts of 0 and below are ignored,
    /// but for a parried hit's 0 (DamageRequest.IsParried): it takes nothing and nobody is remembered for it, yet it is a blow
    /// (LastBlow) and has its event.
    /// An enemy also remembers the last unit of the other side that damaged it (AttackMemory): of several in one tick the
    /// one with the highest PersistentId, the last in that order.
    /// A character remembers the tick of its last hit that was not damage over time (LastBlow).
    /// A Dummy takes the blow and loses nothing: it heals at once, so it can't die and nobody is remembered for it.
    /// Each applied damage request emits a HitEvent and each heal that restored anything a HealEvent (with SimEvent,
    /// in the same order), so presentation can show the numbers. Requests are destroyed.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(RecalculateStatsSystem))]
    public partial struct ApplyDamageSystem : ISystem
    {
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
            state.RequireForUpdate<SimClock>();
            // An event entity is created with its whole archetype: one structural change instead of three.
            // The event in the first slot, the SimEvent tag in the second.
            Span<ComponentType> eventTypes = stackalloc ComponentType[2];
            eventTypes[1] = ComponentType.ReadWrite<SimEvent>();
            eventTypes[0] = ComponentType.ReadWrite<HitEvent>();
            _hitEventArchetype = state.EntityManager.CreateArchetype(eventTypes);
            eventTypes[0] = ComponentType.ReadWrite<HealEvent>();
            _healEventArchetype = state.EntityManager.CreateArchetype(eventTypes);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RecalculateStatsSystem's job writes Health earlier in this tick.
            state.CompleteDependency();
            var healths = SystemAPI.GetComponentLookup<Health>();
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var lastDamagedBy = SystemAPI.GetComponentLookup<LastDamagedBy>();
            var lastBlows = SystemAPI.GetComponentLookup<LastBlow>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var attacks = new AttackMemory(SystemAPI.GetComponentLookup<LastAttacker>(), teams, new LivingUnits(teams, dead, state.EntityManager));
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var dummies = SystemAPI.GetComponentLookup<Dummy>(true);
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
                if (restored <= 0)
                {
                    continue;
                }

                healths[heal.Target] = new Health { Current = current + restored };
                var place = new EventPlace(heal.Target, state.EntityManager, transforms);
                var healEvent = commands.CreateEntity(_healEventArchetype);
                commands.SetComponent(healEvent, new HealEvent
                {
                    Target = heal.Target,
                    Amount = restored,
                    EffectId = heal.EffectId,
                    LocationIndex = place.LocationIndex,
                    Position = place.Position,
                });
            }

            var damages = OrderDamage(persistentIds);
            for (int i = 0; i < damages.Length; i++)
            {
                var damage = damages[i];
                if ((damage.Amount <= 0 && !damage.IsParried) || !IsAlive(damage.Target, healths, dead) || !lastDamagedBy.HasComponent(damage.Target))
                {
                    continue;
                }

                if (!dummies.HasComponent(damage.Target))
                {
                    if (!damage.IsParried)
                    {
                        healths[damage.Target] = new Health { Current = math.max(0, healths[damage.Target].Current - damage.Amount) };
                        lastDamagedBy[damage.Target] = new LastDamagedBy { Source = damage.Source };
                        attacks.Notice(damage.Target, damage.Source, tick);
                    }

                    if (damage.EffectId.IsNone && lastBlows.HasComponent(damage.Target))
                    {
                        lastBlows[damage.Target] = new LastBlow { Tick = tick };
                    }
                }

                teams.TryGetComponent(damage.Target, out var targetTeam);
                var place = new EventPlace(damage.Target, state.EntityManager, transforms);
                var hitEvent = commands.CreateEntity(_hitEventArchetype);
                commands.SetComponent(hitEvent, new HitEvent
                {
                    Target = damage.Target,
                    Source = damage.Source,
                    Amount = damage.Amount,
                    IsCritical = damage.IsCritical,
                    IsBlocked = damage.IsBlocked,
                    IsParried = damage.IsParried,
                    EffectId = damage.EffectId,
                    SkillId = damage.SkillId,
                    IsShot = damage.IsShot,
                    ShotWay = damage.ShotWay,
                    TargetTeam = targetTeam.Value,
                    LocationIndex = place.LocationIndex,
                    Position = place.Position,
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

        /// <summary>
        /// Damage in an order that depends only on its content (target, source, amount, crit, block, parry, effect, shot and its way), never
        /// on entity indices, which are reused and would let unrelated entity churn change who gets the kill: by target id, then
        /// source id, then amount, then what is no crit before a crit, what is not blocked before what is, what is not parried before what is, then a blow before damage
        /// over time, that by its effect's id, then what is no shot before a shot, those by the way they flew (x, then y).
        /// Sources without a PersistentId (none, or already destroyed) sort after every source with one (SourcelessId), so
        /// sourceless damage comes last per target; targets are independent, so that is the same as after all damage with a
        /// source in the tick. Sourceless requests alike in all of that on one target (Entity.Null or a destroyed source) may
        /// come in either order; none of them is credited, so the result is the same.
        /// </summary>
        private NativeArray<HealthChange> OrderDamage(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<DamageRequest>(Allocator.Temp);
            var ordered = new NativeArray<HealthChange>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new HealthChange(requests[i].Target, requests[i].Source, requests[i].Amount, requests[i].IsCritical, requests[i].IsBlocked, requests[i].IsParried, requests[i].EffectId, requests[i].SkillId, requests[i].IsShot, requests[i].ShotWay, persistentIds);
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
                ordered[i] = new HealthChange(requests[i].Target, requests[i].Source, requests[i].Amount, isCritical: false, isBlocked: false, isParried: false, requests[i].EffectId, skillId: default, isShot: false, shotWay: default, persistentIds);
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        /// <summary>
        /// A damage or heal request with the PersistentIds it is ordered by. Heals share the damage order, so sourceless
        /// heals sort last too; heals commute under the MaxHp clamp, so their order never changes the result. Of requests
        /// equal in all that, a crit sorts after what is no crit (a plain hit or damage over time), a blocked hit after one that is not, a parried one likewise, and damage over time after
        /// a plain hit and by its effect's id, then a shot after a blow and by its way, last by its skill's id, so even their events come in a
        /// content-derived order.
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
            public bool IsBlocked;
            public bool IsParried;
            public ContentId EffectId;
            public ContentId SkillId;
            public bool IsShot;
            /// <summary>Late in the order: only the drawing reads it, and the last of equal shots picks the recoil's way.</summary>
            public float2 ShotWay;

            public HealthChange(Entity target, Entity source, int amount, bool isCritical, bool isBlocked, bool isParried, ContentId effectId, ContentId skillId, bool isShot, float2 shotWay, ComponentLookup<PersistentId> persistentIds)
            {
                TargetId = persistentIds.HasComponent(target) ? persistentIds[target].Value : 0;
                SourceId = persistentIds.HasComponent(source) ? persistentIds[source].Value : SourcelessId;
                Target = target;
                Source = source;
                Amount = amount;
                IsCritical = isCritical;
                IsBlocked = isBlocked;
                IsParried = isParried;
                EffectId = effectId;
                SkillId = skillId;
                IsShot = isShot;
                ShotWay = shotWay;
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

                if (order == 0)
                {
                    order = IsCritical.CompareTo(other.IsCritical);
                }

                if (order == 0)
                {
                    order = IsBlocked.CompareTo(other.IsBlocked);
                }

                if (order == 0)
                {
                    order = IsParried.CompareTo(other.IsParried);
                }

                if (order == 0)
                {
                    // Unsigned: an id is a hash and may be negative, and a blow's none (0) comes before every effect.
                    order = ((uint)EffectId.Value).CompareTo((uint)other.EffectId.Value);
                }

                if (order == 0)
                {
                    order = IsShot.CompareTo(other.IsShot);
                }

                if (order == 0)
                {
                    order = ShotWay.x.CompareTo(other.ShotWay.x);
                }

                if (order == 0)
                {
                    order = ShotWay.y.CompareTo(other.ShotWay.y);
                }

                return order != 0 ? order : SkillId.Value.CompareTo(other.SkillId.Value);
            }
        }
    }
}
