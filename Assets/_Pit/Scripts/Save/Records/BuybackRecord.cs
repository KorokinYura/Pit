namespace Pit.Save.Records
{
    /// <summary>A recent sale that can be bought back for <see cref="Price"/>.</summary>
    public sealed class BuybackRecord
    {
        public int ItemId;
        public int Count;
        /// <summary>PersistentId of the sold item's instance; 0 = none.</summary>
        public ulong InstanceId;
        public long Price;
    }
}
