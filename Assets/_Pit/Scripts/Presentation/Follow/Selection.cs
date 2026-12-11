using Pit.Presentation.Map;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// The selected character. In a location: a living member of the watched group, the first one in the
    /// group's order whenever the selected one is none any more, or none when nobody is alive. In the hub
    /// view: a character in the hub (in the pool or a group there, not fallen), only when the player selects one, until
    /// it leaves the hub. When the watch moves between a location and the hub view the selection starts anew. Reads the
    /// world only; selecting changes nothing in the simulation.
    /// </summary>
    public sealed class Selection
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly EntityQuery _clock;
        private bool _wasLocation;

        // The character asked for by Pick (Entity.Null: none), and the tick it was asked at.
        private Entity _picked;
        private uint _pickedTick;

        public Selection(World world, WatchedLocation watched)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            // Owned by the world and disposed with it.
            _clock = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
        }

        /// <summary>The selected character; Entity.Null when none is.</summary>
        public Entity Selected { get; private set; }

        /// <summary>
        /// Selects a living character of the watched group, or in the hub view one in the hub; anything else is refused and
        /// keeps the selection. Either way a pending <see cref="Pick"/> is dropped.
        /// </summary>
        public bool TrySelect(Entity character)
        {
            _picked = Entity.Null;
            if (!IsSelectable(character))
            {
                return false;
            }

            Selected = character;
            return true;
        }

        /// <summary>
        /// Selects a character that may need another watch first; the caller sends the ObserveGroup with it, if one is
        /// needed. Applied by the first <see cref="Sync"/> in which the character can be selected; dropped by a later pick
        /// or <see cref="TrySelect"/>, or when it still can't be selected after the next tick, which handled the request.
        /// </summary>
        public void Pick(Entity character)
        {
            _picked = character;
            _pickedTick = Tick();
        }

        /// <summary>The group's first member, in its order, that isn't dead, wherever the group is; Entity.Null when there is none.</summary>
        public Entity FirstLivingOf(Entity group)
        {
            if (!_entityManager.HasBuffer<GroupMemberEntry>(group))
            {
                return Entity.Null;
            }

            foreach (var member in _entityManager.GetBuffer<GroupMemberEntry>(group, isReadOnly: true))
            {
                if (IsLiving(member.Character))
                {
                    return member.Character;
                }
            }

            return Entity.Null;
        }

        /// <summary>Keeps the selection valid. Call after <see cref="WatchedLocation.Refresh"/> of the same frame.</summary>
        public void Sync()
        {
            if (_watched.IsLocation != _wasLocation)
            {
                _wasLocation = _watched.IsLocation;
                Selected = Entity.Null;
            }

            ApplyPick();
            if (!IsSelectable(Selected))
            {
                Selected = _watched.IsLocation ? FirstLivingOf(_watched.Group) : Entity.Null;
            }
        }

        private void ApplyPick()
        {
            if (_picked == Entity.Null)
            {
                return;
            }

            if (IsSelectable(_picked))
            {
                Selected = _picked;
                _picked = Entity.Null;
            }
            else if (Tick() != _pickedTick)
            {
                _picked = Entity.Null;
            }
        }

        private uint Tick()
        {
            _clock.TryGetSingleton<SimClock>(out var clock);
            return clock.Tick;
        }

        private bool IsSelectable(Entity character)
        {
            return _entityManager.HasComponent<Character>(character)
                && _entityManager.HasComponent<GroupMember>(character)
                && (_watched.IsLocation ? _watched.IsLivingMember(character) : IsInHub(character));
        }

        /// <summary>In the pool or in a group in the hub, and not fallen (a loaded group brings its dead back to the hub).</summary>
        private bool IsInHub(Entity character)
        {
            if (IsFallen(character))
            {
                return false;
            }

            var group = _entityManager.GetComponentData<GroupMember>(character).Group;
            return group == Entity.Null
                || (_entityManager.HasComponent<Group>(group) && _entityManager.GetComponentData<Group>(group).Location == Entity.Null);
        }

        /// <summary>Not fallen; a unit is dead before it falls.</summary>
        private bool IsLiving(Entity character)
        {
            return _entityManager.HasComponent<Character>(character)
                && !IsFallen(character)
                && !(_entityManager.HasComponent<Dead>(character) && _entityManager.IsComponentEnabled<Dead>(character))
                && !(_entityManager.HasComponent<Health>(character) && _entityManager.GetComponentData<Health>(character).Current <= 0);
        }

        private bool IsFallen(Entity character)
        {
            return _entityManager.HasComponent<Fallen>(character) && _entityManager.IsComponentEnabled<Fallen>(character);
        }
    }
}
