using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The location the player watches: the observed group's location, read once per frame. The hub view (no observed
    /// group, or an observed group in the hub) is not a location; neither is a world before its first tick.
    /// </summary>
    public sealed class WatchedLocation
    {
        private readonly World _world;
        private readonly EntityQuery _observedQuery;
        private readonly EntityQuery _contentQuery;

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

        /// <summary>True for the one refresh after the watched location changed (another one, or to or from the hub view).</summary>
        public bool Changed { get; private set; }

        public void Refresh()
        {
            bool wasLocation = IsLocation;
            int previousIndex = Index;
            Read();
            Changed = IsLocation != wasLocation || (IsLocation && Index != previousIndex);
        }

        private void Read()
        {
            Group = Entity.Null;
            IsLocation = false;
            Index = -1;
            ContentIndex = -1;
            Origin = float2.zero;
            Size = int2.zero;

            if (!_observedQuery.TryGetSingleton<ObservedGroup>(out var observed))
            {
                return;
            }

            var entityManager = _world.EntityManager;
            if (!entityManager.Exists(observed.Group) || !entityManager.HasComponent<Group>(observed.Group))
            {
                return;
            }

            Group = observed.Group;
            var location = entityManager.GetComponentData<Group>(observed.Group).Location;
            if (!entityManager.Exists(location) || !entityManager.HasComponent<Location>(location))
            {
                return;
            }

            var data = entityManager.GetComponentData<Location>(location);
            IsLocation = true;
            Index = data.Index;
            ContentIndex = data.ContentIndex;
            Origin = data.Origin;
            Size = _contentQuery.GetSingleton<ContentDatabase>().Blob.Value.Locations[data.ContentIndex].Size;
        }
    }
}
