using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// Singleton tag of the entity whose OpenedLocation buffer lists the locations the player may go to, the hub among them.
    /// LocationBootstrapSystem makes it for a new game: the StartLocation alone, or every location without one. A save
    /// keeps the list.
    /// </summary>
    public struct OpenedLocations : IComponentData
    {
    }

    /// <summary>An open location; no order, none twice.</summary>
    public struct OpenedLocation : IBufferElementData
    {
        public ContentId LocationId;
    }

    /// <summary>Opens locations; one that is open already is not listed twice.</summary>
    public struct LocationOpener
    {
        private DynamicBuffer<OpenedLocation> _opened;

        public LocationOpener(DynamicBuffer<OpenedLocation> opened)
        {
            _opened = opened;
        }

        public void Open(ContentId location)
        {
            if (!new OpenedLocationLookup(_opened).IsOpen(location))
            {
                _opened.Add(new OpenedLocation { LocationId = location });
            }
        }
    }

    /// <summary>Read access to the opened locations: the one answer to whether a location is open, for the rules and the interface.</summary>
    public readonly struct OpenedLocationLookup
    {
        private readonly DynamicBuffer<OpenedLocation> _opened;

        public OpenedLocationLookup(DynamicBuffer<OpenedLocation> opened)
        {
            _opened = opened;
        }

        public bool IsOpen(ContentId location)
        {
            for (int i = 0; i < _opened.Length; i++)
            {
                if (_opened[i].LocationId == location)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether groups may come home and the player may look at the hub; true for content without a hub location.</summary>
        public bool IsHubOpen(ref ContentBlob content)
        {
            for (int i = 0; i < content.Locations.Length; i++)
            {
                if (content.Locations[i].IsHub)
                {
                    return IsOpen(content.Locations[i].Id);
                }
            }

            return true;
        }
    }
}
