using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Ends every Counter that has waited CombatRules.CounterDelayTicks, by PersistentId: its holder's basic attack is ready
    /// again, and a holder that stands free strikes the one it parried, if that one is still in reach. It only writes the
    /// ActionIntent: the swing starts in SkillExecutionSystem in the same tick, as any other. Nothing is given to a holder that is
    /// no living unit, that fell since the parry, though it may be up again, or that no longer has a chance to parry. One that
    /// is busy, stunned, walking or about to do something else, or that the player ordered to attack another enemy, keeps the
    /// ready attack and doesn't strike: no order is cut off. Its auto-attack and who controls it don't matter.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(UnitMovementSystem))]
    [UpdateBefore(typeof(SkillExecutionSystem))]
    public partial struct CounterSystem : ISystem
    {
        private EntityQuery _waiting;
        private ComponentLookup<Counter> _counters;
        private ComponentLookup<PersistentId> _persistentIds;
        private ComponentLookup<Parry> _parries;
        private ComponentLookup<Team> _teams;
        private ComponentLookup<Dead> _dead;
        private ComponentLookup<Fallen> _fallen;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<Character> _characters;
        private ComponentLookup<ManualOrder> _orders;
        private ComponentLookup<MoveIntent> _moveIntents;
        private ComponentLookup<ActionIntent> _actionIntents;
        private BufferLookup<EquipmentSlot> _equipment;
        private BufferLookup<SkillCooldown> _cooldowns;
        private BusyUnits _busy;
        private StunnedUnits _stunned;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _waiting = SystemAPI.QueryBuilder().WithAllRW<Counter>().Build();
            state.RequireForUpdate(_waiting);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();

            _counters = state.GetComponentLookup<Counter>();
            _persistentIds = state.GetComponentLookup<PersistentId>(true);
            _parries = state.GetComponentLookup<Parry>(true);
            _teams = state.GetComponentLookup<Team>(true);
            _dead = state.GetComponentLookup<Dead>(true);
            _fallen = state.GetComponentLookup<Fallen>(true);
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _radii = state.GetComponentLookup<BodyRadius>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _characters = state.GetComponentLookup<Character>(true);
            _orders = state.GetComponentLookup<ManualOrder>(true);
            _moveIntents = state.GetComponentLookup<MoveIntent>(true);
            _actionIntents = state.GetComponentLookup<ActionIntent>();
            _equipment = state.GetBufferLookup<EquipmentSlot>(true);
            _cooldowns = state.GetBufferLookup<SkillCooldown>();
            _busy = new BusyUnits(ref state);
            _stunned = new StunnedUnits(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RequireForUpdate ignores enabled bits; most ticks nothing waits.
            if (_waiting.IsEmpty)
            {
                return;
            }

            _counters.Update(ref state);
            var rules = SystemAPI.GetSingleton<CombatRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var waiting = _waiting.ToEntityArray(Allocator.Temp);
            var due = new NativeList<Entity>(waiting.Length, Allocator.Temp);
            for (int i = 0; i < waiting.Length; i++)
            {
                if (tick >= _counters[waiting[i]].StartTick + (uint)rules.CounterDelayTicks)
                {
                    due.Add(waiting[i]);
                }
            }

            // Only now is there a reason to wait for the jobs: no job touches a Counter.
            if (due.Length > 0)
            {
                state.CompleteDependency();
                UpdateLookups(ref state);
                ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
                var living = new LivingUnits(_teams, _dead, state.EntityManager);
                due.Sort(new PersistentIdComparer(_persistentIds));
                for (int i = 0; i < due.Length; i++)
                {
                    End(due[i], tick, living, rules, ref content);
                }
            }

            waiting.Dispose();
            due.Dispose();
        }

        private void UpdateLookups(ref SystemState state)
        {
            _persistentIds.Update(ref state);
            _parries.Update(ref state);
            _teams.Update(ref state);
            _dead.Update(ref state);
            _fallen.Update(ref state);
            _transforms.Update(ref state);
            _radii.Update(ref state);
            _finalStats.Update(ref state);
            _characters.Update(ref state);
            _orders.Update(ref state);
            _moveIntents.Update(ref state);
            _actionIntents.Update(ref state);
            _equipment.Update(ref state);
            _cooldowns.Update(ref state);
            _busy.Update(ref state);
            _stunned.Update(ref state);
        }

        private void End(Entity holder, uint tick, LivingUnits living, in CombatRules rules, ref ContentBlob content)
        {
            var counter = _counters[holder];
            _counters.SetComponentEnabled(holder, false);
            if (!living.IsAlive(holder) || _fallen[holder].HasFallenSince(counter.StartTick) || _parries[holder].ChancePermille <= 0)
            {
                return;
            }

            new SkillCooldownEditor(_cooldowns[holder]).ClearBasicAttacks(tick, ref content);
            if (!IsFree(holder, counter.Target) || !living.IsAliveInLocationOf(counter.Target, holder))
            {
                return;
            }

            var attackId = default(WeaponAttack).Of(_characters[holder].ClassId, _equipment[holder], ref content);
            int attack = content.FindSkill(attackId);
            if (attack >= 0 && rules.ReachOf(ref content.Skills[attack], 1, _finalStats[holder].Value).IsInRange(Body(holder), Body(counter.Target)))
            {
                _actionIntents[holder] = new ActionIntent { SkillId = attackId, Target = counter.Target };
                _actionIntents.SetComponentEnabled(holder, true);
            }
        }

        /// <summary>Whether a blow at the attacker now would cut nothing off: what the holder does, is about to do or was ordered to do.</summary>
        private bool IsFree(Entity holder, Entity attacker)
        {
            var order = _orders[holder];
            bool isOrderedElsewhere = order.HasUse || (order.Kind == ManualOrderKind.Attack && order.Target != attacker);
            return !isOrderedElsewhere
                && !_busy.IsBusy(holder)
                && !_stunned.Contains(holder)
                && !_moveIntents.IsComponentEnabled(holder)
                && !_actionIntents.IsComponentEnabled(holder);
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
        }
    }
}
