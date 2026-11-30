namespace Pit.Core.Items
{
    public sealed class ItemStack
    {
        public string ItemId { get; }
        public int Count { get; set; }

        public ItemStack(string itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }
    }
}
