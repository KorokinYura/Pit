using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>
    /// A flat and/or percent change to one stat. The source ids say where it came from: an effect
    /// (<see cref="SourceEffectId"/>, removed when the effect ends), an equipped item (<see cref="SourceItemId"/>), a
    /// known passive skill (<see cref="SourceSkillId"/>) or a reached step of a worn armor set (<see cref="SourceSetId"/>);
    /// the last three are permanent and rebuilt together when the equipment or the known skills change. All are none for
    /// modifiers with no tracked source. Three stay in the chunk, as a unit's chunk is full (dots-guidelines, Components: the
    /// chunk budget); a character's many are on the heap anyway.
    /// </summary>
    [InternalBufferCapacity(3)]
    public struct StatModifier : IBufferElementData
    {
        public StatType Stat;
        public int Flat;
        public int Percent;
        public ContentId SourceEffectId;
        public ContentId SourceItemId;
        public ContentId SourceSkillId;
        public ContentId SourceSetId;
    }
}
