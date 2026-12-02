using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// What one slot holds, whatever the container. A filled equipment slot reads as Count 1 and unlocked; writing a
    /// stack into an equipment slot drops its lock.
    /// </summary>
    public struct ItemStack
    {
        public ContentId ItemId;
        public int Count;
        public Entity Instance;
        public bool IsLocked;

        public bool IsEmpty => ItemId.IsNone;
    }
}
