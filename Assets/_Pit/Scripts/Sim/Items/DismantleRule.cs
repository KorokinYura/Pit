using Pit.Sim.Content;
using Pit.Sim.Economy;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Whether an item can be dismantled and the crystals it gives: by its kind (<see cref="CrystalsOf"/>: its base price
    /// over CrystalValue, 0 for an item that can't be enhanced, a yield of 0 or a content without the crystal item; the
    /// enhancement level adds nothing), then by its stash slot (<see cref="Check"/>: the item, then the lock).
    /// DismantleItemSystem and the forge's Dismantle page ask this one rule, so the page lists only what the simulation
    /// dismantles. It reads only the content blob and the economy rules, both readable from presentation.
    /// </summary>
    public readonly struct DismantleRule
    {
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly EconomyRules _economy;

        public DismantleRule(BlobAssetReference<ContentBlob> content, in EconomyRules economy)
        {
            _content = content;
            _economy = economy;
        }

        /// <summary>The crystals one item of this kind gives; 0 when it can't be dismantled.</summary>
        public int CrystalsOf(ContentId item)
        {
            // Without a crystal item the stash couldn't take the yield, and the item would be lost for nothing.
            int itemIndex = _content.Value.FindItem(item);
            if (itemIndex < 0 || _content.Value.FindItem(_economy.CrystalItemId) < 0)
            {
                return 0;
            }

            ref var blob = ref _content.Value.Items[itemIndex];
            return _economy.CalculateDismantleYield(blob.Price, blob.MaxEnhancementLevel);
        }

        public DismantleCheck Check(in ItemStack slot)
        {
            if (CrystalsOf(slot.ItemId) <= 0)
            {
                return DismantleCheck.NotDismantlable;
            }

            return slot.IsLocked ? DismantleCheck.Locked : DismantleCheck.Allowed;
        }
    }
}
