using Pit.Presentation.Items;
using Pit.Sim.Items;
using Pit.UI.Common;
using Unity.Collections;

namespace Pit.UI.Enhancing
{
    /// <summary>The stash's items for the stash's enhancement window: both its item and its scroll are the stash's.</summary>
    public sealed class StashItems : IEnhancementItems
    {
        private readonly StashReader _stash;
        private readonly FixedString64Bytes _name = VillageLines.Stash;

        public StashItems(StashReader stash)
        {
            _stash = stash;
        }

        public FixedString64Bytes Name => _name;

        public bool IsDead => false;

        public uint Version => _stash.Snapshot.Version;

        public int ScrollPlaces => _stash.Snapshot.Value.Count;

        public WornSets Sets => default;

        public string OthersRefusal => "Only the stash's own items go here.";

        public void Read()
        {
            _stash.Read();
        }

        public SlotItem Find(ContainerKind kind, int slot)
        {
            return kind == ContainerKind.Inventory ? _stash.Snapshot.Value.Find(slot) : default;
        }

        public int SlotAt(int place, out SlotItem item)
        {
            var stash = _stash.Snapshot.Value;
            item = stash.Items[place];
            return stash.Slots[place];
        }
    }
}
