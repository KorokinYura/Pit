using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Quests
{
    /// <summary>Tag of the quest log singleton, which holds the ActiveQuest and CompletedQuest buffers.</summary>
    public struct QuestLog : IComponentData
    {
    }

    /// <summary>
    /// A taken quest with the progress of each objective, in the quest's objective order (the UI shows
    /// Progress[i] / Count live). Four objectives fit one int4, so the builder allows at most MaxObjectives.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct ActiveQuest : IBufferElementData
    {
        public const int MaxObjectives = 4;

        public ContentId QuestId;
        public int4 Progress;
    }

    /// <summary>A quest completed at least once, repeatable or not; chains and one-time quests read it.</summary>
    [InternalBufferCapacity(0)]
    public struct CompletedQuest : IBufferElementData
    {
        public ContentId QuestId;
    }
}
