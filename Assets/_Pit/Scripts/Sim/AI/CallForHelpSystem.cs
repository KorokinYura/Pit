using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// An enemy with a clan (EnemyBlob.ClanId) that was attacked in this tick, also by the blow that kills it, calls for help: every
    /// living enemy of its clan in its location whose own AssistRange reaches it (edge distance, through walls) takes its attacker
    /// as its own (AttackMemory), as if attacked in this tick too, and EnemyDecisionSystem does the rest. Who still has another
    /// living attacker (DecisionRules.IsAttackRecent) keeps that one. One that was called was not attacked, so it calls nobody: the
    /// callers are collected before anyone is told.
    /// Of several callers an enemy answers the one with the lowest PersistentId whose attacker it can take, so the result doesn't
    /// depend on the order of the entities. "Living" leaves out whoever this tick's damage has killed, whom DeathSystem marks only
    /// after this; nobody is called against such an attacker.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(ApplyDamageSystem))]
    [UpdateBefore(typeof(DeathSystem))]
    public partial struct CallForHelpSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<LastAttacker>();
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RecalculateStatsSystem's job writes Health earlier in this tick.
            state.CompleteDependency();
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var living = new LivingUnits(teams, SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var context = new CallContext
            {
                Rules = SystemAPI.GetSingleton<DecisionRules>(),
                Tick = SystemAPI.GetSingleton<SimClock>().Tick,
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
                Living = living,
                Fallen = SystemAPI.GetComponentLookup<Fallen>(true),
                Healths = SystemAPI.GetComponentLookup<Health>(true),
                Attacks = new AttackMemory(SystemAPI.GetComponentLookup<LastAttacker>(), teams, living),
            };

            var calls = CollectCalls(ref state, ref context);
            int start = 0;
            while (start < calls.Length)
            {
                int end = start + 1;
                while (end < calls.Length && calls[end].LocationIndex == calls[start].LocationIndex)
                {
                    end++;
                }

                Answer(ref state, calls.AsArray().GetSubArray(start, end - start), ref context);
                start = end;
            }

            calls.Dispose();
        }

        /// <summary>
        /// This tick's calls, by location, then by the caller's PersistentId. Only chunks in which an attack was noted since the last
        /// update are looked through, so a tick without one costs next to nothing.
        /// </summary>
        private NativeList<Call> CollectCalls(ref SystemState state, ref CallContext context)
        {
            var calls = new NativeList<Call>(Allocator.Temp);
            foreach (var (last, unit, id, transform, radius, caller) in SystemAPI.Query<RefRO<LastAttacker>, RefRO<EnemyUnit>, RefRO<PersistentId>, RefRO<LocalTransform>, RefRO<BodyRadius>>()
                         .WithChangeFilter<LastAttacker>()
                         .WithDisabled<Dead>()
                         .WithEntityAccess())
            {
                if (last.ValueRO.Tick != context.Tick)
                {
                    continue;
                }

                ref var definition = ref context.DefinitionOf(unit.ValueRO);
                if (definition.ClanId.IsNone || !context.IsLivingAttacker(last.ValueRO, caller))
                {
                    continue;
                }

                calls.Add(new Call
                {
                    LocationIndex = state.EntityManager.GetSharedComponent<LocationId>(caller).Index,
                    CallerId = id.ValueRO.Value,
                    ClanId = definition.ClanId,
                    Caller = new UnitBody(transform.ValueRO.Position.xy, radius.ValueRO.Value),
                    Attacker = last.ValueRO.Unit,
                });
            }

            calls.Sort();
            return calls;
        }

        /// <summary>
        /// Has the enemies of one location answer its calls. Each writes only its own LastAttacker and reads the calls alone, so their
        /// order doesn't matter.
        /// </summary>
        private void Answer(ref SystemState state, NativeArray<Call> calls, ref CallContext context)
        {
            foreach (var (last, unit, transform, radius, health, helper) in SystemAPI.Query<RefRO<LastAttacker>, RefRO<EnemyUnit>, RefRO<LocalTransform>, RefRO<BodyRadius>, RefRO<Health>>()
                         .WithSharedComponentFilter(new LocationId { Index = calls[0].LocationIndex })
                         .WithDisabled<Dead>()
                         .WithEntityAccess())
            {
                ref var definition = ref context.DefinitionOf(unit.ValueRO);
                if (definition.ClanId.IsNone || health.ValueRO.Current <= 0)
                {
                    continue;
                }

                var held = last.ValueRO;
                bool holdsAttacker = context.Rules.IsAttackRecent(held, context.Tick) && context.IsLivingAttacker(held, helper);
                if (holdsAttacker && held.Tick == context.Tick)
                {
                    // Attacked itself: no call changes anything, the callers' own included.
                    continue;
                }

                var body = new UnitBody(transform.ValueRO.Position.xy, radius.ValueRO.Value);
                for (int i = 0; i < calls.Length; i++)
                {
                    var call = calls[i];
                    if (call.ClanId == definition.ClanId && (!holdsAttacker || call.Attacker == held.Unit)
                        && body.EdgeDistanceTo(call.Caller) <= definition.AssistRange)
                    {
                        context.Attacks.Notice(helper, call.Attacker, context.Tick);
                        break;
                    }
                }
            }
        }

        /// <summary>An attacked enemy and whom its clan is called against.</summary>
        private struct Call : IComparable<Call>
        {
            public int LocationIndex;
            public ulong CallerId;
            public ContentId ClanId;
            public UnitBody Caller;
            public Entity Attacker;

            public int CompareTo(Call other)
            {
                int order = LocationIndex.CompareTo(other.LocationIndex);
                return order != 0 ? order : CallerId.CompareTo(other.CallerId);
            }
        }

        /// <summary>Per-update values and lookups.</summary>
        private struct CallContext
        {
            public DecisionRules Rules;
            public uint Tick;
            public BlobAssetReference<ContentBlob> Content;
            public LivingUnits Living;
            public ComponentLookup<Fallen> Fallen;
            public ComponentLookup<Health> Healths;
            public AttackMemory Attacks;

            public ref EnemyBlob DefinitionOf(in EnemyUnit unit)
            {
                ref var content = ref Content.Value;
                return ref content.Enemies[content.FindEnemy(unit.DefinitionId)];
            }

            /// <summary>Still in the life it attacked the enemy in, in its location, and not killed by this tick's damage.</summary>
            public bool IsLivingAttacker(in LastAttacker attack, Entity enemy)
            {
                return Living.IsStillAliveInLocationOf(attack.Unit, enemy, attack.Tick, Fallen) && Healths[attack.Unit].Current > 0;
            }
        }
    }
}
