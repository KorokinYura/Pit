using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Movement
{
    /// <summary>
    /// Starts requested knockbacks on living targets: the distance is what the target's Resistance leaves of it
    /// (EffectRules.ShortenedDistance), flown from the next tick on (MovementRules.CalculatePush, UnitMovementSystem). A push
    /// breaks off the target's swing or charge (ActionBreaker), whose cooldown and mana stay spent, and replaces the rest of an
    /// earlier push. None starts with nothing left of its distance, nor on an enemy that is EnemyBlob.IsControlImmune: such a
    /// target keeps its swing, but was attacked all the same (AttackMemory). Requests are handled in a stable order (see
    /// OrderRequests), so the last of a tick wins the same way every time, and destroyed.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(ApplyEffectSystem))]
    [UpdateBefore(typeof(RecalculateStatsSystem))]
    public partial struct ApplyPushSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<PushRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<EffectRules>();
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var effectRules = SystemAPI.GetSingleton<EffectRules>();
            var movement = SystemAPI.GetSingleton<MovementRules>();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            float deltaTime = SystemAPI.Time.DeltaTime;
            var immunity = new ControlImmunity(SystemAPI.GetComponentLookup<EnemyUnit>(true));
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var pushes = SystemAPI.GetComponentLookup<Push>();
            var actions = new ActionBreaker(SystemAPI.GetComponentLookup<Swing>(), SystemAPI.GetComponentLookup<Charge>());
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var attacks = new AttackMemory(SystemAPI.GetComponentLookup<LastAttacker>(), teams, new LivingUnits(teams, dead, state.EntityManager));

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var target = request.Target;
                if (!pushes.HasComponent(target) || dead.IsComponentEnabled(target))
                {
                    continue;
                }

                attacks.Notice(target, request.Source, tick);
                if (immunity.Covers(target, ref content.Value))
                {
                    continue;
                }

                float distance = effectRules.ShortenedDistance(request.Distance, finalStats.GetRefRO(target).ValueRO.Value.Resistance);
                if (distance <= 0f)
                {
                    continue;
                }

                pushes[target] = movement.CalculatePush(request.Direction, distance, tick, deltaTime);
                pushes.SetComponentEnabled(target, true);
                actions.Break(target);
            }

            requests.Dispose();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Requests in an order that depends only on their content (target, source, distance, direction), never on entity
        /// indices, as ApplyEffectSystem orders its own.
        /// </summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<PushRequest>(Allocator.Temp);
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

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong TargetId;
            public ulong SourceId;
            public PushRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = TargetId.CompareTo(other.TargetId);
                if (order == 0)
                {
                    order = SourceId.CompareTo(other.SourceId);
                }

                if (order == 0)
                {
                    order = Request.Distance.CompareTo(other.Request.Distance);
                }

                if (order == 0)
                {
                    order = Request.Direction.x.CompareTo(other.Request.Direction.x);
                }

                return order != 0 ? order : Request.Direction.y.CompareTo(other.Request.Direction.y);
            }
        }
    }
}
