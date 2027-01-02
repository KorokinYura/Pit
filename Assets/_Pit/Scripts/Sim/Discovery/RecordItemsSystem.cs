using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Loot;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Discovery
{
    /// <summary>
    /// Keeps FoundItem: whatever a bag, the equipment or the stash holds at the end of a tick, however it came there, a load
    /// too. Reads only the chunks whose slots may have changed since its last update, so a tick that moves no item reads none.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup), OrderLast = true)]
    [UpdateBefore(typeof(GroundItemDespawnSystem))]
    public partial struct RecordItemsSystem : ISystem
    {
        private EntityQuery _changedInventories;
        private EntityQuery _changedEquipment;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _changedInventories = SystemAPI.QueryBuilder().WithAll<InventorySlot>().Build();
            _changedInventories.SetChangedVersionFilter(ComponentType.ReadOnly<InventorySlot>());
            _changedEquipment = SystemAPI.QueryBuilder().WithAll<EquipmentSlot>().Build();
            _changedEquipment.SetChangedVersionFilter(ComponentType.ReadOnly<EquipmentSlot>());
            state.RequireForUpdate<Discoveries>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (_changedInventories.IsEmpty && _changedEquipment.IsEmpty)
            {
                return;
            }

            state.CompleteDependency();
            var found = new FoundItemEditor(SystemAPI.GetSingletonEntity<Discoveries>(), SystemAPI.GetBufferLookup<FoundItem>(true), SystemAPI.GetBufferLookup<FoundItem>());
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>(true);
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);

            var owners = _changedInventories.ToEntityArray(Allocator.Temp);
            foreach (var owner in owners)
            {
                foreach (var slot in inventories[owner])
                {
                    if (!slot.IsEmpty)
                    {
                        found.Add(slot.ItemId);
                    }
                }
            }

            owners.Dispose();
            var wearers = _changedEquipment.ToEntityArray(Allocator.Temp);
            foreach (var wearer in wearers)
            {
                foreach (var slot in equipment[wearer])
                {
                    if (!slot.IsEmpty)
                    {
                        found.Add(slot.ItemId);
                    }
                }
            }

            wearers.Dispose();
        }
    }
}
