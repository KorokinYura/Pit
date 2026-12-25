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
    /// Only <see cref="Stands"/> reads and writes it. The target may be gone since. Not saved: a loaded unit chooses anew.
    /// </summary>
    public struct ChosenStand : IComponentData
    {
        /// <summary><see cref="AskAgainTick"/> of an answer that holds until the target moves.</summary>
        public const uint WhenTargetMoves = uint.MaxValue;

        /// <summary>Entity.Null for a use at a place.</summary>
        public Entity Target;
        /// <summary>Where the target was when the answer was found, or last seen to hold.</summary>
        public float2 TargetPosition;
        /// <summary>The reach it was asked for: another one is another question.</summary>
        public SkillReach Reach;
        public StandAnswer Answer;
        /// <summary>
        /// World position of a cell's center: the stand, or after <see cref="StandAnswer.NotKnown"/> the cell nearest the range the
        /// search got to. Read only with these two.
        /// </summary>
        public float2 Place;
        public uint AskAgainTick;
        /// <summary>How long the last answer that found no stand holds, in ticks: twice as long each time. 0 after a stand.</summary>
        public int WaitTicks;
    }
}
