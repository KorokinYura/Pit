namespace Pit.Core.Effects
{
    public sealed class ActiveEffect
    {
        public string EffectId { get; set; } = "";
        public int SourceUnitId { get; set; }
        public int RemainingTicks { get; set; }
    }
}
