using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The one rule of a chase round something, whatever it is. A unit that walks after a target its ordinary rules hold, on a way
    /// longer than the straight line by more than DecisionRules.DetourPercent, remembers that target (ChasedTarget) with the length
    /// of the way ahead and ChaseRoomPercent more to walk. Once the ordinary rules hold nobody, it follows the remembered one until
    /// that walk is used up. Being remembered alone never renews it, so the chase ends however far the target runs. The way is read
    /// from the waypoints movement already follows, and what the unit walks from its velocity: no search and no ray.
    /// The decision system says what happened to the unit (another target, the reach it fights at, no way left); this struct only
    /// keeps the count. A decision system creates it in OnCreate and updates it at the start of every OnUpdate, after completing its
    /// dependency; pass it by ref.
    /// </summary>
    public struct ChaseMemory
    {
        private ComponentLookup<ChasedTarget> _chased;
        private ComponentLookup<PathState> _paths;
        private BufferLookup<PathWaypoint> _waypoints;
        private ComponentLookup<FinalStats> _stats;
        private ComponentLookup<PhysicsVelocity> _velocities;
        private ComponentLookup<Fallen> _fallen;
        private ComponentLookup<Team> _teams;
        private ComponentLookup<Dead> _dead;
        private EntityManager _entities;
        private DecisionRules _decisions;
        private MovementRules _movement;
        private uint _tick;
        private float _deltaTime;

        private LivingUnits Living => new LivingUnits(_teams, _dead, _entities);

        /// <summary>Takes the lookups it needs; call in the system's OnCreate.</summary>
        public ChaseMemory(ref SystemState state)
        {
            this = default;
            _chased = state.GetComponentLookup<ChasedTarget>();
            _paths = state.GetComponentLookup<PathState>(true);
            _waypoints = state.GetBufferLookup<PathWaypoint>(true);
            _stats = state.GetComponentLookup<FinalStats>(true);
            _velocities = state.GetComponentLookup<PhysicsVelocity>(true);
            _fallen = state.GetComponentLookup<Fallen>(true);
            _teams = state.GetComponentLookup<Team>(true);
            _dead = state.GetComponentLookup<Dead>(true);
        }

        /// <summary>Brings the lookups up to date and takes the tick's values; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state, in DecisionRules decisions, in MovementRules movement, uint tick)
        {
            _chased.Update(ref state);
            _paths.Update(ref state);
            _waypoints.Update(ref state);
            _stats.Update(ref state);
            _velocities.Update(ref state);
            _fallen.Update(ref state);
            _teams.Update(ref state);
            _dead.Update(ref state);
            _entities = state.EntityManager;
            _decisions = decisions;
            _movement = movement;
            _tick = tick;
            _deltaTime = state.WorldUnmanaged.Time.DeltaTime;
        }

        /// <summary>
        /// The unit walks toward a target its ordinary rules hold. On a long way there it remembers it from this tick on, with the
        /// whole walk; on any other, an older memory of the same target stays as it is and one of another target goes.
        /// </summary>
        /// <param name="body">The unit's.</param>
        public void Remember(Entity unit, Entity target, in UnitBody body, float2 targetPosition)
        {
            if (TryMeasureLongWay(unit, body, targetPosition, out float way))
            {
                _chased[unit] = new ChasedTarget { Unit = target, WalkLeft = way * (1f + _decisions.ChaseRoomPercent / 100f), RememberedTick = _tick };
            }
            else
            {
                ForgetOthers(unit, target);
            }
        }

        /// <summary>The ordinary rules hold this target, whether the unit walks toward it or not: a memory of another one goes.</summary>
        public void ForgetOthers(Entity unit, Entity target)
        {
            if (_chased[unit].Unit != target)
            {
                Forget(unit);
            }
        }

        /// <summary>
        /// The remembered target, while there is walk left and it is alive in the unit's location and has not fallen since the
        /// ordinary rules last held it on a long way. Whether it can still be got at is the caller's question. Writes nothing.
        /// </summary>
        public bool TryGet(Entity unit, out Entity target)
        {
            var chased = _chased[unit];
            target = chased.Unit;
            if (target != Entity.Null && chased.WalkLeft > 0f && Living.IsStillAliveInLocationOf(target, unit, chased.RememberedTick, _fallen))
            {
                return true;
            }

            target = Entity.Null;
            return false;
        }

        /// <summary>
        /// Once in a tick in which the unit follows the remembered target: takes the way it really went in the last tick off the walk
        /// left, at most what it can walk at its present speed, and nothing while that step held it (PathState.IsHeld). One that
        /// others block pays BlockedStepPercent of its step, so a queue in a narrow place costs little and the chase of one blocked
        /// for good still ends. The way is read from the velocity physics left the body with, which it was moved by, so the
        /// first call pays for the step before, whatever that was for.
        /// </summary>
        public void Spend(Entity unit)
        {
            if (_paths[unit].IsHeld)
            {
                return;
            }

            var chased = _chased[unit];
            float step = _movement.CalculateMoveSpeed(_stats.GetRefRO(unit).ValueRO.Value.MoveSpeed) * _deltaTime;
            float walked = math.length(_velocities[unit].Linear.xy) * _deltaTime;
            chased.WalkLeft = math.max(0f, chased.WalkLeft - math.clamp(walked, step * _decisions.BlockedStepPercent / 100f, step));
            _chased[unit] = chased;
        }

        public void Forget(Entity unit)
        {
            if (_chased[unit].Unit != Entity.Null)
            {
                _chased[unit] = default;
            }
        }

        /// <summary>
        /// The way the unit has ahead to the target, when that is long enough to remember it by: its path leads there and is longer
        /// than the straight line by more than DetourPercent. That line is measured to the path's end, so a target that moved since
        /// makes no false detour. False in the tick the unit sets out, whose path movement plans after this. The cheap questions
        /// come first: most units walk straight, on a single waypoint.
        /// </summary>
        private bool TryMeasureLongWay(Entity unit, in UnitBody body, float2 targetPosition, out float way)
        {
            way = 0f;
            var waypoints = _waypoints[unit];
            if (waypoints.Length <= 1)
            {
                return false;
            }

            var path = _paths.GetRefRO(unit);
            if (path.ValueRO.PathFailed || math.distance(path.ValueRO.PlannedTarget, targetPosition) > _movement.RetargetDistance)
            {
                return false;
            }

            way = default(PathLength).From(body.Position, waypoints);
            float straight = math.distance(body.Position, waypoints[waypoints.Length - 1].Position);
            return way > straight * (1f + _decisions.DetourPercent / 100f);
        }
    }
}
