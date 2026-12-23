using Pit.Sim.Combat;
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
    /// <summary>
    /// Picks the targets of a manually controlled character that the player did not name: of a skill used by hand from the
    /// skill bar (Pick), and of the basic attack of an idle one (NearestEnemy). Entity.Null when none is in range.
    /// </summary>
    public struct HandUseTarget
    {
        private UnitSensor _sensor;
        private ShotLine _line;
        private CombatRules _rules;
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
            in ShotLine line,
            in CombatRules rules,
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
            _line = line;
            _rules = rules;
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
        /// Self and Group: the character itself. A skill used on enemies: <paramref name="aimedEnemy"/> (the living enemy here the
        /// player pointed at, Entity.Null without one) while the skill's reach covers it, else <paramref name="attackTarget"/>
        /// (the one its attack order names, Entity.Null without one) while the reach covers that, else the nearest enemy it
        /// covers, else, for a shot whose line to all of them is blocked, the nearest in range, which the swing start then
        /// refuses (NoClearLine). Ally: the living member of its group in this location and in range, itself included, with
        /// the lowest health share (ties by PersistentId). Whom a skill raises: RaiseTargets.PickByHand.
        /// </summary>
        public Entity Pick(Entity character, int locationIndex, Entity aimedEnemy, Entity attackTarget, ref SkillBlob skill)
        {
            var reach = _rules.ReachOf(ref skill, _stats[character].Value);
            switch (skill.Target)
            {
                case SkillTarget.Self:
                case SkillTarget.Group:
                    return character;

                case SkillTarget.Enemy:
                case SkillTarget.EnemiesAround:
                case SkillTarget.EnemiesInCone:
                    return PickEnemy(character, aimedEnemy, attackTarget, reach);

                case SkillTarget.Ally:
                    return PickAlly(character, locationIndex, reach);

                default:
                    return Entity.Null;
            }
        }

        /// <summary>
        /// The nearest enemy the reach covers; when a shot has a clear line to none of those in range, the nearest of them,
        /// and <paramref name="isCovered"/> is false. Entity.Null with none in range. A shot casts one ray per enemy, nearest
        /// first, up to the first clear one.
        /// </summary>
        public Entity NearestEnemy(Entity character, in SkillReach reach, out bool isCovered)
        {
            var body = Body(character);
            if (!reach.NeedsLine)
            {
                isCovered = _sensor.TryFindNearest(body, reach.Range, CollisionLayers.Enemy, character, out var found);
                return found;
            }

            var inRange = new NativeList<SensedUnit>(16, Allocator.Temp);
            _sensor.CollectNearestFirst(body, reach.Range, CollisionLayers.Enemy, character, ref inRange);
            var nearest = inRange.Length > 0 ? inRange[0].Unit : Entity.Null;
            isCovered = false;
            for (int i = 0; i < inRange.Length && !isCovered; i++)
            {
                if (reach.Covers(body, Body(inRange[i].Unit), _line))
                {
                    nearest = inRange[i].Unit;
                    isCovered = true;
                }
            }

            inRange.Dispose();
            return nearest;
        }

        private Entity PickEnemy(Entity character, Entity aimedEnemy, Entity attackTarget, in SkillReach reach)
        {
            if (IsCovered(character, aimedEnemy, reach))
            {
                return aimedEnemy;
            }

            return IsCovered(character, attackTarget, reach) ? attackTarget : NearestEnemy(character, reach, out _);
        }

        /// <summary>There is such an enemy and the reach covers it.</summary>
        private bool IsCovered(Entity character, Entity enemy, in SkillReach reach)
        {
            return enemy != Entity.Null && reach.Covers(Body(character), Body(enemy), _line);
        }

        private Entity PickAlly(Entity character, int locationIndex, in SkillReach reach)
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
                    && reach.IsInRange(body, Body(member))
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
