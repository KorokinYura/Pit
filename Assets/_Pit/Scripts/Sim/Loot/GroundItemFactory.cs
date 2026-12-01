using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Loot
{
    /// <summary>Records, into a command buffer, a ground item entity: the stack, its place and its persistent id.</summary>
    public struct GroundItemFactory
    {
        private EntityCommandBuffer _commands;

        public GroundItemFactory(EntityCommandBuffer commands)
        {
            _commands = commands;
        }

        public Entity Create(ContentId itemId, int count, int locationIndex, float2 position, ulong persistentId, uint despawnTick)
        {
            var item = _commands.CreateEntity();
            _commands.AddComponent(item, new GroundItem { ItemId = itemId, Count = count, DespawnTick = despawnTick });
            _commands.AddComponent(item, LocalTransform.FromPosition(new float3(position, 0f)));
            _commands.AddSharedComponent(item, new LocationId { Index = locationIndex });
            _commands.AddComponent(item, new PersistentId { Value = persistentId });
            return item;
        }
    }
}
