using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>
    /// Restores the saved groups: members, names, the way back into their location, the members that lie fallen there, and
    /// which group is watched. Runs after the characters.
    /// </summary>
    internal sealed class GroupRestorer
    {
        private readonly LoadContext _context;
        private readonly EntityCommandBuffer _commands;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly Dictionary<ulong, Entity> _groups = new Dictionary<ulong, Entity>();
        private readonly List<FixedString32Bytes> _groupNames = new List<FixedString32Bytes>();
        /// <summary>The loaded groups saved without a name, in the save's order.</summary>
        private readonly List<Entity> _unnamedGroups = new List<Entity>();
        /// <summary>PersistentIds of the loaded groups that go back into a location.</summary>
        private readonly List<ulong> _fieldGroupIds = new List<ulong>();
        private readonly HashSet<ContentId> _enteredLocations = new HashSet<ContentId>();
        private int _activeCharacters;
        private bool _hasBroughtHome;

        public GroupRestorer(LoadContext context)
        {
            _context = context;
            _commands = context.Commands;
            _content = context.Content;
        }

        /// <summary>Where the loaded groups go back into.</summary>
        public IReadOnlyCollection<ContentId> EnteredLocations => _enteredLocations;

        /// <summary>Whether a loaded group stays in the hub.</summary>
        public bool HasHubGroup => _groups.Count > _fieldGroupIds.Count;

        /// <summary>Whether a group saved in a boss location, or on its way into one, was left in the hub.</summary>
        public bool HasBroughtHome => _hasBroughtHome;

        public void RestoreGroups(SaveGame save, int activeCharacterLimit)
        {
            foreach (var group in save.Groups)
            {
                RestoreGroup(group, activeCharacterLimit);
            }

            NameUnnamedGroups();

            foreach (var record in _context.FallenLeft)
            {
                _context.Warn($"Character '{record.Name}' was saved as fallen outside a group in a location; it is loaded as living.");
            }

            RestoreObservedGroup(save.ObservedGroupId);
        }

        private void RestoreGroup(GroupRecord? record, int activeCharacterLimit)
        {
            if (record == null || !_context.TryMarkLoaded(record.Id))
            {
                _context.Warn($"A group record is empty or has the id {record?.Id} that is empty or already taken; it is skipped.");
                return;
            }

            var members = new List<Entity>();
            foreach (ulong memberId in record.Members)
            {
                if (!_context.TryGetCharacter(memberId, out var character) || members.Contains(character))
                {
                    _context.Warn($"Group {record.Id} lists character {memberId}, which was not loaded or is listed twice; the group goes on without it.");
                    continue;
                }

                if (_activeCharacters >= activeCharacterLimit)
                {
                    _context.Warn($"Group {record.Id} would exceed the active character limit of {activeCharacterLimit}; character {memberId} stays in the pool.");
                    continue;
                }

                members.Add(character);
                _activeCharacters++;
                _context.RemoveCharacter(memberId);
            }

            if (members.Count == 0)
            {
                _context.Warn($"Group {record.Id} has no members left; it is skipped.");
                return;
            }

            var factory = new GroupFactory(_commands);
            var name = default(GroupNames).Trim(default(GroupNames).Cut(record.Name ?? string.Empty));
            var group = factory.Create(record.Id, name, TargetModeOf(record));
            _groups.Add(record.Id, group);
            if (name.IsEmpty)
            {
                _unnamedGroups.Add(group);
            }
            else
            {
                _groupNames.Add(name);
            }

            foreach (var character in members)
            {
                factory.Add(group, character);
            }

            if (record.LocationId == 0)
            {
                return;
            }

            var locationId = new ContentId(record.LocationId);
            int locationIndex = _content.Value.FindLocation(locationId);
            if (locationIndex < 0)
            {
                _context.Warn($"Group {record.Id} was in an unknown location {record.LocationId}; it stays in the village.{TakeFallenAsLiving(members)}");
                return;
            }

            if (_content.Value.Locations[locationIndex].IsHub)
            {
                // A pending send to the hub is written as is; a reentry there would be refused and leave the dead
                // members fallen in a hub group, so it is repaired like an unknown location.
                _context.Warn($"Group {record.Id} was saved going into the village {record.LocationId}; it stays in the village.{TakeFallenAsLiving(members)}");
                return;
            }

            if (_content.Value.Locations[locationIndex].IsBossLocation)
            {
                // A run is never saved, and going in again would take a second key. The game's rule, so nothing was repaired.
                TakeFallenAsLiving(members);
                _hasBroughtHome = true;
                return;
            }

            RestoreFallen(members);
            _commands.AddComponent(group, new ReenterLocation { LocationId = locationId });
            _fieldGroupIds.Add(record.Id);
            _enteredLocations.Add(locationId);
        }

        /// <summary>An unknown mode (the loader takes any SaveGame, not only parsed JSON) loads as Defend, with a warning.</summary>
        private GroupTargetMode TargetModeOf(GroupRecord record)
        {
            if (Enum.IsDefined(typeof(GroupTargetMode), record.TargetMode))
            {
                return record.TargetMode;
            }

            _context.Warn($"Group {record.Id} has an unknown target mode {(int)record.TargetMode}; it is loaded as {GroupTargetMode.Defend}.");
            return GroupTargetMode.Defend;
        }

        /// <summary>Gives each group saved without a name (by a game from before names) its default one, once every saved name is known.</summary>
        private void NameUnnamedGroups()
        {
            using var taken = new NativeHashSet<FixedString32Bytes>(_groupNames.Count + _unnamedGroups.Count, Allocator.Temp);
            foreach (var name in _groupNames)
            {
                taken.Add(name);
            }

            foreach (var group in _unnamedGroups)
            {
                var name = default(GroupNames).FindDefault(taken);
                taken.Add(name);
                _commands.SetComponent(group, new GroupName { Value = name });
            }
        }

        /// <summary>
        /// For a group that stays in the hub: takes its members saved as fallen out of the fallen set, so they
        /// load as living and are not warned about again at the end of the load; returns the sentence naming them for
        /// the group's own warning, empty when nobody was fallen.
        /// </summary>
        private string TakeFallenAsLiving(List<Entity> members)
        {
            var names = new List<string>();
            foreach (var character in members)
            {
                if (_context.TryTakeFallen(character, out var record))
                {
                    names.Add($"'{record.Name}'");
                }
            }

            return names.Count == 0 ? string.Empty : $" Fallen {string.Join(", ", names)} loaded as living.";
        }

        /// <summary>
        /// Marks the members saved as fallen fallen again, their fall as many ticks before the restored clock as the
        /// save says (at most back to tick 0). Body stays Entity.Null: SendGroupSystem lays the body at the entry when
        /// the group goes back in. Besides FallenMembers, the one writer of Fallen.
        /// </summary>
        private void RestoreFallen(List<Entity> members)
        {
            foreach (var character in members)
            {
                if (!_context.TryTakeFallen(character, out var record))
                {
                    continue;
                }

                uint fellAt = _context.Tick - Math.Min(record.FallenTicks, _context.Tick);
                _commands.SetComponent(character, new Fallen { Tick = fellAt });
                _commands.SetComponentEnabled<Fallen>(character, true);
            }
        }

        /// <summary>
        /// Watches the saved group again, wherever it is; when the save names none (the hub view, or an older save) or
        /// a group that was not loaded, the group with the lowest id among those going back into a location; with
        /// none, nothing (the world starts in the hub view). Asked for with the request the player's command makes,
        /// so ObserveGroupSystem stays the one place that switches the watched group.
        /// </summary>
        private void RestoreObservedGroup(ulong savedId)
        {
            if (savedId != 0 && !_groups.ContainsKey(savedId))
            {
                _context.Warn($"The watched group {savedId} was not loaded; the first group in a location, if any, is watched instead.");
            }

            if (!_groups.TryGetValue(savedId, out var group))
            {
                if (_fieldGroupIds.Count == 0)
                {
                    return;
                }

                group = _groups[_fieldGroupIds.Min()];
            }

            var request = _commands.CreateEntity();
            _commands.AddComponent(request, new ObserveGroupRequest { Group = group });
        }
    }
}
