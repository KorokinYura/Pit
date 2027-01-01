using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Says whom the slot the player aims at a unit (<see cref="Aiming.Kind"/>) names at a screen point, or by a member's entry on
    /// the group panel: the living enemy, the living member of the group or the dead member's body drawn there, by whom the skill
    /// is for (<see cref="Aiming.Target"/>), whoever else stands in front, near or far and behind a wall too: the character walks
    /// up to one out of reach (ManualOrders), but nobody steps back from one nearer than the skill's minimum range, and that use is
    /// refused ("Too close.", or in the words for a blocked way). The one answer for the click and the outline. That refusal, whether
    /// a path leads there and whether the unit would take the effect only the simulation says, after the click. Reads the world only.
    /// </summary>
    public sealed class AimedUnitReader
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly WorldPointer _pointer;
        private readonly Aiming _aiming;

        public AimedUnitReader(World world, WatchedLocation watched, WorldPointer pointer, Aiming aiming)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _pointer = pointer;
            _aiming = aiming;
        }

        /// <summary>What a click says where nobody is whom the aimed skill is for.</summary>
        public string NobodyThere => _aiming.Target switch
        {
            SkillTarget.FallenAlly => "Nobody to raise there.",
            SkillTarget.Ally => HandUseRefusal.NoAllyThere,
            _ => HandUseRefusal.NoEnemyThere,
        };

        private bool IsAtUnit => _aiming.IsOn && _aiming.Kind == AimKind.Unit;

        /// <summary>
        /// Whom the slot names under the cursor: the member whose entry on the group panel it is on, and nobody beside that one, else
        /// who stands or lies there; false for nobody, over the rest of the UI and while no unit is aimed at.
        /// </summary>
        public bool TryRead(out Entity unit)
        {
            if (_aiming.HoveredMember != Entity.Null)
            {
                return TryRead(_aiming.HoveredMember, out unit, out _);
            }

            unit = Entity.Null;
            return !_aiming.IsOverUi && TryRead(_aiming.Cursor, out unit, out _);
        }

        /// <summary>
        /// Whom the slot names at a screen point; false for nobody. A body there that can't be raised any more, and a member who knows a
        /// skill that skips those who do, give the <paramref name="refusal"/> the player reads; null when there is none (<see cref="NobodyThere"/>).
        /// </summary>
        public bool TryRead(Vector2 cursor, out Entity unit, out string? refusal)
        {
            unit = Entity.Null;
            refusal = null;
            return IsAtUnit && TryPick(cursor, out var picked) && TryName(picked, out unit, out refusal);
        }

        /// <summary>
        /// The same for a character pointed at by its entry on the group panel, wherever it is: what its figure under the cursor
        /// would give. False for anybody while the skill is for an enemy.
        /// </summary>
        public bool TryRead(Entity member, out Entity unit, out string? refusal)
        {
            unit = Entity.Null;
            refusal = null;
            return IsAtUnit && TryName(member, out unit, out refusal);
        }

        /// <summary>The front one drawn at the point, of the kind the skill is for.</summary>
        private bool TryPick(Vector2 cursor, out Entity unit)
        {
            return _aiming.Target switch
            {
                SkillTarget.FallenAlly => _pointer.TryPickBody(cursor, out unit),
                SkillTarget.Ally => _pointer.TryPickUnit(cursor, TeamKind.Players, out unit),
                _ => _pointer.TryPickUnit(cursor, TeamKind.Enemies, out unit),
            };
        }

        /// <summary>Whether the one pointed at can be named: a tick may have killed or raised it since it was drawn.</summary>
        private bool TryName(Entity pointedAt, out Entity unit, out string? refusal)
        {
            bool isBodyHere = _aiming.Target == SkillTarget.FallenAlly && _pointer.HasBodyOf(pointedAt);
            bool isMember = _aiming.Target == SkillTarget.Ally && _watched.IsLivingMember(pointedAt);
            bool isKnower = isMember && _aiming.SkipsItsKnowers && KnowsAimedSkill(pointedAt);
            bool isNamed = _aiming.Target switch
            {
                SkillTarget.FallenAlly => isBodyHere && IsLying(pointedAt),
                SkillTarget.Ally => isMember && !isKnower,
                _ => IsLivingEnemy(pointedAt),
            };
            unit = isNamed ? pointedAt : Entity.Null;
            refusal = isKnower ? HandUseRefusal.KnowsSkill : isBodyHere && !isNamed ? HandUseRefusal.NoLongerRaisable : null;
            return isNamed;
        }

        private bool KnowsAimedSkill(Entity member)
        {
            return _entityManager.HasBuffer<KnownSkill>(member)
                && default(KnownLevels).IndexOf(_entityManager.GetBuffer<KnownSkill>(member, isReadOnly: true), _aiming.SkillId) >= 0;
        }

        private bool IsLivingEnemy(Entity unit)
        {
            return _entityManager.HasComponent<Team>(unit)
                && _entityManager.GetComponentData<Team>(unit).Value == TeamKind.Enemies
                && _entityManager.HasComponent<Dead>(unit)
                && !_entityManager.IsComponentEnabled<Dead>(unit);
        }

        /// <summary>Whether the member's body lies there to be raised; false for one that lives, has no body or already gets up.</summary>
        private bool IsLying(Entity member)
        {
            if (!_entityManager.HasComponent<Fallen>(member) || !_entityManager.IsComponentEnabled<Fallen>(member))
            {
                return false;
            }

            var body = _entityManager.GetComponentData<Fallen>(member).Body;
            return _entityManager.HasComponent<FallenBody>(body) && !_entityManager.GetComponentData<FallenBody>(body).IsRising;
        }
    }
}
