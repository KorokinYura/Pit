using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The location the player watches: the observed group's location, read once per frame. The hub view (no observed
    /// group, or an observed group in the hub) is not a location: it is the hub (<see cref="IsHub"/>), whose map is drawn
    /// while nothing of a location acts; a world before its first tick is neither. Without the content singleton (in the
    /// editor a SubScene whose baked content changed is unloaded and streamed in again during play, while the runtime
    /// entities stay) the reading freezes: the same location, or the hub view, keeps the last reading and is not a change,
    /// so nothing drawn or selected is reset; another location can't be read and is the hub view, unread until the
    /// content is back.
    /// </summary>
    public sealed class WatchedLocation
    {
        private readonly World _world;
        private readonly EntityQuery _observedQuery;
        private readonly EntityQuery _contentQuery;
        private int _contentVersion;
        // The hub's index into the content's locations (-1: none), found once per content version.
        private int _hubIndex = -1;
        private int _hubVersion;
        private bool _isHubFound;

        public WatchedLocation(World world)
        {
            _world = world;
            // Owned by the world and disposed with it.
            _observedQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ObservedGroup>());
            _contentQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public bool IsLocation { get; private set; }

        /// <summary>The hub view with the content read: the hub's map is drawn, nothing of a location acts. <see cref="IsLocation"/> stays false.</summary>
        public bool IsHub { get; private set; }

        /// <summary>Where a group enters the watched location or the hub, local to it, in tiles; zero when neither.</summary>
        public float2 Entry { get; private set; }

        /// <summary>The observed group, wherever it is; Entity.Null when none is observed.</summary>
        public Entity Group { get; private set; }

        /// <summary>The location's <see cref="LocationId"/> index; -1 when not a location.</summary>
        public int Index { get; private set; } = -1;

        /// <summary>Index into ContentBlob.Locations: the watched location's, or the hub's in the hub view; -1 when neither.</summary>
        public int ContentIndex { get; private set; } = -1;

        /// <summary>The watched location's content id, or the hub's in the hub view; the default when neither.</summary>
        public ContentId Id { get; private set; }

        /// <summary>World position of the location's local (0, 0).</summary>
        public float2 Origin { get; private set; }

        /// <summary>The location's (or in the hub view the hub's) map size in tiles: local positions from (0, 0) up to it lie on the map. Zero when neither.</summary>
        public int2 Size { get; private set; }

        /// <summary>
        /// True for the one refresh after the watched location changed (another one, or to or from the hub view, the first
        /// reading of the hub view included), or the content entity was replaced in a location or the hub view (a re-bake,
        /// after a gap or within one frame), so the map is drawn from the new blob.
        /// </summary>
        public bool Changed { get; private set; }

        public void Refresh()
        {
            bool wasLocation = IsLocation;
            bool wasHub = IsHub;
            int previousIndex = Index;
            int previousContentVersion = _contentVersion;
            bool hasContent = _contentQuery.TryGetSingleton<ContentDatabase>(out var content);
            if (hasContent)
            {
                // Changes whenever a content entity is created or destroyed; a gap keeps the version last drawn from.
                _contentVersion = _contentQuery.GetCombinedComponentOrderVersion(false);
            }

            Read(hasContent, content);
            bool contentReplaced = _contentVersion != previousContentVersion;
            Changed = IsLocation != wasLocation || IsHub != wasHub
                || (IsLocation && (Index != previousIndex || contentReplaced))
                || (IsHub && contentReplaced);
        }

        /// <summary>
        /// Whether a character is a living unit of the watched group, out in the watched location, as of the newest tick:
        /// the player can select it and, under manual control, order it.
        /// </summary>
        public bool IsLivingMember(Entity character)
        {
            var entityManager = _world.EntityManager;
            return IsLocation
                && entityManager.HasComponent<GroupMember>(character)
                && entityManager.GetComponentData<GroupMember>(character).Group == Group
                && entityManager.HasComponent<LocationId>(character)
                && entityManager.HasComponent<Dead>(character)
                && !entityManager.IsComponentEnabled<Dead>(character)
                && entityManager.HasComponent<Health>(character)
                && entityManager.GetComponentData<Health>(character).Current > 0;
        }

        /// <summary>Reads the observed group's location; the properties still hold the last reading when it starts.</summary>
        private void Read(bool hasContent, ContentDatabase content)
        {
            if (!_observedQuery.TryGetSingleton<ObservedGroup>(out var observed))
            {
                Clear(Entity.Null);
                IsHub = false;
                Entry = float2.zero;
                return;
            }

            var entityManager = _world.EntityManager;
            if (!entityManager.Exists(observed.Group) || !entityManager.HasComponent<Group>(observed.Group))
            {
                ReadHub(Entity.Null, hasContent, content);
                return;
            }

            var location = entityManager.GetComponentData<Group>(observed.Group).Location;
            if (!entityManager.Exists(location) || !entityManager.HasComponent<Location>(location))
            {
                ReadHub(observed.Group, hasContent, content);
                return;
            }

            var data = entityManager.GetComponentData<Location>(location);
            if (!hasContent)
            {
                if (IsLocation && data.Index == Index)
                {
                    // The same location: everything but the group is as last read.
                    Group = observed.Group;
                }
                else
                {
                    // Its size can't be read: the hub view, unread.
                    Clear(observed.Group);
                    IsHub = false;
                    Entry = float2.zero;
                }

                return;
            }

            ref var read = ref content.Blob.Value.Locations[data.ContentIndex];
            Group = observed.Group;
            IsLocation = true;
            IsHub = false;
            Index = data.Index;
            ContentIndex = data.ContentIndex;
            Id = read.Id;
            Origin = data.Origin;
            Size = read.Size;
            Entry = read.EntryPosition;
        }

        /// <summary>The hub view: the hub's content read, or the last reading kept through a content gap.</summary>
        private void ReadHub(Entity group, bool hasContent, ContentDatabase content)
        {
            if (!hasContent)
            {
                bool wasHub = IsHub;
                var contentIndex = ContentIndex;
                var id = Id;
                var size = Size;
                var entry = Entry;
                Clear(group);
                if (wasHub)
                {
                    // The same hub view: everything but the group is as last read.
                    ContentIndex = contentIndex;
                    Id = id;
                    Size = size;
                    Entry = entry;
                }
                else
                {
                    IsHub = false;
                    Entry = float2.zero;
                }

                return;
            }

            Clear(group);
            ref var locations = ref content.Blob.Value.Locations;
            if (!_isHubFound || _hubVersion != _contentVersion)
            {
                _hubIndex = -1;
                for (int i = 0; i < locations.Length && _hubIndex < 0; i++)
                {
                    if (locations[i].IsHub)
                    {
                        _hubIndex = i;
                    }
                }

                _isHubFound = true;
                _hubVersion = _contentVersion;
            }

            if (_hubIndex < 0)
            {
                // Content without a hub: nothing to draw.
                IsHub = false;
                Entry = float2.zero;
                return;
            }

            IsHub = true;
            ContentIndex = _hubIndex;
            Id = locations[_hubIndex].Id;
            Size = locations[_hubIndex].Size;
            Entry = locations[_hubIndex].EntryPosition;
        }

        /// <summary>Not a location: the hub view, or nothing observed when <paramref name="group"/> is Entity.Null.</summary>
        private void Clear(Entity group)
        {
            Group = group;
            IsLocation = false;
            Index = -1;
            ContentIndex = -1;
            Id = default;
            Origin = float2.zero;
            Size = int2.zero;
        }
    }
}
