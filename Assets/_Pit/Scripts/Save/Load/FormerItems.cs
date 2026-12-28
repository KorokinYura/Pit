using System.Linq;
using Pit.Save.Records;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>
    /// Puts the items of today in place of those that are gone, by the items' former keys (ItemAsset.FormerKeys), in every
    /// record that names an item. A new record with an item id is added here.
    /// </summary>
    internal sealed class FormerItems
    {
        private readonly BlobAssetReference<ContentBlob> _content;

        public FormerItems(BlobAssetReference<ContentBlob> content)
        {
            _content = content;
        }

        /// <summary>Changes the records themselves; empty ones are left to their restorers.</summary>
        public void Replace(SaveGame save)
        {
            foreach (var character in save.Characters.Where(character => character != null))
            {
                foreach (var slot in character.Inventory.Where(slot => slot != null))
                {
                    slot.ItemId = Current(slot.ItemId);
                }

                foreach (var slot in character.Equipment.Where(slot => slot != null))
                {
                    slot.ItemId = Current(slot.ItemId);
                }

                foreach (var slot in character.SkillBar.Where(slot => slot != null))
                {
                    slot.ItemId = Current(slot.ItemId);
                }
            }

            foreach (var slot in save.Stash.Where(slot => slot != null))
            {
                slot.ItemId = Current(slot.ItemId);
            }

            foreach (var instance in save.Instances.Where(instance => instance != null))
            {
                instance.ItemId = Current(instance.ItemId);
            }

            foreach (var sale in save.Buyback.Where(sale => sale != null))
            {
                sale.ItemId = Current(sale.ItemId);
            }
        }

        private int Current(int itemId)
        {
            return _content.Value.CurrentItem(new ContentId(itemId)).Value;
        }
    }
}
