using System.Collections.Generic;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>How one unit with a bow got to shoot at its target on the shipped field, and what its searches for a stand did on the way.</summary>
    public sealed class FieldShot
    {
        public FieldShot(FieldPair pair, string shooter)
        {
            Pair = pair;
            Shooter = shooter;
        }

        public FieldPair Pair { get; }

        /// <summary>Who shoots, and why it set out.</summary>
        public string Shooter { get; }

        public bool HasShot { get; set; }

        /// <summary>It lost its target, which had walked out of its sight or was at the edge of it.</summary>
        public bool HasGivenUp { get; set; }

        /// <summary>Until it began to shoot, or to the end.</summary>
        public int Ticks { get; set; }

        /// <summary>The tiles it walked by then.</summary>
        public float Walked { get; set; }

        /// <summary>It shot from the bank of the stream it started on.</summary>
        public bool IsFromOwnBank { get; set; }

        public int Searches { get; set; }

        /// <summary>Whether any of its searches found a stand.</summary>
        public bool HadStand { get; set; }

        /// <summary>The searches that ran out of DecisionRules.StandSearchCells.</summary>
        public List<RanOutSearch> RanOut { get; } = new List<RanOutSearch>();

        /// <summary>The turns that were made, and those that were refused.</summary>
        public List<FieldTurn> Turns { get; } = new List<FieldTurn>();

        /// <summary>Where it was at the end, for one that never shot.</summary>
        public string End { get; set; } = string.Empty;

        public override string ToString()
        {
            return $"{Shooter}, {Pair}, {Pair.Distance:F1} straight: {(HasShot ? "shot" : "DID NOT SHOOT")} after {Ticks} ticks and {Walked:F1} tiles, {Searches} searches{(HasShot ? "" : $"; {End}")}";
        }
    }
}
