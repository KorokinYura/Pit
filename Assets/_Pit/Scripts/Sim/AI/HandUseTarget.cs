using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>Picks the target of a skill the player uses by hand from the skill bar. Entity.Null when none is in range.</summary>
    public struct HandUseTarget
    {
        private UnitSensor _sensor;
        private LivingUnits _living;
        [ReadOnly] private ComponentLookup<PersistentId> _persistentIds;
        [ReadOnly] private ComponentLookup<LocalTransform> _transforms;
        [ReadOnly] private ComponentLookup<BodyRadius> _radii;
        [ReadOnly] private ComponentLookup<Health> _healths;
        [ReadOnly] private ComponentLookup<FinalStats> _stats;
        [ReadOnly] private ComponentLookup<GroupMember> _groupMembers;
        [ReadOnly] private BufferLookup<GroupMemberEntry> _groupEntries;

        public HandUseTarget(
            UnitSensor sensor,
            LivingUnits living,
            ComponentLookup<PersistentId> persistentIds,
            ComponentLookup<LocalTransform> transforms,
            ComponentLookup<BodyRadius> radii,
            ComponentLookup<Health> healths,
            ComponentLookup<FinalStats> stats,
            ComponentLookup<GroupMember> groupMembers,
            BufferLookup<GroupMemberEntry> groupEntries)
        {
            _sensor = sensor;
            _living = living;
            _persistentIds = persistentIds;
            _transforms = transforms;
            _radii = radii;
            _healths = healths;
            _stats = stats;
            _groupMembers = groupMembers;
            _groupEntries = groupEntries;
        }

        /// <summary>
        /// Self and Group: the character itself. Enemy: <paramref name="attackTarget"/> (the living enemy here its attack
        /// order names, Entity.Null without one) while it is in range, else the nearest enemy in range. Ally: the living
        /// member of its group in this location and in range, itself included, with the lowest health share (ties by PersistentId).
        /// </summary>
        public Entity Pick(Entity character, int locationIndex, Entity attackTarget, ref SkillBlob skill)
        {
            switch (skill.Target)
            {
                case SkillTarget.Self:
                case SkillTarget.Group:
                    return character;

                case SkillTarget.Enemy:
                    return PickEnemy(character, attackTarget, skill.Range);

                case SkillTarget.Ally:
                    return PickAlly(character, locationIndex, skill.Range);

                default:
                    return Entity.Null;
            }
        }

        private Entity PickEnemy(Entity character, Entity attackTarget, float range)
        {
            var body = Body(character);
            if (attackTarget != Entity.Null && body.EdgeDistanceTo(Body(attackTarget)) <= range)
            {
                return attackTarget;
            }

            return _sensor.TryFindNearest(body, range, CollisionLayers.Enemy, character, out var nearest) ? nearest : Entity.Null;
        }

        private Entity PickAlly(Entity character, int locationIndex, float range)
        {
            var group = _groupMembers[character].Group;
            if (!_groupEntries.HasBuffer(group))
            {
                return Entity.Null;
            }

            var body = Body(character);
            var members = _groupEntries[group];
            var lowest = Entity.Null;
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (_living.IsAliveIn(member, locationIndex)
                    && body.EdgeDistanceTo(Body(member)) <= range
                    && (lowest == Entity.Null || HasLowerShare(member, lowest)))
                {
                    lowest = member;
                }
            }

            return lowest;
        }

        /// <summary>Whether the unit's share of its max health is lower than the other's, or equal with a lower PersistentId; integers only.</summary>
        private bool HasLowerShare(Entity unit, Entity other)
        {
            long share = (long)_healths[unit].Current * _stats[other].Value.MaxHp;
            long otherShare = (long)_healths[other].Current * _stats[unit].Value.MaxHp;
            return share < otherShare || (share == otherShare && _persistentIds[unit].Value < _persistentIds[other].Value);
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
        }
    }
}
