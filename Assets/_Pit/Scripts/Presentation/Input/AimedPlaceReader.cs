using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Says where the skill the player aims would go, past its reach too, where its user walks up first, by the simulation's own
    /// rules (CombatRules, SkillAim, ShotLine, KnownUpgrades), from where its user is drawn. For one aimed at a unit only how far
    /// it reaches: whom it names is <see cref="AimedUnitReader"/>'s. Reads the world only.
    /// </summary>
    public sealed class AimedPlaceReader
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly UnitViews _units;
        private readonly IsoProjection _projection;
        private readonly WorldPointer _pointer;
        private readonly Aiming _aiming;
        private readonly EntityQuery _contentQuery;
        private readonly EntityQuery _rulesQuery;
        private readonly EntityQuery _physicsQuery;

        public AimedPlaceReader(World world, WatchedLocation watched, UnitViews units, IsoProjection projection, WorldPointer pointer, Aiming aiming)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _units = units;
            _projection = projection;
            _pointer = pointer;
            _aiming = aiming;
            // Owned by the world and disposed with it.
            _contentQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _rulesQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
            _physicsQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<PhysicsWorldSingleton>());
        }

        /// <summary>False when nothing is aimed or its user isn't drawn. Call after <see cref="UnitViews.Sync"/> and <see cref="Aiming.Sync"/> of the same frame.</summary>
        public bool TryRead(out AimedPlace place)
        {
            return TryRead(_aiming.Cursor, out place);
        }

        /// <summary>
        /// Where the skill would go with the cursor at a screen point: what a strike there is judged by. Callable at any time of
        /// the frame, before its syncs too: it reads the user's feet as they were last drawn. A tick since then may have taken the
        /// user away, so the caller asks <see cref="CharacterOrders.TakesOrders"/> first. False as for
        /// <see cref="TryRead(out AimedPlace)"/>.
        /// </summary>
        public bool TryRead(Vector2 cursor, out AimedPlace place)
        {
            place = default;
            if (!_aiming.IsOn
                || !_units.TryGetViewPosition(_aiming.Character, out var feet)
                || !_contentQuery.TryGetSingleton<ContentDatabase>(out var content)
                || !_rulesQuery.TryGetSingleton<CombatRules>(out var rules))
            {
                return false;
            }

            int index = content.Blob.Value.FindSkill(_aiming.SkillId);
            if (index < 0)
            {
                return false;
            }

            ref var skill = ref content.Blob.Value.Skills[index];
            var user = _projection.ToLocal(feet);
            var body = new UnitBody(user, _entityManager.GetComponentData<BodyRadius>(_aiming.Character).Value);
            var stats = _entityManager.GetComponentData<FinalStats>(_aiming.Character).Value;
            int level = default(KnownLevels).LevelIn(_entityManager.GetBuffer<KnownSkill>(_aiming.Character, isReadOnly: true), ref skill);
            var reach = rules.ReachOf(ref skill, level, stats);
            if (_aiming.Kind == AimKind.Unit)
            {
                // The reach to a unit goes from the user's edge.
                place = new AimedPlace(user, body.Radius + reach.Range);
                return true;
            }

            // Local to the location, so that no float is lost to a far origin.
            var aim = new SkillAim { Kind = AimKind.Place, Place = _pointer.GroundAt(cursor) };
            if (skill.Target == SkillTarget.EnemiesInCone)
            {
                place = new AimedPlace(rules.ConeOf(ref skill, level, body, aim.DirectionFrom(user, ref skill), stats));
                return true;
            }

            // Past the range the user walks up to where the line is clear, so what stands in the way from here says nothing.
            bool isBlocked = reach.IsPointInRange(body, aim.Place) && IsBlocked(user, aim, ref skill);
            place = new AimedPlace(user, reach.Range, aim.Place, skill.AreaRadiusWith(ExtraRadius(ref content.Blob.Value)), isBlocked);
            return true;
        }

        /// <summary>What the user's upgrades, with the gear it wears, add to the skill's area.</summary>
        private float ExtraRadius(ref ContentBlob content)
        {
            var gear = default(SkillRequirements).GearOf(_entityManager.GetBuffer<EquipmentSlot>(_aiming.Character, isReadOnly: true), ref content);
            var known = _entityManager.GetBuffer<KnownSkill>(_aiming.Character, isReadOnly: true);
            return default(KnownUpgrades).BonusOf(_aiming.SkillId, known, gear, ref content).AreaRadius;
        }

        /// <summary>Whether a wall closes the line the skill needs to the local place; the walls as of the newest tick.</summary>
        private bool IsBlocked(float2 user, in SkillAim aim, ref SkillBlob skill)
        {
            if (!skill.NeedsLine)
            {
                return false;
            }

            // The physics world is built in jobs: only a skill that needs a line waits for them.
            _physicsQuery.CompleteDependency();
            if (!_physicsQuery.TryGetSingleton<PhysicsWorldSingleton>(out var physics))
            {
                return false;
            }

            var inWorld = new SkillAim { Kind = AimKind.Place, Place = _watched.Origin + aim.Place };
            return !inWorld.IsLineClear(_watched.Origin + user, ref skill, new ShotLine(physics.CollisionWorld));
        }
    }
}
