using System.Collections.Generic;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>
    /// Restores which locations are open. Runs after the groups: a place someone was saved in is open whatever the list
    /// says, the hub too, so nobody is ever stuck behind a closed way. So is everything a completed quest opens, which a save from before
    /// the quest opened it doesn't list.
    /// </summary>
    internal sealed class LocationRestorer
    {
        private readonly LoadContext _context;
        private readonly BlobAssetReference<ContentBlob> _content;

        public LocationRestorer(LoadContext context)
        {
            _context = context;
            _content = context.Content;
        }

        /// <param name="entered">The locations the loaded groups go back into.</param>
        /// <param name="isAnyoneInHub">Whether a loaded character is in the hub, in a group or not.</param>
        /// <param name="hasBroughtHome">Whether the load itself put a group there, which is no repair of the list.</param>
        public void RestoreOpened(SaveGame save, IReadOnlyCollection<ContentId> entered, bool isAnyoneInHub, bool hasBroughtHome)
        {
            // Without a character it is still a new game, whose start location the bootstrap has opened.
            if (save.Characters.Count == 0)
            {
                return;
            }

            var open = save.OpenedLocations == null ? EveryLocation() : KnownOf(save.OpenedLocations);
            AddOpenedByQuests(save.CompletedQuests, open);
            foreach (var location in entered)
            {
                if (open.Add(location))
                {
                    _context.Warn($"A group was saved in location {location.Value}, which wasn't open; it is opened.");
                }
            }

            var hub = FindHub();
            if (hasBroughtHome && !hub.IsNone)
            {
                open.Add(hub);
            }

            if (isAnyoneInHub && !hub.IsNone && open.Add(hub))
            {
                _context.Warn("Characters were saved in the village, which wasn't open; it is opened.");
            }

            var opened = _context.Commands.SetBuffer<OpenedLocation>(_context.GetSingletonEntity<OpenedLocations>());
            for (int i = 0; i < _content.Value.Locations.Length; i++)
            {
                if (open.Contains(_content.Value.Locations[i].Id))
                {
                    opened.Add(new OpenedLocation { LocationId = _content.Value.Locations[i].Id });
                }
            }
        }

        /// <summary>For a save from before locations were closed.</summary>
        private HashSet<ContentId> EveryLocation()
        {
            var all = new HashSet<ContentId>();
            for (int i = 0; i < _content.Value.Locations.Length; i++)
            {
                all.Add(_content.Value.Locations[i].Id);
            }

            return all;
        }

        private HashSet<ContentId> KnownOf(List<int> saved)
        {
            var known = new HashSet<ContentId>();
            foreach (int id in saved)
            {
                var location = new ContentId(id);
                if (_content.Value.FindLocation(location) < 0)
                {
                    _context.Warn($"The save has an unknown location {id} open; it is skipped.");
                    continue;
                }

                known.Add(location);
            }

            return known;
        }

        private void AddOpenedByQuests(List<int> completed, HashSet<ContentId> open)
        {
            foreach (int id in completed)
            {
                int index = _content.Value.FindQuest(new ContentId(id));
                if (index < 0)
                {
                    // QuestRestorer has warned about it.
                    continue;
                }

                ref var locations = ref _content.Value.Quests[index].OpensLocations;
                for (int i = 0; i < locations.Length; i++)
                {
                    open.Add(locations[i]);
                }
            }
        }

        private ContentId FindHub()
        {
            for (int i = 0; i < _content.Value.Locations.Length; i++)
            {
                if (_content.Value.Locations[i].IsHub)
                {
                    return _content.Value.Locations[i].Id;
                }
            }

            return default;
        }
    }
}
