using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Says whom the slot the player aims at a unit (<see cref="Aiming.Kind"/>) names at a screen point, while its skill can be used
    /// on that one from here: the living enemy, the living member of the group or the dead member's body drawn there, by whom the
    /// skill is for (<see cref="Aiming.Target"/>), whoever else stands in front. The one answer for the click, the slot's second
    /// press and the outline. The reach and a shot's line are judged as the simulation judges the use (CombatRules.ReachOf,
    /// SkillReach, ShotLine) from where the units stand in the newest tick, not from their drawn feet, which trail it. Reads the
    /// world only.
    /// </summary>
    public sealed class AimedUnitReader
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly WorldPointer _pointer;
        private readonly Aiming _aiming;
        private readonly EntityQuery _contentQuery;
        private readonly EntityQuery _rulesQuery;
        private readonly EntityQuery _clockQuery;
        private readonly EntityQuery _physicsQuery;
        // The last line asked for, and the tick whose walls it was asked in; none before the first.
        private (uint Tick, float2 From, float2 To)? _line;
        private bool _isLineClear;

        public AimedUnitReader(World world, WatchedLocation watched, WorldPointer pointer, Aiming aiming)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _pointer = pointer;
            _aiming = aiming;
            // Owned by the world and disposed with it.
            _contentQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _rulesQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
            _clockQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            _physicsQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<PhysicsWorldSingleton>());
        }

        /// <summary>How many rays were cast at walls, for tests.</summary>
        public int Rays { get; private set; }

        /// <summary>What a click, or an attack's slot pressed again, says where nobody is whom the aimed skill is for.</summary>
        public string NobodyThere => _aiming.Target switch
        {
            SkillTarget.FallenAlly => "Nobody to raise there.",
            SkillTarget.Ally => HandUseRefusal.NoAllyThere,
            _ => HandUseRefusal.NoEnemyThere,
        };

        /// <summary>Whom the slot names under the cursor; false for nobody, over the UI and while no unit is aimed at.</summary>
        public bool TryRead(out Entity unit)
        {
            unit = Entity.Null;
            return !_aiming.IsOverUi && TryRead(_aiming.Cursor, out unit, out _);
        }

        /// <summary>
        /// Whom the slot names at a screen point; false for nobody. The one there that it can't be used on gives the
        /// <paramref name="refusal"/> the player reads; null when there is none (<see cref="NobodyThere"/>). A tick since the
        /// last <see cref="Aiming.Sync"/> may have taken the user away, so the caller asks <see cref="CharacterOrders.TakesOrders"/>
        /// first.
        /// </summary>
        public bool TryRead(Vector2 cursor, out Entity unit, out string? refusal)
        {
            unit = Entity.Null;
            refusal = null;
            if (!_aiming.IsOn || _aiming.Kind != AimKind.Unit)
            {
                return false;
            }

            bool isRaising = _aiming.Target == SkillTarget.FallenAlly;
            if (!(isRaising ? _pointer.TryPickBody(cursor, out var picked) : TryPickLiving(cursor, out picked)))
            {
                return false;
            }

            if (!isRaising)
            {
                refusal = RefusalAt(BodyOf(picked), HandUseRefusal.OutOfRange);
            }
            else if (TryFindLying(picked, out var lying))
            {
                refusal = RefusalAt(lying, HandUseRefusal.TooFarToRaise);
            }
            else
            {
                refusal = HandUseRefusal.NoLongerRaisable;
            }

            unit = refusal == null ? picked : Entity.Null;
            return refusal == null;
        }

        /// <summary>The front one of the kind the skill is for; a tick may have killed it since it was drawn.</summary>
        private bool TryPickLiving(Vector2 cursor, out Entity unit)
        {
            if (_aiming.Target == SkillTarget.Ally)
            {
                return _pointer.TryPickUnit(cursor, TeamKind.Players, out unit) && _watched.IsLivingMember(unit);
            }

            return _pointer.TryPickUnit(cursor, TeamKind.Enemies, out unit) && _entityManager.HasComponent<Dead>(unit) && !_entityManager.IsComponentEnabled<Dead>(unit);
        }

        /// <summary>Why the user can't use the skill on a body there from where it stands; null when it can.</summary>
        private string? RefusalAt(in UnitBody target, string tooFar)
        {
            if (!_contentQuery.TryGetSingleton<ContentDatabase>(out var content) || !_rulesQuery.TryGetSingleton<CombatRules>(out var rules))
            {
                return tooFar;
            }

            int index = content.Blob.Value.FindSkill(_aiming.SkillId);
            if (index < 0)
            {
                return tooFar;
            }

            var user = BodyOf(_aiming.Character);
            var reach = rules.ReachOf(ref content.Blob.Value.Skills[index], _entityManager.GetComponentData<FinalStats>(_aiming.Character).Value);
            if (!reach.IsInRange(user, target))
            {
                return tooFar;
            }

            return reach.NeedsLine && !IsLineClear(user.Position, target.Position) ? ShotLine.NotClear : null;
        }

        /// <summary>
        /// Whether no wall stands between the two, by the walls of the newest tick; asked again in the same tick from and to the same
        /// places it casts no other ray.
        /// </summary>
        private bool IsLineClear(float2 from, float2 to)
        {
            _clockQuery.TryGetSingleton<SimClock>(out var clock);
            var line = (clock.Tick, from, to);
            if (_line is { } last && last.Equals(line))
            {
                return _isLineClear;
            }

            // The physics world is built in jobs: only a shot waits for them.
            _physicsQuery.CompleteDependency();
            if (!_physicsQuery.TryGetSingleton<PhysicsWorldSingleton>(out var physics))
            {
                return true;
            }

            Rays++;
            _line = line;
            _isLineClear = new ShotLine(physics.CollisionWorld).IsClear(from, to);
            return _isLineClear;
        }

        private UnitBody BodyOf(Entity unit)
        {
            return new UnitBody(_entityManager.GetComponentData<LocalTransform>(unit).Position.xy, _entityManager.GetComponentData<BodyRadius>(unit).Value);
        }

        /// <summary>
        /// What the reach to a fallen member is measured to: the point its body lies at (a world position). False for one that lives,
        /// has no body or already gets up.
        /// </summary>
        private bool TryFindLying(Entity member, out UnitBody lying)
        {
            lying = default;
            if (!_entityManager.HasComponent<Fallen>(member) || !_entityManager.IsComponentEnabled<Fallen>(member))
            {
                return false;
            }

            var body = _entityManager.GetComponentData<Fallen>(member).Body;
            if (!_entityManager.HasComponent<FallenBody>(body) || _entityManager.GetComponentData<FallenBody>(body).IsRising)
            {
                return false;
            }

            lying = new UnitBody(_entityManager.GetComponentData<LocalTransform>(body).Position.xy, 0f);
            return true;
        }
    }
}
