namespace Pit.Core.Stats
{
    public readonly struct StatModifier
    {
        public StatType Stat { get; }
        public int Flat { get; }
        public int Percent { get; }

        public StatModifier(StatType stat, int flat, int percent)
        {
            Stat = stat;
            Flat = flat;
            Percent = percent;
        }
    }
}
