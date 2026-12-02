using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>
    /// A flat and/or percent change to one stat. The source ids say where it came from: an effect
    /// (<see cref="SourceEffectId"/>, removed when the effect ends) or an equipped item (<see cref="SourceItemId"/>,
    /// rebuilt when the equipment changes). Both are none for modifiers with no tracked source.
    /// </summary>
    public struct StatModifier : IBufferElementData
    {
        public StatType Stat;
        public int Flat;
        public int Percent;
        public ContentId SourceEffectId;
        public ContentId SourceItemId;
    }
}
