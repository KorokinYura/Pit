using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>Tag of the shared stash singleton; its InventorySlot buffer is unlimited and always in the hub.</summary>
    public struct SharedStash : IComponentData
    {
    }
}
