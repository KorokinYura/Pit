using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// The selected character. In a location: a member of the watched group, the first living one in the
    /// group's order whenever the selected one is none any more or dies, or none when nobody is alive. In the hub
    /// view: a character in the hub (in the pool or a group there), only when the player selects one, until
    /// it leaves the hub. A fallen one is selected only by the player and stays so while it lies and once it is up again; its next
    /// death lets it go as any other's. When the watch moves between a location and the hub view the selection starts anew.
    /// Reads the world only; selecting changes nothing in the simulation.
    /// </summary>
    public sealed class Selection
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly CharacterPlace _place;
        private readonly CharacterHealth _health;
        private readonly EntityQuery _clock;
        private bool _wasLocation;

        // The fall (Fallen.Tick) the player selected the character in; null for one selected alive. By the fall, not by a flag: it
        // may get up and die again between two frames.
        private uint? _chosenFall;

        // The character asked for by Pick (Entity.Null: none), and the tick it was asked at.
        private Entity _picked;
        private uint _pickedTick;

        public Selection(World world, WatchedLocation watched, CharacterPlace place, CharacterHealth health)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _place = place;
            _health = health;
            // Owned by the world and disposed with it.
            _clock = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
        }

        /// <summary>The selected character; Entity.Null when none is.</summary>
        public Entity Selected { get; private set; }

        /// <summary>
        /// Selects a member of the watched group, alive or fallen, or in the hub view one in the hub; anything else is refused and
        /// keeps the selection. Either way a pending <see cref="Pick"/> is dropped.
        /// </summary>
        public bool TrySelect(Entity character)
        {
            _picked = Entity.Null;
            if (!IsSelectable(character))
            {
                return false;
            }

            Select(character);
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

        /// <summary>The first member, in its order, of the watched group or of one in the hub that lives and can be selected there; Entity.Null when there is none.</summary>
        public Entity FirstLivingOf(Entity group)
        {
            if (!_entityManager.HasBuffer<GroupMemberEntry>(group))
            {
                return Entity.Null;
            }

            foreach (var member in _entityManager.GetBuffer<GroupMemberEntry>(group, isReadOnly: true))
            {
                if (IsCharacter(member.Character) && (_watched.IsLivingMember(member.Character) || IsStandingInHub(member.Character)))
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
                Select(Entity.Null);
            }

            ApplyPick();
            if (!IsSelectable(Selected) || HasFallenSinceSelected())
            {
                Select(_watched.IsLocation ? FirstLivingOf(_watched.Group) : Entity.Null);
            }
        }

        private void Select(Entity character)
        {
            Selected = character;
            _chosenFall = FallOf(character);
        }

        /// <summary>The selected one lies in another fall than the one it was selected in, if in any.</summary>
        private bool HasFallenSinceSelected()
        {
            var fall = FallOf(Selected);
            return fall != null && fall != _chosenFall;
        }

        /// <summary>The tick a fallen character fell at; null for one that isn't fallen.</summary>
        private uint? FallOf(Entity character)
        {
            return _health.IsFallen(character) ? _entityManager.GetComponentData<Fallen>(character).Tick : null;
        }

        private void ApplyPick()
        {
            if (_picked == Entity.Null)
            {
                return;
            }

            if (IsSelectable(_picked))
            {
                Select(_picked);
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
            return IsCharacter(character)
                && (_watched.IsLocation ? _watched.IsLivingMember(character) || IsFallenMember(character) : _place.IsInHub(character));
        }

        /// <summary>A member of the watched group that lies in its location.</summary>
        private bool IsFallenMember(Entity character)
        {
            return _health.IsFallen(character) && _entityManager.GetComponentData<GroupMember>(character).Group == _watched.Group;
        }

        /// <summary>In the hub and not fallen (a loaded group brings its dead back to the hub).</summary>
        private bool IsStandingInHub(Entity character)
        {
            return !_health.IsFallen(character) && _place.IsInHub(character);
        }

        private bool IsCharacter(Entity entity)
        {
            return _entityManager.HasComponent<Character>(entity) && _entityManager.HasComponent<GroupMember>(entity);
        }
    }
}
