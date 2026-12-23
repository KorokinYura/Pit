using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Says whom the slot the player aims at a unit (<see cref="Aiming.Kind"/>) names at a screen point: the dead member whose
    /// drawn body is there, while the slot's skill reaches it. The one answer for the click, the slot's second press and the
    /// outline. The reach is judged as the simulation judges the use (RaiseTargets.PickByHand): CombatRules.ReachOf from where the
    /// user stands in the newest tick, not from its drawn feet, which trail it. Reads the world only.
    /// </summary>
    public sealed class AimedUnitReader
    {
        /// <summary>What a click says where <see cref="TryRead(Vector2, out Entity, out string?)"/> finds nobody.</summary>
        public const string NobodyThere = "Nobody to raise there.";

        private readonly EntityManager _entityManager;
        private readonly WorldPointer _pointer;
        private readonly Aiming _aiming;
        private readonly EntityQuery _contentQuery;
        private readonly EntityQuery _rulesQuery;

        public AimedUnitReader(World world, WorldPointer pointer, Aiming aiming)
        {
            _entityManager = world.EntityManager;
            _pointer = pointer;
            _aiming = aiming;
            // Owned by the world and disposed with it.
            _contentQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _rulesQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
        }

        /// <summary>Whom the slot names under the cursor; false for nobody, over the UI and while no unit is aimed at.</summary>
        public bool TryRead(out Entity unit)
        {
            unit = Entity.Null;
            return !_aiming.IsOverUi && TryRead(_aiming.Cursor, out unit, out _);
        }

        /// <summary>
        /// Whom the slot names at a screen point; false for nobody. The body there that it can't raise gives the
        /// <paramref name="refusal"/> the player reads; null when there is none. A tick since the
        /// last <see cref="Aiming.Sync"/> may have taken the user away, so the caller asks <see cref="CharacterOrders.TakesOrders"/>
        /// first.
        /// </summary>
        public bool TryRead(Vector2 cursor, out Entity unit, out string? refusal)
        {
            unit = Entity.Null;
            refusal = null;
            if (!_aiming.IsOn || _aiming.Kind != AimKind.Unit || !_pointer.TryPickBody(cursor, out var picked))
            {
                return false;
            }

            if (!TryFindBody(picked, out var body))
            {
                refusal = HandUseRefusal.NoLongerRaisable;
                return false;
            }

            if (!IsInReach(body))
            {
                refusal = HandUseRefusal.TooFarToRaise;
                return false;
            }

            unit = picked;
            return true;
        }

        private bool IsInReach(in UnitBody target)
        {
            if (!_contentQuery.TryGetSingleton<ContentDatabase>(out var content) || !_rulesQuery.TryGetSingleton<CombatRules>(out var rules))
            {
                return false;
            }

            int index = content.Blob.Value.FindSkill(_aiming.SkillId);
            if (index < 0)
            {
                return false;
            }

            var user = _aiming.Character;
            var body = new UnitBody(_entityManager.GetComponentData<LocalTransform>(user).Position.xy, _entityManager.GetComponentData<BodyRadius>(user).Value);
            return rules.ReachOf(ref content.Blob.Value.Skills[index], _entityManager.GetComponentData<FinalStats>(user).Value).IsInRange(body, target);
        }

        /// <summary>
        /// What the reach to a fallen member is measured to: the point its body lies at (a world position). False for one that lives,
        /// has no body or already gets up.
        /// </summary>
        private bool TryFindBody(Entity member, out UnitBody lying)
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
