using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// The locations a group can be sent to, every open one but the hub, in the content's order, and whether the hub is open;
    /// the UI's one read of both. Read again only when the content entity is replaced or a location opens; while either is
    /// missing the last answers stay.
    /// </summary>
    public sealed class SendableLocations
    {
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly List<SendableLocation> _all = new List<SendableLocation>();
        // The open locations as last read, in the simulation's order.
        private readonly List<ContentId> _opened = new List<ContentId>();
        private readonly EntityQuery _openedQuery;
        private int? _contentVersion;
        private bool _isHubOpen;
        private bool _areAllOpen;
        private uint _version;

        public SendableLocations(World world, ContentAssetIndex assets)
        {
            _assets = assets;
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _openedQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<OpenedLocation>());
        }

        /// <summary>The same list every time.</summary>
        public IReadOnlyList<SendableLocation> All
        {
            get
            {
                Refresh();
                return _all;
            }
        }

        /// <summary>Another one whenever an answer here may have changed, for those that draw only what did.</summary>
        public uint Version
        {
            get
            {
                Refresh();
                return _version;
            }
        }

        /// <summary>Whether a group can come home and the player can look at the hub.</summary>
        public bool IsHubOpen
        {
            get
            {
                Refresh();
                return _isHubOpen;
            }
        }

        /// <summary>Whether no location of the content is closed.</summary>
        public bool AreAllOpen
        {
            get
            {
                Refresh();
                return _areAllOpen;
            }
        }

        private void Refresh()
        {
            // Changes whenever a content entity is created or destroyed.
            int version = _content.GetCombinedComponentOrderVersion(false);
            if (!_openedQuery.TryGetSingletonBuffer<OpenedLocation>(out var opened, true)
                || (version == _contentVersion && AreRead(opened))
                || !_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                return;
            }

            _contentVersion = version;
            _version++;
            _opened.Clear();
            foreach (var location in opened)
            {
                _opened.Add(location.LocationId);
            }

            _all.Clear();
            var lookup = new OpenedLocationLookup(opened);
            ref var blob = ref database.Blob.Value;
            _isHubOpen = lookup.IsHubOpen(ref blob);
            _areAllOpen = true;
            for (int i = 0; i < blob.LocationOrder.Length; i++)
            {
                ref var location = ref blob.Locations[blob.LocationOrder[i]];
                bool isOpen = lookup.IsOpen(location.Id);
                _areAllOpen &= isOpen;
                if (!location.IsHub && isOpen)
                {
                    _all.Add(new SendableLocation(location.Id, _assets.LocationName(location.Id), location.KeyItemId, location.IsBossLocation ? _assets.ItemName(location.KeyItemId) : ""));
                }
            }
        }

        private bool AreRead(DynamicBuffer<OpenedLocation> opened)
        {
            if (opened.Length != _opened.Count)
            {
                return false;
            }

            for (int i = 0; i < opened.Length; i++)
            {
                if (opened[i].LocationId != _opened[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
