namespace Pit.Tests.Content.FieldWays
{
    /// <summary>How one unit's walk after its target went on the shipped field.</summary>
    public sealed class FieldChase
    {
        public FieldChase(FieldPair pair, string walker)
        {
            Pair = pair;
            Walker = walker;
        }

        public FieldPair Pair { get; }

        /// <summary>Who walked, and why it set out.</summary>
        public string Walker { get; }

        /// <summary>The way it had ahead when it set out; 0 when it never did.</summary>
        public float Way { get; set; }

        /// <summary>
        /// The rule promises that it arrives: its way was longer by DetourPercent still after the first step, when the memory first asks.
        /// Nobody else is remembered, as on open ground.
        /// </summary>
        public bool MustArrive { get; set; }

        /// <summary>
        /// Its way was longer by DetourPercent when it set out and no longer after the first step: nothing promises that it arrives.
        /// </summary>
        public bool IsHardlyAbove { get; set; }

        /// <summary>How much longer than the straight line the way ahead was after the first step, in percent.</summary>
        public float RememberedDetourPercent { get; set; }

        public float DetourPercent => (Way / Pair.Distance - 1f) * 100f;

        /// <summary>Its attack landed.</summary>
        public bool HasArrived { get; set; }

        public int Ticks { get; set; }

        /// <summary>How often it began to walk after its target: more than once when it lost it and saw it again.</summary>
        public int SetOuts { get; set; }

        /// <summary>The ticks in which only the memory held its target.</summary>
        public int MemoryTicks { get; set; }

        public float MostWalkLeft { get; set; }

        /// <summary>One of its searches ran out of its budget.</summary>
        public bool WasPartial { get; set; }

        /// <summary>What it was doing at the end.</summary>
        public string End { get; set; } = string.Empty;

        public override string ToString()
        {
            return $"{Walker}, {Pair}: {Pair.Distance:F1} straight, {Way:F1} to walk, {(HasArrived ? "arrived" : "DID NOT ARRIVE")} after {Ticks} ticks, {MemoryTicks} by memory, most walk left {MostWalkLeft:F1}{(WasPartial ? ", PARTIAL" : "")}{(HasArrived ? "" : $"; it set out {SetOuts} times, {End}")}";
        }
    }
}
