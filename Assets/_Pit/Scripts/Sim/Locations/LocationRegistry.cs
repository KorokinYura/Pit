using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>Singleton tag of the entity whose LocationEntry buffer maps registry indices to location entities.</summary>
    public struct LocationRegistry : IComponentData
    {
    }

    public struct LocationEntry : IBufferElementData
    {
        public Entity Location;
    }

    /// <summary>Read access to the location registry.</summary>
    public readonly struct LocationLookup
    {
        private readonly DynamicBuffer<LocationEntry> _entries;

        public LocationLookup(DynamicBuffer<LocationEntry> entries)
        {
            _entries = entries;
        }

        public int Count => _entries.Length;

        public Entity GetLocation(int index)
        {
            return _entries[index].Location;
        }

        public bool TryFindLocation(ContentId definitionId, ComponentLookup<Location> locations, out Entity location)
        {
            for (int i = 0; i < _entries.Length; i++)
            {
                var candidate = _entries[i].Location;
                if (locations[candidate].DefinitionId == definitionId)
                {
                    location = candidate;
                    return true;
                }
            }

            location = Entity.Null;
            return false;
        }
    }
}
