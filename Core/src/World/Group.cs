using System.Collections.Generic;

namespace Pit.Core.World
{
    public sealed class Group
    {
        public int Id { get; init; }
        public List<int> CharacterIds { get; } = new List<int>();
        public string? LocationId { get; set; }
    }
}
