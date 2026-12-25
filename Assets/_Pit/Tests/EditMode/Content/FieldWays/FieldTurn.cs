namespace Pit.Tests.Content.FieldWays
{
    /// <summary>A stand that Stands.CountTurn took for one on another side than the place the unit was on its way to.</summary>
    public readonly struct FieldTurn
    {
        public FieldTurn(bool isRefused, bool isOnOneBank, float straight, float way)
        {
            IsRefused = isRefused;
            IsOnOneBank = isOnOneBank;
            Straight = straight;
            Way = way;
        }

        /// <summary>The unit may not turn yet, and went on round.</summary>
        public bool IsRefused { get; }

        /// <summary>The two places are on one bank of the stream, so it is no turn.</summary>
        public bool IsOnOneBank { get; }

        /// <summary>Tiles between the two places.</summary>
        public float Straight { get; }

        /// <summary>The way between them, in tiles.</summary>
        public float Way { get; }

        public override string ToString() => $"{(IsRefused ? "refused" : "made")}, {(IsOnOneBank ? "one bank" : "another bank")}, {Straight:F1} straight, {Way:F1} to walk";
    }
}
