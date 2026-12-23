using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The dead member of its group a character on autobattle raises, or walks to so as to raise it: the first in the group's
    /// order whose body can be raised (FallenReach) and that nobody raises already (IsBeingRaised). The characters of a location
    /// decide one after another in a fixed order (CharacterDecisionSystem), each seeing what those before it chose, so two never
    /// raise the same one. The caller asks first whether the skill can be used at all (SkillUsability), and for the walk whether
    /// any body lies in the location (DecisionContext.HasBodies). And whom a use by hand raises (PickByHand).
    /// </summary>
    internal struct RaiseTargets
    {
        /// <summary>One whose body lies in the skill's range, whether an enemy is near or not.</summary>
        public bool TryFindInRange(Entity character, ref SkillBlob skill, ref DecisionContext context, out Entity member)
        {
            member = Entity.Null;
            var group = context.GroupMembers[character].Group;
            if (!context.HasBodies || !context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var reach = context.ReachOf(character, ref skill);
            var body = context.Body(character);
            var members = context.GroupEntries[group];
            for (int i = 0; i < members.Length; i++)
            {
                var candidate = members[i].Character;
                if (context.FallenReach.TryFindPlace(candidate, context.LocationIndex, out var place)
                    && reach.IsInRange(body, new UnitBody(place, 0f))
                    && !IsBeingRaised(candidate, members, ref context))
                {
                    member = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// One whose body lies within the character's SearchRadius (edge distance) where it can walk to: <paramref name="place"/>.
        /// A body its path just failed to is dropped as an enemy is (DropUnreachable) and passed over meanwhile, so the character
        /// goes on with everything else instead of trying the same way in every tick.
        /// </summary>
        public bool TryFindToWalkTo(Entity character, in NavGridView map, ref DecisionContext context, out float2 place)
        {
            place = default;
            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var members = context.GroupEntries[group];
            DropUnreachable(character, members, ref context);
            // Asked after the drop, which may have just begun the hold.
            if (context.IsWalkHeld(character))
            {
                return false;
            }

            var body = context.Body(character);
            float searchRadius = context.SearchRadii[character].Value;
            var startCell = map.ToCell(body.Position);
            var dropped = context.DroppedTargets[character].Entries;
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (context.FallenReach.TryFindPlace(member, context.LocationIndex, out var lying)
                    && body.EdgeDistanceTo(lying) <= searchRadius
                    && !context.IsDropped(dropped, member)
                    && map.AreConnected(startCell, map.ToCell(lying))
                    && !IsBeingRaised(member, members, ref context))
                {
                    place = lying;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whom a use by hand raises. A unit the player named is binding: that member while its body can be raised and lies in the
        /// skill's range, raised by another already or not, else nobody. With none named the nearest body in range that nobody
        /// raises, and with each of them being raised the nearest of those (ties by PersistentId). Entity.Null for nobody.
        /// </summary>
        public Entity PickByHand(Entity character, in SkillAim aim, ref SkillBlob skill, ref DecisionContext context)
        {
            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return Entity.Null;
            }

            bool isNamed = aim.Kind == AimKind.Unit;
            var reach = context.ReachOf(character, ref skill);
            var body = context.Body(character);
            var members = context.GroupEntries[group];
            var best = Entity.Null;
            float bestDistance = float.MaxValue;
            bool isBestRaised = false;
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (isNamed && member != aim.Unit)
                {
                    continue;
                }

                if (!context.FallenReach.TryFindPlace(member, context.LocationIndex, out var place) || !reach.IsInRange(body, new UnitBody(place, 0f)))
                {
                    continue;
                }

                if (isNamed)
                {
                    return member;
                }

                bool isRaised = IsBeingRaised(member, members, ref context);
                float distance = math.distance(body.Position, place);
                bool isBetter = best == Entity.Null
                    || (isRaised == isBestRaised ? IsNearer(member, distance, best, bestDistance, ref context) : isBestRaised);
                if (isBetter)
                {
                    best = member;
                    bestDistance = distance;
                    isBestRaised = isRaised;
                }
            }

            return best;
        }

        /// <summary>
        /// When the character's path search of the previous tick failed, the dead member whose body lies nearest the point it
        /// searched for, within RetargetDistance of it (ties by PersistentId), joins its DroppedTarget (DecisionContext.Drop):
        /// one a failure, as AutobattleTargets drops an enemy.
        /// </summary>
        private void DropUnreachable(Entity character, DynamicBuffer<GroupMemberEntry> members, ref DecisionContext context)
        {
            if (!context.HasWalkJustFailed(character, out var searchedFor))
            {
                return;
            }

            var nearest = Entity.Null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (!context.FallenReach.TryFindPlace(member, context.LocationIndex, out var place))
                {
                    continue;
                }

                float distance = math.distance(place, searchedFor);
                if (distance <= context.RetargetDistance && (nearest == Entity.Null || IsNearer(member, distance, nearest, nearestDistance, ref context)))
                {
                    nearest = member;
                    nearestDistance = distance;
                }
            }

            if (nearest != Entity.Null)
            {
                context.Drop(character, nearest);
            }
        }

        private bool IsNearer(Entity member, float distance, Entity other, float otherDistance, ref DecisionContext context)
        {
            return distance < otherDistance
                || (distance == otherDistance && context.PersistentIds[member].Value < context.PersistentIds[other].Value);
        }

        /// <summary>
        /// A living member of the group, the asking one too, is raising it: it swings with a skill that raises the dead on it, or
        /// means to start that in this tick. SkillExecutionSystem ends every intent in the tick it was made in, so an enabled one is
        /// this tick's; a swing that landed has made the body rise before the next decision (FallenReach refuses it then).
        /// </summary>
        private bool IsBeingRaised(Entity member, DynamicBuffer<GroupMemberEntry> members, ref DecisionContext context)
        {
            var living = new LivingUnits(context.Teams, context.Dead, context.Entities);
            for (int i = 0; i < members.Length; i++)
            {
                var raiser = members[i].Character;
                if (!living.IsAlive(raiser))
                {
                    continue;
                }

                // Both keep their last values while disabled.
                if (context.Swings.IsComponentEnabled(raiser))
                {
                    var swing = context.Swings[raiser];
                    if (swing.Target == member && Raises(swing.SkillId, ref context))
                    {
                        return true;
                    }
                }

                if (context.ActionIntents.IsComponentEnabled(raiser))
                {
                    var intent = context.ActionIntents[raiser];
                    if (intent.Target == member && Raises(intent.SkillId, ref context))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool Raises(ContentId skillId, ref DecisionContext context)
        {
            int skillIndex = context.Content.Value.FindSkill(skillId);
            return skillIndex >= 0 && context.Content.Value.Skills[skillIndex].Revives;
        }
    }
}
