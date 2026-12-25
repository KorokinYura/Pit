using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The one rule of a chase round something, whatever it is. A unit that walks after a target its ordinary rules hold, on a way
    /// longer than the straight line by more than DecisionRules.DetourPercent, remembers that target (ChasedTarget) with the length
    /// of the way ahead and ChaseRoomPercent more to walk. Once the ordinary rules hold nobody, it follows the remembered one until
    /// that walk is used up. Being remembered alone never renews it, so the chase ends however far the target runs. How long the way
    /// is shows a tick after the unit sets out, once movement has planned it: until then the target is only noted (no walk left), and
    /// that note is enough to measure the way in the next tick, held or not. The way is read from the
    /// waypoints movement already follows, and what the unit walks from its velocity: no search and no ray.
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
        private ComponentLookup<LocalTransform> _transforms;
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
            _transforms = state.GetComponentLookup<LocalTransform>(true);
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
            _transforms.Update(ref state);
            _entities = state.EntityManager;
            _decisions = decisions;
            _movement = movement;
            _tick = tick;
            _deltaTime = state.WorldUnmanaged.Time.DeltaTime;
        }

        /// <summary>
        /// The unit walks toward a target its ordinary rules hold. On a long way there it remembers it from this tick on, with the
        /// whole walk; on any other, an older memory of the same target stays as it is and one of another target goes. While no path
        /// leads to the target yet, as in the tick the unit sets out, the target is noted for the next tick (TryRecall). That
        /// note is all a unit on a straight way writes: one when it sets out, and one when its target got so far that a new path is due.
        /// </summary>
        /// <param name="body">The unit's.</param>
        public void Remember(Entity unit, Entity target, in UnitBody body, float2 targetPosition)
        {
            if (HasPathTo(unit, targetPosition))
            {
                if (!TryRememberLongWay(unit, target, body))
                {
                    ForgetOthers(unit, target);
                }

                return;
            }

            var chased = _chased[unit];
            if (chased.Unit != target || chased.WalkLeft <= 0f)
            {
                _chased[unit] = new ChasedTarget { Unit = target, RememberedTick = _tick };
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
        /// The target the unit is still after though its ordinary rules hold nobody, while it is alive in the unit's location and has
        /// not fallen since they last held it: the remembered one, while there is walk left, or the one noted in the last tick, when the
        /// way planned since is long. That one is remembered now, as if it were still held, which is all this writes. Whether the
        /// target can still be got at is the caller's question.
        /// </summary>
        /// <param name="body">The unit's.</param>
        public bool TryRecall(Entity unit, in UnitBody body, out Entity target)
        {
            var chased = _chased[unit];
            bool isNoted = chased.WalkLeft <= 0f && chased.RememberedTick + 1 == _tick;
            if (chased.Unit != Entity.Null && (chased.WalkLeft > 0f || isNoted)
                && Living.IsStillAliveInLocationOf(chased.Unit, unit, chased.RememberedTick, _fallen)
                && (!isNoted || (HasPathTo(unit, _transforms[chased.Unit].Position.xy) && TryRememberLongWay(unit, chased.Unit, body))))
            {
                target = chased.Unit;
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
        /// first call pays for the step before, whatever that was for. The tick that turned a note into a memory (TryRecall) is free, as
        /// one in which the ordinary rules hold the target.
        /// </summary>
        public void Spend(Entity unit)
        {
            var chased = _chased[unit];
            if (chased.RememberedTick == _tick || _paths[unit].IsHeld)
            {
                return;
            }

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

        /// <summary>Movement has planned the unit's way to where the target is. Not in the tick it sets out: movement comes after this.</summary>
        private bool HasPathTo(Entity unit, float2 targetPosition)
        {
            if (_waypoints[unit].Length == 0)
            {
                return false;
            }

            var path = _paths.GetRefRO(unit);
            return !path.ValueRO.PathFailed && math.distance(path.ValueRO.PlannedTarget, targetPosition) <= _movement.RetargetDistance;
        }

        /// <summary>
        /// Remembers the target the unit's path leads to with the whole walk, when the way ahead is longer than the straight line by
        /// more than DetourPercent. That line is measured to the path's end, so a target that moved since makes no false detour. Most
        /// units walk straight, on a single waypoint, and end the question there.
        /// </summary>
        private bool TryRememberLongWay(Entity unit, Entity target, in UnitBody body)
        {
            var waypoints = _waypoints[unit];
            if (waypoints.Length <= 1)
            {
                return false;
            }

            float way = default(PathLength).From(body.Position, waypoints);
            float straight = math.distance(body.Position, waypoints[waypoints.Length - 1].Position);
            if (way <= straight * (1f + _decisions.DetourPercent / 100f))
            {
                return false;
            }

            _chased[unit] = new ChasedTarget { Unit = target, WalkLeft = way * (1f + _decisions.ChaseRoomPercent / 100f), RememberedTick = _tick };
            return true;
        }
    }
}
