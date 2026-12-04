using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player's orders to one character, as requests. An order to a character on autobattle first switches it to
    /// manual control; both requests are handled in the same tick, the mode first, so the order isn't rejected.
    /// </summary>
    public sealed class CharacterOrders
    {
        private readonly EntityManager _entityManager;
        private readonly ISimCommandSender _commands;
        private readonly WatchedLocation _watched;

        public CharacterOrders(World world, ISimCommandSender commands, WatchedLocation watched)
        {
            _entityManager = world.EntityManager;
            _commands = commands;
            _watched = watched;
        }

        /// <summary>Walks to a point local to the watched location.</summary>
        public void MoveTo(Entity character, float2 localPosition)
        {
            TakeControl(character);
            _commands.OrderMove(character, _watched.Origin + localPosition);
        }

        public void Attack(Entity character, Entity target)
        {
            TakeControl(character);
            _commands.OrderAttack(character, target);
        }

        /// <summary>Switches between autobattle and manual control.</summary>
        public void ToggleAuto(Entity character)
        {
            if (!TryGetMode(character, out var mode))
            {
                return;
            }

            _commands.SetControlMode(character, mode == ControlMode.Auto ? ControlMode.Manual : ControlMode.Auto);
        }

        private void TakeControl(Entity character)
        {
            if (TryGetMode(character, out var mode) && mode == ControlMode.Auto)
            {
                _commands.SetControlMode(character, ControlMode.Manual);
            }
        }

        private bool TryGetMode(Entity character, out ControlMode mode)
        {
            if (!_entityManager.Exists(character) || !_entityManager.HasComponent<Control>(character))
            {
                mode = default;
                return false;
            }

            mode = _entityManager.GetComponentData<Control>(character).Mode;
            return true;
        }
    }
}
