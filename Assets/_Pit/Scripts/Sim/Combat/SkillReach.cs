using System;
using Pit.Sim.Physics;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// How far a user's skill reaches and whether it needs a clear line there (CombatRules.ReachOf makes it): the one range
    /// check of the skills used on an enemy, an ally or at a point, shared by the AI, a use by hand, the swing start and the impact.
    /// </summary>
    public readonly struct SkillReach : IEquatable<SkillReach>
    {
        /// <summary>The farthest edge distance to the target.</summary>
        public readonly float Range;
        /// <summary>The nearest edge distance to the target a use may start from; 0: none.</summary>
        public readonly float MinRange;
        /// <summary>The skill needs a clear line (SkillBlob.NeedsLine), or its user runs, so nothing that stops it may be between the two (ShotLine).</summary>
        public readonly bool NeedsLine;
        /// <summary>With <see cref="NeedsLine"/>: the user's whole body needs the way, not a shot alone.</summary>
        public readonly bool IsBodyWide;

        /// <summary>Every field, none by default: whoever makes one reach out of another can't lose one.</summary>
        public SkillReach(float range, float minRange, bool needsLine, bool isBodyWide)
        {
            Range = range;
            MinRange = minRange;
            NeedsLine = needsLine;
            IsBodyWide = isBodyWide;
        }

        public bool Equals(SkillReach other)
        {
            return Range == other.Range && MinRange == other.MinRange && NeedsLine == other.NeedsLine && IsBodyWide == other.IsBodyWide;
        }

        /// <summary>The same range counted from the user's center, as it is for a skill used at a point.</summary>
        public SkillReach FromCenterOf(in UnitBody user)
        {
            return new SkillReach(Range - user.Radius, MinRange, NeedsLine, IsBodyWide);
        }

        /// <summary>What two skills can both be used from: the shorter range, the longer minimum, and every line either needs.</summary>
        public SkillReach With(in SkillReach other)
        {
            return new SkillReach(math.min(Range, other.Range), math.max(MinRange, other.MinRange), NeedsLine || other.NeedsLine, IsBodyWide || other.IsBodyWide);
        }

        /// <summary>
        /// Whether a skill used at a point reaches this one from where the user stands, the line aside: asked by the simulation and
        /// by whoever shows the player what a click there would do.
        /// </summary>
        public bool IsPointInRange(in UnitBody user, float2 point)
        {
            return FromCenterOf(user).IsInRange(user, new UnitBody(point, 0f));
        }

        /// <summary>The farthest distance alone; for whether the skill can be used now ask <see cref="Covers"/>.</summary>
        public bool IsInRange(in UnitBody user, in UnitBody target)
        {
            return user.EdgeDistanceTo(target) <= Range;
        }

        /// <summary>
        /// The target stands nearer than the skill can be used at: asked before a use starts, never at its impact. Nobody steps back
        /// for it.
        /// </summary>
        public bool IsTooClose(in UnitBody user, in UnitBody target)
        {
            return user.EdgeDistanceTo(target) < MinRange;
        }

        /// <summary>
        /// The user can use the skill on the target from where it stands. The line costs a ray, or a sweep of the user's body, so it
        /// is asked for only in range.
        /// </summary>
        public bool Covers(in UnitBody user, in UnitBody target, in ShotLine line)
        {
            return IsInRange(user, target) && !IsTooClose(user, target) && HasClearLine(user, target, line);
        }

        /// <summary>
        /// Nothing that stops the skill is between the two, however far apart they are: true for one that needs no line. A ray, or a
        /// sweep of the user's body, so it is asked last.
        /// </summary>
        public bool HasClearLine(in UnitBody user, in UnitBody target, in ShotLine line)
        {
            if (!NeedsLine)
            {
                return true;
            }

            return IsBodyWide ? line.IsWayClear(user, target) : line.IsClear(user.Position, target.Position);
        }

        /// <summary>
        /// The MoveIntent.StopDistance of a user that walks toward a target the skill does not cover yet: up to the range,
        /// or, in range with only the line missing, all the way to the target's edge. The intent measures to the target's
        /// center, so its radius is added. The caller rules out <see cref="IsTooClose"/> first: from there it would walk nearer still.
        /// </summary>
        public float StopDistanceTo(in UnitBody user, in UnitBody target)
        {
            return (IsInRange(user, target) ? 0f : Range) + target.Radius;
        }
    }
}
