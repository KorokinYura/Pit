using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player's orders to one character, as requests. Only a living character of the watched group, out
    /// in a location under manual control, takes orders: one on autobattle gets none (autobattle owns it) until
    /// <see cref="ToggleAuto"/>, which works anywhere, switches it to manual control. The world is read as of the newest tick.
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
            if (TakesOrders(character))
            {
                _commands.OrderMove(character, _watched.Origin + localPosition);
            }
        }

        public void Attack(Entity character, Entity target)
        {
            if (TakesOrders(character))
            {
                _commands.OrderAttack(character, target);
            }
        }

        /// <summary>Uses a skill-bar slot once; <paramref name="seen"/> is what the player saw in it.</summary>
        public void UseSlot(Entity character, int slot, in SkillBarSlot seen)
        {
            if (TakesOrders(character))
            {
                _commands.UseSkillBarSlot(character, slot, seen.SkillId, seen.ItemId);
            }
        }

        /// <summary>Whether the character takes the player's orders: under manual control, a living unit of the watched group.</summary>
        public bool TakesOrders(Entity character)
        {
            return TryGetMode(character, out var mode) && mode == ControlMode.Manual && IsLivingInWatchedGroup(character);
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

        private bool IsLivingInWatchedGroup(Entity character)
        {
            return _watched.IsLocation
                && _entityManager.HasComponent<LocationId>(character)
                && _entityManager.HasComponent<Dead>(character)
                && !_entityManager.IsComponentEnabled<Dead>(character)
                && _entityManager.HasComponent<GroupMember>(character)
                && _entityManager.GetComponentData<GroupMember>(character).Group == _watched.Group;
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
