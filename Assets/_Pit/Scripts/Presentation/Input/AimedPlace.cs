using System;
using Pit.Sim.Combat;
using Unity.Mathematics;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Where an aimed skill would go now, local to the watched location, in tiles: how far it reaches from its user's center
    /// and the ground it would hit, a circle or a cone from the user, or none when it is aimed at a unit. Two equal ones look
    /// the same.
    /// </summary>
    public readonly struct AimedPlace : IEquatable<AimedPlace>
    {
        /// <summary>The user's center.</summary>
        public readonly float2 User;
        /// <summary>From the user's center to the farthest place it reaches without a step, or to a cone's arc.</summary>
        public readonly float Range;
        /// <summary>The circle's center, past the range too: the user walks up first; a cone's tip, the user's center.</summary>
        public readonly float2 Center;
        /// <summary>The circle's radius; a cone's, from its tip to its arc.</summary>
        public readonly float Radius;
        /// <summary>The way a cone points, a unit vector; zero for a circle.</summary>
        public readonly float2 Direction;
        /// <summary>From a cone's direction to each side, in radians; 0 for a circle.</summary>
        public readonly float HalfAngle;
        /// <summary>
        /// The place is within the range and a wall closes the line the skill needs there: a click on it is refused (AimedStrike). Never
        /// past the range, where the user walks up to where its line is clear.
        /// </summary>
        public readonly bool IsBlocked;

        /// <summary>Only how far it reaches: a circle of no size at the user's center, which shows nothing.</summary>
        public AimedPlace(float2 user, float range) : this(user, range, user, 0f, false)
        {
        }

        /// <summary>A circle.</summary>
        public AimedPlace(float2 user, float range, float2 center, float radius, bool isBlocked)
        {
            User = user;
            Range = range;
            Center = center;
            Radius = radius;
            Direction = float2.zero;
            HalfAngle = 0f;
            IsBlocked = isBlocked;
        }

        public AimedPlace(in ConeArea cone)
        {
            User = cone.Apex;
            Range = cone.Reach;
            Center = cone.Apex;
            Radius = cone.Reach;
            Direction = cone.Direction;
            HalfAngle = cone.HalfAngle;
            IsBlocked = false;
        }

        public bool IsCone => HalfAngle > 0f;

        public bool Equals(AimedPlace other)
        {
            return User.Equals(other.User) && Range == other.Range && Center.Equals(other.Center) && Radius == other.Radius
                && Direction.Equals(other.Direction) && HalfAngle == other.HalfAngle && IsBlocked == other.IsBlocked;
        }

        public override bool Equals(object? other)
        {
            return other is AimedPlace place && Equals(place);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(User, Range, Center, Radius, Direction, HalfAngle, IsBlocked);
        }
    }
}
