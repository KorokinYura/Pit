namespace Pit.Save.Records
{
    /// <summary>A non-empty equipment slot of a character.</summary>
    public sealed class EquipmentSlotRecord
    {
        /// <summary>The EquipmentLayout index, which never changes because the layout only grows by appending.</summary>
        public int Slot;
        public int ItemId;
        /// <summary>PersistentId of the upgraded item's instance; 0 = none.</summary>
        public ulong InstanceId;
        /// <summary>Missing in older saves: unlocked.</summary>
        public bool IsLocked;
    }
}
