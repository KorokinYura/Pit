using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    public enum AimKind : byte
    {
        /// <summary>The player named nothing: the skill picks its usual target.</summary>
        None = 0,
        Unit = 1,
        Place = 2,
    }

    /// <summary>
    /// What the player pointed at when using a skill by hand. As it was clicked it waits with the use (ManualOrder.UseAim);
    /// ManualOrders then settles what counts: an intent and a swing carry a <see cref="Place"/>, within the skill's reach, only
    /// for an aimed skill (SkillBlob.IsAimed), and for any other use <see cref="AimKind.None"/>, a named enemy, ally or dead member
    /// being their target. A clicked one is binding for a skill that takes one (SkillBlob.TakesNamedUnit): the use goes to it or
    /// is refused with the reason. One that is only <see cref="IsPreferred"/> gives way to the skill's usual target once it is lost
    /// (ManualOrders); but whom a skill raises is binding either way (RaiseTargets.PickByHand). Any other skill passes it over.
    /// Its methods are the rules of a place, for the simulation and for whoever shows the player where a use would go.
    /// </summary>
    public struct SkillAim
    {
        public AimKind Kind;
        /// <summary>
        /// The unit wasn't clicked, only under the cursor as the player used the skill at once; read only for
        /// <see cref="AimKind.Unit"/>.
        /// </summary>
        public bool IsPreferred;
        /// <summary>The unit pointed at; read only for <see cref="AimKind.Unit"/>.</summary>
        public Entity Unit;
        /// <summary>World position; read only for <see cref="AimKind.Place"/>.</summary>
        public float2 Place;

        public readonly bool IsPlace => Kind == AimKind.Place;

        /// <summary>
        /// The place is at a distance from the user that can be counted: not NaN or infinite, nor so far that its square overflows.
        /// </summary>
        public readonly bool IsMeasurableFrom(float2 user)
        {
            return math.isfinite(math.distance(Place, user));
        }

        /// <summary>The place, no farther than <paramref name="reach"/> from the user's center, on the way to it.</summary>
        public readonly float2 Clamped(float2 user, float reach)
        {
            var way = Place - user;
            float distance = math.length(way);
            return distance <= reach ? Place : user + (way / distance * reach);
        }

        /// <summary>
        /// The way from the user's center to the place, a unit vector. With the two on one spot a cone points along the x axis, and
        /// any other skill has no way: zero.
        /// </summary>
        public readonly float2 DirectionFrom(float2 user, ref SkillBlob skill)
        {
            return math.normalizesafe(Place - user, skill.Target == SkillTarget.EnemiesInCone ? new float2(1f, 0f) : float2.zero);
        }

        /// <summary>Nothing stands in the skill's way to the place: only a shot needs a clear line there.</summary>
        public readonly bool IsLineClear(float2 user, ref SkillBlob skill, in ShotLine line)
        {
            return !skill.IsShot || line.IsClear(user, Place);
        }
    }
}
