using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The player's orders to one character, as requests. Only a living character of the watched group, out in a
    /// location under manual control, takes orders: one on autobattle gets none (autobattle owns it) until
    /// <see cref="ToggleAuto"/>, which works anywhere, switches it. The world is read as of the newest tick.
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

        /// <summary>Walks after another member of its group.</summary>
        public void Follow(Entity character, Entity ally)
        {
            if (TakesOrders(character))
            {
                _commands.OrderFollow(character, ally);
            }
        }

        /// <summary>Walks up to an NPC to talk to it, or to an open passage to go through it with the whole group.</summary>
        public void Approach(Entity character, Entity target)
        {
            if (TakesOrders(character))
            {
                _commands.OrderApproach(character, target);
            }
        }

        /// <summary>Breaks off what it does, a cast too, and stands where it is.</summary>
        public void Stop(Entity character)
        {
            if (TakesOrders(character))
            {
                _commands.OrderStop(character);
            }
        }

        /// <summary>
        /// Uses a skill-bar slot once; <paramref name="seen"/> is what the player saw in it, <paramref name="aim"/> the enemy, the
        /// ally, the dead member or the place pointed at (<see cref="Aiming"/>), if any.
        /// </summary>
        public void UseSlot(Entity character, int slot, in SkillBarSlot seen, in SkillAim aim)
        {
            if (TakesOrders(character))
            {
                _commands.UseSkillBarSlot(character, slot, seen.SkillId, seen.ItemId, aim);
            }
        }

        /// <summary>
        /// Uses a consumable of the character's inventory once; <paramref name="aim"/> as for a slot. Sent for a character that takes
        /// no orders too, unlike the rest: the click is on the item, so the simulation says why it isn't used.
        /// </summary>
        public void UseBagItem(Entity character, ContentId itemId, in SkillAim aim)
        {
            _commands.UseBagItem(character, itemId, aim);
        }

        /// <summary>Whether the character takes the player's orders: under manual control, a living unit of the watched group.</summary>
        public bool TakesOrders(Entity character)
        {
            return TryGetMode(character, out var mode) && mode == ControlMode.Manual && _watched.IsLivingMember(character);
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
