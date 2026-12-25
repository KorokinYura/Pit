namespace Pit.Tests.Content.FieldWays
{
    /// <summary>What the memory counted for one unit that followed its target by memory alone until it saw it again.</summary>
    public sealed class FieldFollower
    {
        public FieldPair Pair { get; set; }

        /// <summary>The way it had ahead when only the memory was left to hold the target.</summary>
        public float Way { get; set; }

        /// <summary>What was taken off its walk until it saw the target again (ChaseMemory.Spend).</summary>
        public float Counted { get; set; }

        /// <summary>The way it still had ahead then.</summary>
        public float Ahead { get; set; }

        public bool HasSeenAgain { get; set; }

        /// <summary>The most ticks in a row in which it walked less than BlockedStepPercent of its step.</summary>
        public int LongestBlocked { get; set; }

        /// <summary>The share of its way that was counted before it saw the target again, in percent; over 100 it lives on ChaseRoomPercent.</summary>
        public float CountedPercent => Counted / Way * 100f;

        /// <summary>
        /// How much more than its way the whole walk would cost it, in percent: a ChaseRoomPercent of this is enough however late it
        /// sees the target.
        /// </summary>
        public float RoomPercent => ((Counted + Ahead) / Way - 1f) * 100f;

        public override string ToString() => $"{Pair}: way {Way:F1}, counted {Counted:F1} until it saw it again with {Ahead:F1} ahead, blocked {LongestBlocked}";
    }
}
