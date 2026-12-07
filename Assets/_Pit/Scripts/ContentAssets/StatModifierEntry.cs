using System;
using Pit.Sim.Stats;

namespace Pit.ContentAssets
{
    /// <summary>A stat change an effect applies while it lasts or an item applies while it is equipped.</summary>
    [Serializable]
    public sealed class StatModifierEntry
    {
        public StatType Stat;
        public int Flat;
        public int Percent;
    }
}
