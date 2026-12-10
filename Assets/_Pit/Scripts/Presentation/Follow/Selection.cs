using Pit.Presentation.Map;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// The selected character. In a location: a living member of the watched group. Watching a group selects its first living member
    /// by <see cref="PersistentId"/>; when the selected character is gone, dead, no longer a unit or not in the watched
    /// group any more, the first living member is selected again, or none (a wiped-out group lying in its
    /// location, still watched). In the hub view: a character in the hub (in the pool or a group there, not fallen), only
    /// when the player selects one, until it leaves the hub. When the watch moves between a location and the hub view the
    /// selection starts anew. A search that finds nothing is not repeated until the watched group or location
    /// changes, or a character is created, destroyed or changes archetype (the Character order version, so enemies and
    /// other entities do not count; a member is a unit again only after its Rejoin, a structural change), so a wiped-out group lying in the watched location costs no search per frame. Reads the
    /// world only; selecting changes nothing in the simulation.
    /// </summary>
    public sealed class Selection
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly EntityQuery _livingCharacters;
        private readonly EntityQuery _characters;
        private readonly EntityQuery _clock;
        private bool _wasLocation;

        // The character asked for by Pick (Entity.Null: none), and the tick it was asked at.
        private Entity _picked;
        private uint _pickedTick;

        // The last search that found nothing: what it searched for and the Character-only query's order version then.
        // Assumes a member becomes selectable again only through a structural change (Rejoin re-adds the unit components);
        // a member move between groups inside a location, or a revive by a bit flip alone, must invalidate it.
        private bool _foundNothing;
        private Entity _searchedGroup;
        private int _searchedIndex;
        private int _searchedVersion;

        public Selection(World world, WatchedLocation watched)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            // Owned by the world and disposed with it. LocationId marks a unit; Dead is enableable, and None matches it disabled.
            _livingCharacters = _entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Character>(),
                    ComponentType.ReadOnly<GroupMember>(),
                    ComponentType.ReadOnly<PersistentId>(),
                    ComponentType.ReadOnly<Health>(),
                    ComponentType.ReadOnly<LocationId>(),
                },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            _characters = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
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
                Selected = IsSameFruitlessSearch() ? Entity.Null : FindFirstLiving();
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
                && (_watched.IsLocation ? IsLivingInWatchedGroup(character) : IsInHub(character));
        }

        private bool IsLivingInWatchedGroup(Entity character)
        {
            return _entityManager.HasComponent<Health>(character)
                && _entityManager.HasComponent<LocationId>(character)
                && _entityManager.HasComponent<Dead>(character)
                && !_entityManager.IsComponentEnabled<Dead>(character)
                && _entityManager.GetComponentData<Health>(character).Current > 0
                && _entityManager.GetComponentData<GroupMember>(character).Group == _watched.Group;
        }

        /// <summary>In the pool or in a group in the hub, and not fallen (a loaded group brings its dead back to the hub).</summary>
        private bool IsInHub(Entity character)
        {
            if (_entityManager.HasComponent<Fallen>(character) && _entityManager.IsComponentEnabled<Fallen>(character))
            {
                return false;
            }

            var group = _entityManager.GetComponentData<GroupMember>(character).Group;
            return group == Entity.Null
                || (_entityManager.HasComponent<Group>(group) && _entityManager.GetComponentData<Group>(group).Location == Entity.Null);
        }

        private bool IsSameFruitlessSearch()
        {
            return _foundNothing
                && _searchedGroup == _watched.Group
                && _searchedIndex == _watched.Index
                && _searchedVersion == OrderVersion();
        }

        // The order version of the Character-only query's type: it changes when a character is created or destroyed or
        // changes its archetype (Rejoin re-adds the unit components), and not for enemies or other entities, which share
        // Health, PersistentId and LocationId but have no Character (the Entity type is left out):
        // https://docs.unity3d.com/Packages/com.unity.entities@6.6/api/Unity.Entities.EntityQuery.GetCombinedComponentOrderVersion.html
        private int OrderVersion()
        {
            return _characters.GetCombinedComponentOrderVersion(false);
        }

        private Entity FindFirstLiving()
        {
            var first = Search();
            _foundNothing = first == Entity.Null;
            _searchedGroup = _watched.Group;
            _searchedIndex = _watched.Index;
            _searchedVersion = OrderVersion();
            return first;
        }

        private Entity Search()
        {
            if (!_watched.IsLocation)
            {
                return Entity.Null;
            }

            using var characters = _livingCharacters.ToEntityArray(Allocator.Temp);
            using var members = _livingCharacters.ToComponentDataArray<GroupMember>(Allocator.Temp);
            using var ids = _livingCharacters.ToComponentDataArray<PersistentId>(Allocator.Temp);
            using var healths = _livingCharacters.ToComponentDataArray<Health>(Allocator.Temp);
            var first = Entity.Null;
            ulong firstId = ulong.MaxValue;
            for (int i = 0; i < characters.Length; i++)
            {
                if (members[i].Group != _watched.Group || healths[i].Current <= 0 || ids[i].Value >= firstId)
                {
                    continue;
                }

                first = characters[i];
                firstId = ids[i].Value;
            }

            return first;
        }
    }
}
