using System;
using Pit.Sim.Stats;

namespace Pit.ContentAssets
{
    /// <summary>A stat change an effect applies while it lasts, an item while it is equipped, or a set step while it is reached.</summary>
    [Serializable]
    public sealed class StatModifierEntry
    {
        public StatType Stat;
        public int Flat;
        public int Percent;
    }
}
