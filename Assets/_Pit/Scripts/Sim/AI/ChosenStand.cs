using System;
using Pit.Sim.Combat;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>What a unit knows of a place to use its skill from (Stands).</summary>
    public enum StandAnswer : byte
    {
        NotAsked = 0,
        /// <summary>There is one, and the unit walks there.</summary>
        Stand = 10,
        /// <summary>Everything worth it was looked at, and there is none.</summary>
        None = 20,
        /// <summary>The search ran out before it found one.</summary>
        NotKnown = 30,
    }

    /// <summary>
    /// The place a unit walks to so as to use a skill on its target from there instead of going round to it, or that there is none.
    /// Only <see cref="Stands"/> writes it, and ManualCommandSystem empties it for a new order or use and a change of control; ChaseMemory
    /// reads where the unit walks. The target may be gone since. Not saved: a loaded unit chooses anew.
    /// </summary>
    public struct ChosenStand : IComponentData, IEquatable<ChosenStand>
    {
        /// <summary><see cref="AskAgainTick"/> of an answer that holds until the target moves.</summary>
        public const uint WhenTargetMoves = uint.MaxValue;

        /// <summary>Entity.Null for a use at a place.</summary>
        public Entity Target;
        /// <summary>Where the target was when the answer was found, or last seen to hold.</summary>
        public float2 TargetPosition;
        /// <summary>When it was seen there: the target has stood still since, for all the unit knows.</summary>
        public uint SeenTick;
        /// <summary>The reach the answer was found for, or last seen to hold, or the question's, on a kept stand (Stands.LeaveLostStand).</summary>
        public SkillReach Reach;
        public StandAnswer Answer;
        /// <summary>
        /// How often the unit has turned off its way for a stand on another side (Stands.CountTurn), until a skill covers its target, the
        /// order ends or it goes after nobody; another target changes nothing. The first time it does so at once; before another turn the
        /// target must have stood still, twice as long each time. After one that walks to the water and back it would else never arrive.
        /// </summary>
        public byte Turns;
        /// <summary>
        /// How often it has left a stand that no longer did, following this target, counted as long as <see cref="Turns"/> but anew for
        /// another target. Some it may leave at once; after them it keeps each for a while (Stands.MayStep).
        /// </summary>
        public byte Steps;
        /// <summary>The unit stood on a stand and still didn't cover the target: <see cref="FailedPlace"/> is none until the target moves.</summary>
        public bool HasFailedPlace;
        /// <summary>World position of that cell's center; read only with <see cref="HasFailedPlace"/>.</summary>
        public float2 FailedPlace;
        /// <summary>
        /// World position of a cell's center: the stand, or after <see cref="StandAnswer.NotKnown"/> the cell nearest the range the
        /// search got to. Read only with these two.
        /// </summary>
        public float2 Place;
        public uint AskAgainTick;
        /// <summary>
        /// How long the last answer that found no free stand holds, in ticks: twice as long each time, but not for a unit that walks on
        /// round after a search that ran out, and from the start again once the target has moved. 0 after a free stand.
        /// </summary>
        public int WaitTicks;

        /// <summary>Where the unit walks for this target, which is there: to its stand, or to the target itself without one.</summary>
        public readonly float2 PlaceToReach(Entity target, float2 targetPosition)
        {
            return Answer == StandAnswer.Stand && Target == target ? Place : targetPosition;
        }

        public bool Equals(ChosenStand other)
        {
            return Target == other.Target && math.all(TargetPosition == other.TargetPosition) && SeenTick == other.SeenTick && Reach.Equals(other.Reach)
                && Answer == other.Answer && math.all(Place == other.Place)
                && Turns == other.Turns && Steps == other.Steps && HasFailedPlace == other.HasFailedPlace && math.all(FailedPlace == other.FailedPlace)
                && AskAgainTick == other.AskAgainTick && WaitTicks == other.WaitTicks;
        }
    }
}
