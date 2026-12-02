using Pit.Sim.Content;
using Pit.Sim.Core;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>Creates item instance entities through a command buffer.</summary>
    public struct ItemInstanceFactory
    {
        private EntityCommandBuffer _commands;

        public ItemInstanceFactory(EntityCommandBuffer commands)
        {
            _commands = commands;
        }

        public Entity Create(ContentId itemId, ulong persistentId, int enhancementLevel)
        {
            var instance = _commands.CreateEntity();
            _commands.AddComponent(instance, new ItemInstance { ItemId = itemId });
            _commands.AddComponent(instance, new PersistentId { Value = persistentId });
            _commands.AddComponent(instance, new Enhancement { Level = enhancementLevel });
            return instance;
        }
    }
}
