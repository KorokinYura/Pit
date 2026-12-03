namespace Pit.Save.Records
{
    /// <summary>A non-empty inventory slot of a character or the stash.</summary>
    public sealed class ItemSlotRecord
    {
        public int Slot;
        public int ItemId;
        public int Count;
        /// <summary>PersistentId of the upgraded item's instance; 0 = none.</summary>
        public ulong InstanceId;
        public bool IsLocked;
    }
}
