using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>Hires debug characters named "Hero N", N one past the number of characters hired so far.</summary>
    public sealed class Recruiter
    {
        private readonly ISimCommandSender _commands;
        private readonly EntityQuery _characters;

        public Recruiter(World world, ISimCommandSender commands)
        {
            _commands = commands;
            // Owned by the world and disposed with it.
            _characters = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
        }

        public void Hire(ContentId classId)
        {
            _commands.Hire($"Hero {_characters.CalculateEntityCount() + 1}", classId);
        }
    }
}
