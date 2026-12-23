using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Says whom the slot the player aims at a unit (<see cref="Aiming.Kind"/>) names at a screen point: the living enemy, the
    /// living member of the group or the dead member's body drawn there, by whom the skill is for (<see cref="Aiming.Target"/>),
    /// whoever else stands in front, near or far and behind a wall too, since the character walks up to it (ManualOrders). The one
    /// answer for the click and the outline. Whether a path leads there and whether the unit would take the effect only the
    /// simulation says, after the click. Reads the world only.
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

        /// <summary>Whom the slot names under the cursor; false for nobody, over the UI and while no unit is aimed at.</summary>
        public bool TryRead(out Entity unit)
        {
            unit = Entity.Null;
            return !_aiming.IsOverUi && TryRead(_aiming.Cursor, out unit, out _);
        }

        /// <summary>
        /// Whom the slot names at a screen point; false for nobody. A body there that can't be raised any more gives the
        /// <paramref name="refusal"/> the player reads; null when there is none (<see cref="NobodyThere"/>).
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

            if (isRaising && !IsLying(picked))
            {
                refusal = HandUseRefusal.NoLongerRaisable;
                return false;
            }

            unit = picked;
            return true;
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
