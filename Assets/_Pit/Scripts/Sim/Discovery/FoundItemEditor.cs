using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Discovery
{
    /// <summary>
    /// Adds to the FoundItem list, each item once. It reads through a read-only lookup and writes only what is new, so an
    /// item found before moves no change version.
    /// </summary>
    public struct FoundItemEditor
    {
        private readonly Entity _discoveries;
        private readonly BufferLookup<FoundItem> _seen;
        private BufferLookup<FoundItem> _found;

        public FoundItemEditor(Entity discoveries, BufferLookup<FoundItem> seen, BufferLookup<FoundItem> found)
        {
            _discoveries = discoveries;
            _seen = seen;
            _found = found;
        }

        public void Add(ContentId itemId)
        {
            foreach (var item in _seen[_discoveries])
            {
                if (item.ItemId == itemId)
                {
                    return;
                }
            }

            _found[_discoveries].Add(new FoundItem { ItemId = itemId });
        }
    }
}
