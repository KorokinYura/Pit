using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>A flat and/or percent change to one stat. <see cref="SourceEffectId"/> is none for permanent modifiers.</summary>
    public struct StatModifier : IBufferElementData
    {
        public StatType Stat;
        public int Flat;
        public int Percent;
        public ContentId SourceEffectId;
    }
}
