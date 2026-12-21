using Pit.Presentation.Items;
using Pit.Sim.Items;
using Unity.Collections;

namespace Pit.UI.Enhancing
{
    /// <summary>A character's items for its enhancement window: its bag's scrolls, its bag's and equipment's items.</summary>
    public sealed class CharacterItems : IEnhancementItems
    {
        private readonly ItemsReader _items;

        public CharacterItems(ItemsReader items)
        {
            _items = items;
        }

        public FixedString64Bytes Name => _items.Snapshot.Value.Name;

        public bool IsDead => _items.Snapshot.Value.IsDead;

        public uint Version => _items.Snapshot.Version;

        public int ScrollPlaces => _items.Snapshot.Value.Bag.Count;

        public WornSets Sets => _items.Snapshot.Value.Sets;

        public string OthersRefusal => "Only this character's own items go here.";

        public void Read()
        {
            _items.Read();
        }

        public SlotItem Find(ContainerKind kind, int slot)
        {
            var items = _items.Snapshot.Value;
            var slots = kind == ContainerKind.Equipment ? items.Equipment : items.Bag;
            return slot >= 0 && slot < slots.Count ? slots[slot] : default;
        }

        public int SlotAt(int place, out SlotItem item)
        {
            item = _items.Snapshot.Value.Bag[place];
            return place;
        }
    }
}
