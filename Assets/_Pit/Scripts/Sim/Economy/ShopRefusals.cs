namespace Pit.Sim.Economy
{
    /// <summary>
    /// The words a refused shop deal says, written once: the deal systems assign them to their reason (a literal, so Burst
    /// takes it, guidelines 4.2) and the shop window says the shared ones with the same words.
    /// </summary>
    public sealed class ShopRefusals
    {
        public const string Empty = "The list is empty.";
        public const string NoGold = "Not enough gold.";
        public const string InvalidCount = "Invalid item count.";
        public const string NotSoldHere = "The shop doesn't sell this item.";
        public const string NotIntoHubInventory = "Items can only be bought into an inventory in the village.";
        public const string NoRoom = "Not enough room.";
        public const string SlotTwice = "A stash slot is listed twice.";
        public const string SlotChanged = "Only the expected item in an unlocked stash slot can be sold.";
        public const string NotSellable = "This item can't be sold.";
        public const string SaleTwice = "A sale is listed twice.";
        public const string SaleGone = "This sale is no longer in the buyback list.";
        public const string NotBoughtBack = "This item can't be bought back.";
    }
}
