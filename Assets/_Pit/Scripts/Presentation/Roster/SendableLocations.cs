using System.Collections.Generic;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// The locations a group can be sent to, every one but the hub, in the content's order; the UI's one read of it. Read
    /// again only when the content entity is replaced; while it is missing the last list stays.
    /// </summary>
    public sealed class SendableLocations
    {
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly List<SendableLocation> _all = new List<SendableLocation>();
        private int? _contentVersion;

        public SendableLocations(World world, ContentAssetIndex assets)
        {
            _assets = assets;
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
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

        private void Refresh()
        {
            // Changes whenever a content entity is created or destroyed.
            int version = _content.GetCombinedComponentOrderVersion(false);
            if (version == _contentVersion || !_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                return;
            }

            _contentVersion = version;
            _all.Clear();
            ref var blob = ref database.Blob.Value;
            for (int i = 0; i < blob.LocationOrder.Length; i++)
            {
                ref var location = ref blob.Locations[blob.LocationOrder[i]];
                if (!location.IsHub)
                {
                    _all.Add(new SendableLocation(location.Id, _assets.LocationName(location.Id)));
                }
            }
        }
    }
}
