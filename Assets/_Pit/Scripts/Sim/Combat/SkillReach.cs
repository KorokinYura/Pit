using Pit.Sim.Physics;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// How far a user's skill reaches and whether it needs a clear line there (CombatRules.ReachOf makes it): the one range
    /// check of the skills used on an enemy, an ally or at a point, shared by the AI, a use by hand, the swing start and the impact.
    /// </summary>
    public readonly struct SkillReach
    {
        /// <summary>The farthest edge distance to the target.</summary>
        public readonly float Range;
        /// <summary>The skill flies, so no wall may stand between the two.</summary>
        public readonly bool NeedsLine;

        public SkillReach(float range, bool needsLine)
        {
            Range = range;
            NeedsLine = needsLine;
        }

        /// <summary>The same range counted from the user's center, as it is for a skill used at a point.</summary>
        public SkillReach FromCenterOf(in UnitBody user)
        {
            return new SkillReach(Range - user.Radius, NeedsLine);
        }

        /// <summary>
        /// Whether a skill used at a point reaches this one from where the user stands, the line aside: asked by the simulation and
        /// by whoever shows the player what a click there would do.
        /// </summary>
        public bool IsPointInRange(in UnitBody user, float2 point)
        {
            return FromCenterOf(user).IsInRange(user, new UnitBody(point, 0f));
        }

        /// <summary>The distance alone; for whether the skill can be used now ask <see cref="Covers"/>.</summary>
        public bool IsInRange(in UnitBody user, in UnitBody target)
        {
            return user.EdgeDistanceTo(target) <= Range;
        }

        /// <summary>
        /// The user can use the skill on the target from where it stands. The line costs a ray, so it is asked for only for a
        /// shot that is in range.
        /// </summary>
        public bool Covers(in UnitBody user, in UnitBody target, in ShotLine line)
        {
            return IsInRange(user, target) && (!NeedsLine || line.IsClear(user.Position, target.Position));
        }

        /// <summary>
        /// The MoveIntent.StopDistance of a user that walks toward a target the skill does not cover yet: up to the range,
        /// or, in range with only the line missing, all the way to the target's edge. The intent measures to the target's
        /// center, so its radius is added.
        /// </summary>
        public float StopDistanceTo(in UnitBody user, in UnitBody target)
        {
            return (IsInRange(user, target) ? 0f : Range) + target.Radius;
        }
    }
}
