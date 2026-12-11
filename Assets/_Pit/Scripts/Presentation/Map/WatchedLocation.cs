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
    /// group, or an observed group in the hub) is not a location; neither is a world before its first tick. Without the
    /// content singleton (in the editor a SubScene whose baked content changed is unloaded and streamed in again during
    /// play, while the runtime entities stay) the reading freezes: the same location keeps the last reading and is not
    /// a change, so nothing drawn or selected is reset; another location can't be read and is the hub view.
    /// </summary>
    public sealed class WatchedLocation
    {
        private readonly World _world;
        private readonly EntityQuery _observedQuery;
        private readonly EntityQuery _contentQuery;
        private int _contentVersion;

        public WatchedLocation(World world)
        {
            _world = world;
            // Owned by the world and disposed with it.
            _observedQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ObservedGroup>());
            _contentQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public bool IsLocation { get; private set; }

        /// <summary>The observed group, wherever it is; Entity.Null when none is observed.</summary>
        public Entity Group { get; private set; }

        /// <summary>The location's <see cref="LocationId"/> index; -1 when not a location.</summary>
        public int Index { get; private set; } = -1;

        /// <summary>Index into ContentBlob.Locations; -1 when not a location.</summary>
        public int ContentIndex { get; private set; } = -1;

        /// <summary>World position of the location's local (0, 0).</summary>
        public float2 Origin { get; private set; }

        /// <summary>The location's map size in tiles: local positions from (0, 0) up to it lie on the map. Zero when not a location.</summary>
        public int2 Size { get; private set; }

        /// <summary>
        /// True for the one refresh after the watched location changed (another one, or to or from the hub view), or the
        /// content entity was replaced (a re-bake, after a gap or within one frame), so the map is drawn from the new blob.
        /// </summary>
        public bool Changed { get; private set; }

        public void Refresh()
        {
            bool wasLocation = IsLocation;
            int previousIndex = Index;
            int previousContentVersion = _contentVersion;
            bool hasContent = _contentQuery.TryGetSingleton<ContentDatabase>(out var content);
            if (hasContent)
            {
                // Changes whenever a content entity is created or destroyed; a gap keeps the version last drawn from.
                _contentVersion = _contentQuery.GetCombinedComponentOrderVersion(false);
            }

            Read(hasContent, content);
            Changed = IsLocation != wasLocation || (IsLocation && (Index != previousIndex || _contentVersion != previousContentVersion));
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
                return;
            }

            var entityManager = _world.EntityManager;
            if (!entityManager.Exists(observed.Group) || !entityManager.HasComponent<Group>(observed.Group))
            {
                Clear(Entity.Null);
                return;
            }

            var location = entityManager.GetComponentData<Group>(observed.Group).Location;
            if (!entityManager.Exists(location) || !entityManager.HasComponent<Location>(location))
            {
                Clear(observed.Group);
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
                    // Its size can't be read.
                    Clear(observed.Group);
                }

                return;
            }

            Group = observed.Group;
            IsLocation = true;
            Index = data.Index;
            ContentIndex = data.ContentIndex;
            Origin = data.Origin;
            Size = content.Blob.Value.Locations[data.ContentIndex].Size;
        }

        /// <summary>Not a location: the hub view, or nothing observed when <paramref name="group"/> is Entity.Null.</summary>
        private void Clear(Entity group)
        {
            Group = group;
            IsLocation = false;
            Index = -1;
            ContentIndex = -1;
            Origin = float2.zero;
            Size = int2.zero;
        }
    }
}
