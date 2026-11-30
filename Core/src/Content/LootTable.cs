using System.Collections.Generic;

namespace Pit.Core.Content
{
    public sealed class LootEntry
    {
        public string ItemId { get; init; } = "";
        public int ChancePermille { get; init; }
        public int Min { get; init; }
        public int Max { get; init; }
    }

    public sealed class LootTable
    {
        public string Id { get; init; } = "";
        public IReadOnlyList<LootEntry> Entries { get; init; } = new LootEntry[0];
    }
}
