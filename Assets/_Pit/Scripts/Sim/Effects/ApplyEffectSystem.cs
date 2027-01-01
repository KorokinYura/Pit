using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Lands requested effects on living targets: a debuff after a chance roll reduced by DebuffResist, a buff always
    /// (without touching the random). A debuff's time is what the target's Resistance leaves of it
    /// (EffectRules.ShortenedTicks, damage over time by whole hits); with none left the request is dropped before any roll.
    /// An effect lands at the request's level and power: its stat modifiers are its asset's scaled by the power
    /// (EffectRules.ScaleModifier). Exclusive effects (ExclusiveEffects): a request the target would not take (it holds the
    /// same effect, or one of its group, at a higher level, or at the same level with more time left than the new one would
    /// get; for damage and healing over time, the same effect with more a hit) is dropped before any roll is drawn for it; otherwise it
    /// replaces that rival with its modifiers, in its place on the unit (a refresh of the same effect: its source, time, level
    /// and power become the request's; a refresh at the same power keeps its modifiers untouched), and a request without a
    /// rival adds the effect and its modifiers. Either marks the stats dirty when modifiers changed. A stun
    /// (EffectBlob.IsStun) lands without a roll and whatever its level: it replaces the one held, with the longer of the two
    /// times left; it enables the target's Stunned and breaks off its swing or charge (ActionBreaker), whose cooldown
    /// and mana stay spent. None lands on an enemy that is EnemyBlob.IsControlImmune.
    /// A debuff but for a taunt is an attack, whatever comes of its request (AttackMemory).
    /// Requests are handled in a stable order (see OrderRequests) so rolls are deterministic, and destroyed.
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
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var rules = SystemAPI.GetSingleton<EffectRules>();
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            // The checks read through the read-only lookup; the read-write one is indexed only for a request that lands, so
            // a refused or failed request moves no change version of the effects.
            var heldEffects = SystemAPI.GetBufferLookup<ActiveEffect>(true);
            var effects = SystemAPI.GetBufferLookup<ActiveEffect>();
            var modifiers = SystemAPI.GetBufferLookup<StatModifier>();
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var dirty = SystemAPI.GetComponentLookup<StatsDirty>();
            var immunity = new ControlImmunity(SystemAPI.GetComponentLookup<EnemyUnit>(true));
            var stunned = SystemAPI.GetComponentLookup<Stunned>();
            var actions = new ActionBreaker(SystemAPI.GetComponentLookup<Swing>(), SystemAPI.GetComponentLookup<Charge>());
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var attacks = new AttackMemory(SystemAPI.GetComponentLookup<LastAttacker>(), teams, new LivingUnits(teams, dead, state.EntityManager));

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var target = request.Target;
                if (!heldEffects.HasBuffer(target) || dead.IsComponentEnabled(target))
                {
                    continue;
                }

                int effectIndex = content.Value.FindEffect(request.EffectId);
                if (effectIndex < 0)
                {
                    continue;
                }

                ref var effect = ref content.Value.Effects[effectIndex];
                if (effect.IsDebuff && !effect.IsTaunt)
                {
                    attacks.Notice(target, request.Source, tick);
                }

                if (effect.IsStun && immunity.Covers(target, ref content.Value))
                {
                    continue;
                }

                // Refused before the roll, here and below, so a refused request never shifts the rolls of later ones.
                int ticks = effect.IsDebuff ? ShortenedTicks(ref effect, finalStats[target].Value.Resistance, rules) : effect.FullTicks;
                if (ticks == 0)
                {
                    continue;
                }

                int hitDamage = rules.CalculateHit(ref effect, request.Attack, request.MagicAttack, request.HealDealt, request.PowerPercent);
                var held = heldEffects[target];
                int rival;
                if (effect.IsStun)
                {
                    rival = default(ExclusiveEffects).IndexOfRival(held, effect.Id, ref content.Value);
                    ticks = rival >= 0 ? math.max(held[rival].RemainingTicks, ticks) : ticks;
                }
                else if (!default(ExclusiveEffects).WouldTake(held, effect.Id, request.Level, ticks, hitDamage, ref content.Value, out rival))
                {
                    continue;
                }

                if (effect.IsDebuff && !effect.IsStun)
                {
                    int chance = rules.CalculateLandChancePermille(request.ChancePermille, finalStats[target].Value.DebuffResist);
                    if (!random.RollPermille(chance))
                    {
                        continue;
                    }
                }

                if (effect.IsStun)
                {
                    stunned.SetComponentEnabled(target, true);
                    actions.Break(target);
                }

                var activeEffects = effects[target];
                var applied = new ActiveEffect
                {
                    EffectId = effect.Id,
                    Source = request.Source,
                    RemainingTicks = ticks,
                    Level = request.Level,
                    AppliedTick = tick,
                    PowerPercent = request.PowerPercent,
                    HitDamage = hitDamage,
                };
                var replacedId = default(ContentId);
                if (rival >= 0)
                {
                    replacedId = activeEffects[rival].EffectId;
                    bool isSameStrength = replacedId == effect.Id && activeEffects[rival].PowerPercent == request.PowerPercent;
                    activeEffects[rival] = applied;
                    if (isSameStrength)
                    {
                        continue;
                    }
                }
                else
                {
                    activeEffects.Add(applied);
                }

                // An effect without modifiers (damage or healing over time) changes no stat, so it costs no recalculation, unless the one
                // it replaced had some.
                if (effect.Modifiers.Length == 0 && !HasModifiers(replacedId, ref content.Value))
                {
                    continue;
                }

                // Written only now, so a refresh at the same power moves no change version of the modifiers.
                var targetModifiers = modifiers[target];
                if (rival >= 0)
                {
                    // The replaced effect's modifiers go with it, never stay beside the new ones: one effect of a group on a unit.
                    new StatModifierEditor(targetModifiers).RemoveModifiersOf(replacedId);
                }

                for (int m = 0; m < effect.Modifiers.Length; m++)
                {
                    var modifier = rules.ScaleModifier(effect.Modifiers[m], request.PowerPercent);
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

        private bool HasModifiers(ContentId effectId, ref ContentBlob content)
        {
            int index = effectId.IsNone ? -1 : content.FindEffect(effectId);
            return index >= 0 && content.Effects[index].Modifiers.Length > 0;
        }

        /// <summary>The time a debuff gets on a unit of this resistance.</summary>
        private int ShortenedTicks(ref EffectBlob effect, int resistance, in EffectRules rules)
        {
            return effect.HasHits
                ? rules.ShortenedHitTicks(effect.FullTicks, effect.HitIntervalTicks, resistance)
                : rules.ShortenedTicks(effect.FullTicks, resistance);
        }

        /// <summary>
        /// Requests in an order that depends only on their content (target, source, effect, chance, level, power, attacks, HealDealt),
        /// never on entity indices, which are reused and would let unrelated entity churn change who gets which roll.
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

                if (order == 0)
                {
                    order = Request.ChancePermille.CompareTo(other.Request.ChancePermille);
                }

                if (order == 0)
                {
                    order = Request.Level.CompareTo(other.Request.Level);
                }

                if (order == 0)
                {
                    order = Request.PowerPercent.CompareTo(other.Request.PowerPercent);
                }

                if (order == 0)
                {
                    order = Request.Attack.CompareTo(other.Request.Attack);
                }

                if (order == 0)
                {
                    order = Request.MagicAttack.CompareTo(other.Request.MagicAttack);
                }

                return order != 0 ? order : Request.HealDealt.CompareTo(other.Request.HealDealt);
            }
        }
    }
}
