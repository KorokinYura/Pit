using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Ends every charge (enabled Charge) and is the only one that does. Within MovementRules.ChargeStopDistance of its target,
    /// edge to edge, the unit has arrived: its blow starts as a Swing on that target alone, by the charge's level and the speed
    /// the unit has now, and SkillImpactSystem lands it wherever the target goes meanwhile. Without a blow a charge ends when
    /// something broke it off (Charge.IsCancelled), when its target is no longer alive in its location, and at its EndTick; the
    /// cooldown and mana stay spent.
    /// From the tick it starts in until it ends the unit has the shared collider that only walls stop, and its usual one after,
    /// so physics parts it from whoever it stopped over. UnitMovementSystem sets the velocity (it runs before this).
    /// A unit that dies or is recalled on its way loses the Charge with its other unit components, and gets the usual collider
    /// when it is a unit again. The charges touch only their own units, so their order says nothing.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillExecutionSystem))]
    [UpdateBefore(typeof(SkillImpactSystem))]
    public partial struct ChargeSystem : ISystem
    {
        private EntityQuery _charging;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _charging = SystemAPI.QueryBuilder()
                .WithAll<LocalTransform, BodyRadius, Team, FinalStats>()
                .WithAllRW<Charge, PhysicsCollider>()
                .WithPresentRW<Swing>()
                .WithDisabled<Dead>()
                .Build();
            state.RequireForUpdate(_charging);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibraryEntry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RequireForUpdate ignores enabled bits; most ticks nobody charges. Asked before the wait for the jobs.
            if (_charging.IsEmpty)
            {
                return;
            }

            state.CompleteDependency();
            var step = new StepContext
            {
                Rules = SystemAPI.GetSingleton<CombatRules>(),
                StopDistance = SystemAPI.GetSingleton<MovementRules>().ChargeStopDistance,
                Tick = SystemAPI.GetSingleton<SimClock>().Tick,
                Transforms = SystemAPI.GetComponentLookup<LocalTransform>(true),
                Radii = SystemAPI.GetComponentLookup<BodyRadius>(true),
                FinalStats = SystemAPI.GetComponentLookup<FinalStats>(true),
                Living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager),
            };
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
            var library = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var charges = SystemAPI.GetComponentLookup<Charge>();
            var swings = SystemAPI.GetComponentLookup<Swing>();
            var colliders = SystemAPI.GetComponentLookup<PhysicsCollider>();
            var teams = SystemAPI.GetComponentLookup<Team>(true);

            // Ending one takes it out of the query, so they are collected first.
            var units = _charging.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < units.Length; i++)
            {
                var unit = units[i];
                bool isOver = IsOver(unit, charges[unit], ref content, step, out var blow);
                if (isOver)
                {
                    charges.SetComponentEnabled(unit, false);
                    if (!blow.SkillId.IsNone)
                    {
                        swings[unit] = blow;
                        swings.SetComponentEnabled(unit, true);
                    }
                }

                var collider = library.GetUnitSphere(step.Radii[unit].Value, teams[unit].Value, onlyWalls: !isOver);
                if (colliders[unit].Value != collider)
                {
                    colliders[unit] = new PhysicsCollider { Value = collider };
                }
            }

            units.Dispose();
        }

        /// <param name="blow">What the unit strikes on its arrival; one of no skill when the charge ends without.</param>
        private bool IsOver(Entity unit, in Charge charge, ref ContentBlob content, in StepContext step, out Swing blow)
        {
            blow = default;
            int skillIndex = content.FindSkill(charge.SkillId);
            if (charge.IsCancelled || skillIndex < 0 || !step.Living.IsAliveInLocationOf(charge.Target, unit))
            {
                return true;
            }

            // Asked before the time: who arrives in the last tick has arrived.
            if (step.Body(unit).EdgeDistanceTo(step.Body(charge.Target)) <= step.StopDistance)
            {
                blow = StartBlow(unit, charge, ref content.Skills[skillIndex], step);
                return true;
            }

            return step.Tick >= charge.EndTick;
        }

        /// <summary>
        /// A swing at the one the charge was for, named as by hand (Swing.Aim): it lands though the target walks out of reach.
        /// </summary>
        private Swing StartBlow(Entity unit, in Charge charge, ref SkillBlob skill, in StepContext step)
        {
            int speed = step.Rules.SwingSpeedOf(step.FinalStats[unit].Value, skill.IsBasicAttack, skill.Kind);
            return new Swing
            {
                SkillId = charge.SkillId,
                Target = charge.Target,
                Aim = new SkillAim { Kind = AimKind.Unit, Unit = charge.Target },
                StartTick = step.Tick,
                ImpactTick = step.Tick + (uint)step.Rules.CalculateImpactTicks(skill.ImpactTicks, speed),
                Level = charge.Level,
                HitsLeft = skill.HitCount - 1,
            };
        }

        /// <summary>What every charge of the update is asked with.</summary>
        private struct StepContext
        {
            public CombatRules Rules;
            public float StopDistance;
            public uint Tick;
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public ComponentLookup<FinalStats> FinalStats;
            public LivingUnits Living;

            public readonly UnitBody Body(Entity unit)
            {
                return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
            }
        }
    }
}
