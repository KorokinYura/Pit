namespace Pit.Sim.Items
{
    /// <summary>Which item buffer of an owner a container is.</summary>
    public enum ContainerKind
    {
        /// <summary>The owner's InventorySlot buffer: a character's inventory or the shared stash.</summary>
        Inventory = 0,
        /// <summary>A character's EquipmentSlot buffer.</summary>
        Equipment = 10,
    }
}
