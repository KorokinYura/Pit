using System.Collections.Generic;
using Pit.Core.Stats;

namespace Pit.Core.Content
{
    public sealed class EffectDef
    {
        public string Id { get; init; } = "";
        public bool IsDebuff { get; init; }
        public int DurationTicks { get; init; }
        public IReadOnlyList<StatModifier> Modifiers { get; init; } = new StatModifier[0];
        public int DamagePerSecond { get; init; }
    }
}
