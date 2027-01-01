using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Discovery
{
    /// <summary>
    /// Adds to the FoundDrop list, each item once for an enemy type, and the item to the FoundItem list. It reads through a
    /// read-only lookup and writes only what is new, so a drop found before moves no change version.
    /// </summary>
    public struct FoundDropEditor
    {
        private readonly Entity _discoveries;
        private readonly BufferLookup<FoundDrop> _seen;
        private BufferLookup<FoundDrop> _found;
        private FoundItemEditor _items;

        public FoundDropEditor(Entity discoveries, BufferLookup<FoundDrop> seen, BufferLookup<FoundDrop> found, FoundItemEditor items)
        {
            _discoveries = discoveries;
            _seen = seen;
            _found = found;
            _items = items;
        }

        public void Add(ContentId enemyId, ContentId itemId)
        {
            _items.Add(itemId);
            foreach (var drop in _seen[_discoveries])
            {
                if (drop.EnemyId == enemyId && drop.ItemId == itemId)
                {
                    return;
                }
            }

            _found[_discoveries].Add(new FoundDrop { EnemyId = enemyId, ItemId = itemId });
        }
    }
}
