using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Links instances created by a command buffer to their slots once they are real entities: a slot that still holds
    /// the same fresh item gets the instance, otherwise the instance is an orphan and is destroyed. EnhanceItemSystem can't
    /// remap the deferred entity with commands.SetBuffer: that snapshots the whole buffer at record time and would undo the
    /// direct writes made after it in the same update (used scrolls, crystals, later requests). Hence this one-system delay.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(EnhanceItemSystem))]
    public partial struct AttachItemInstanceSystem : ISystem
    {
        private EntityQuery _pending;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _pending = SystemAPI.QueryBuilder().WithAll<PendingItemInstance, ItemInstance>().Build();
            state.RequireForUpdate(_pending);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true),
                SystemAPI.GetComponentLookup<Fallen>(true));
            var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (link, item, instance) in SystemAPI.Query<RefRO<PendingItemInstance>, RefRO<ItemInstance>>().WithEntityAccess())
            {
                var container = link.ValueRO.Container;
                int slot = link.ValueRO.Slot;
                var stack = containers.Exists(container) ? containers.Get(container, slot) : default;
                if (stack.ItemId == item.ValueRO.ItemId && stack.Instance == Entity.Null)
                {
                    stack.Instance = instance;
                    containers.Set(container, slot, stack);
                    commands.RemoveComponent<PendingItemInstance>(instance);
                }
                else
                {
                    commands.DestroyEntity(instance);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
