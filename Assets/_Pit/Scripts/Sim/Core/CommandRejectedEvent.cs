using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Event created instead of applying an invalid request, so UI can tell the player why.</summary>
    public struct CommandRejectedEvent : IComponentData
    {
        public FixedString128Bytes Reason;
    }

    /// <summary>Records CommandRejectedEvent entities into a command buffer.</summary>
    public struct CommandRejections
    {
        private EntityCommandBuffer _commands;

        public CommandRejections(EntityCommandBuffer commands)
        {
            _commands = commands;
        }

        public void Reject(in FixedString128Bytes reason)
        {
            var rejection = _commands.CreateEntity();
            _commands.AddComponent(rejection, new CommandRejectedEvent { Reason = reason });
            _commands.AddComponent<SimEvent>(rejection);
        }
    }
}
