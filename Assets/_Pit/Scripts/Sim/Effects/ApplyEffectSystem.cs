using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Lands requested effects on living targets: a debuff after a chance roll reduced by DebuffResist, a buff always
    /// (without touching the random). An effect the target already has is refreshed instead of stacked; a new one adds
    /// its stat modifiers and marks the stats dirty. Requests are handled in a stable order (see OrderRequests) so rolls are
    /// deterministic, and destroyed.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup), OrderFirst = true)]
    public partial struct ApplyEffectSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<ApplyEffectRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<EffectRules>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var rules = SystemAPI.GetSingleton<EffectRules>();
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var effects = SystemAPI.GetBufferLookup<ActiveEffect>();
            var modifiers = SystemAPI.GetBufferLookup<StatModifier>();
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var dirty = SystemAPI.GetComponentLookup<StatsDirty>();

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var target = request.Target;
                if (!effects.HasBuffer(target) || dead.IsComponentEnabled(target))
                {
                    continue;
                }

                int effectIndex = content.Value.FindEffect(request.EffectId);
                if (effectIndex < 0)
                {
                    continue;
                }

                ref var effect = ref content.Value.Effects[effectIndex];
                if (effect.IsDebuff)
                {
                    int chance = rules.CalculateLandChancePermille(request.ChancePermille, finalStats[target].Value.DebuffResist);
                    if (!random.RollPermille(chance))
                    {
                        continue;
                    }
                }

                var activeEffects = effects[target];
                if (TryRefresh(activeEffects, request, effect.DurationTicks))
                {
                    continue;
                }

                activeEffects.Add(new ActiveEffect { EffectId = effect.Id, Source = request.Source, RemainingTicks = effect.DurationTicks });
                var targetModifiers = modifiers[target];
                for (int m = 0; m < effect.Modifiers.Length; m++)
                {
                    var modifier = effect.Modifiers[m];
                    modifier.SourceEffectId = effect.Id;
                    targetModifiers.Add(modifier);
                }

                dirty.SetComponentEnabled(target, true);
            }

            requests.Dispose();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Requests in an order that depends only on their content (target, source, effect, chance), never on entity
        /// indices, which are reused and would let unrelated entity churn change who gets which roll.
        /// </summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<ApplyEffectRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    TargetId = persistentIds.HasComponent(request.Target) ? persistentIds[request.Target].Value : 0,
                    SourceId = persistentIds.HasComponent(request.Source) ? persistentIds[request.Source].Value : 0,
                    Request = request,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private bool TryRefresh(DynamicBuffer<ActiveEffect> activeEffects, in ApplyEffectRequest request, int durationTicks)
        {
            for (int i = 0; i < activeEffects.Length; i++)
            {
                if (activeEffects[i].EffectId == request.EffectId)
                {
                    activeEffects[i] = new ActiveEffect { EffectId = request.EffectId, Source = request.Source, RemainingTicks = durationTicks };
                    return true;
                }
            }

            return false;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong TargetId;
            public ulong SourceId;
            public ApplyEffectRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = TargetId.CompareTo(other.TargetId);
                if (order == 0)
                {
                    order = SourceId.CompareTo(other.SourceId);
                }

                if (order == 0)
                {
                    order = Request.EffectId.Value.CompareTo(other.Request.EffectId.Value);
                }

                return order != 0 ? order : Request.ChancePermille.CompareTo(other.Request.ChancePermille);
            }
        }
    }
}
