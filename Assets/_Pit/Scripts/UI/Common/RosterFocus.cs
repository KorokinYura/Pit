using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>
    /// What a click on a group's or a character's entry brings up, wherever the interface lists it: it watches the group
    /// or the hub and selects the character. It acts on the roster as the player saw it, unless the clicked is gone since.
    /// </summary>
    public sealed class RosterFocus
    {
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly CameraRig _camera;
        private readonly ISimCommandSender _commands;

        public RosterFocus(World world, RosterReader roster, WatchedLocation watched, Selection selection, CameraRig camera, ISimCommandSender commands)
        {
            _entityManager = world.EntityManager;
            _roster = roster;
            _watched = watched;
            _selection = selection;
            _camera = camera;
            _commands = commands;
        }

        /// <summary>A group in a location is watched; one in the hub shows its first member that isn't fallen there.</summary>
        public void ShowGroup(Entity entity)
        {
            if (!TryFindGroup(entity, out var group))
            {
                return;
            }

            if (group.IsInHub)
            {
                ShowInHub(FirstNotFallen(group));
            }
            else if (!IsWatched(entity))
            {
                _commands.ObserveGroup(entity);
            }
        }

        /// <summary>Selects a character where it is (in a location the camera follows it again), watching its group or the hub first when
        /// they aren't; a dead one is only looked at.</summary>
        public void ShowCharacter(Entity character)
        {
            if (!_entityManager.Exists(character))
            {
                return;
            }

            if (IsInPool(character))
            {
                ShowInHub(character);
            }
            else if (TryFindMember(character, out var group, out var member))
            {
                ShowMember(group, member);
            }
        }

        private void ShowMember(in RosterGroup group, in RosterCharacter member)
        {
            if (group.IsInHub)
            {
                ShowInHub(member.IsDead ? Entity.Null : member.Character);
            }
            else if (!IsWatched(group.Group))
            {
                _commands.ObserveGroup(group.Group);
                Pick(member.IsDead ? Entity.Null : member.Character);
            }
            else if (_selection.TrySelect(member.Character))
            {
                _camera.Follow();
            }
        }

        private bool IsWatched(Entity group)
        {
            return _watched.IsLocation && _watched.Group == group;
        }

        /// <summary>The hub view, with a character selected there (Entity.Null: none).</summary>
        private void ShowInHub(Entity character)
        {
            if (_watched.IsLocation)
            {
                _commands.ObserveGroup(Entity.Null);
            }

            Pick(character);
        }

        private void Pick(Entity character)
        {
            if (_entityManager.Exists(character))
            {
                _selection.Pick(character);
            }
        }

        private Entity FirstNotFallen(in RosterGroup group)
        {
            for (int i = 0; i < group.MemberCount; i++)
            {
                var member = _roster.Snapshot.Value.MemberOf(group, i);
                if (!member.IsDead)
                {
                    return member.Character;
                }
            }

            return Entity.Null;
        }

        private bool IsInPool(Entity character)
        {
            var pool = _roster.Snapshot.Value.Pool;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].Character == character)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The group as drawn; false when it is gone since.</summary>
        private bool TryFindGroup(Entity entity, out RosterGroup found)
        {
            var groups = _roster.Snapshot.Value.Groups;
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i].Group == entity)
                {
                    found = groups[i];
                    return _entityManager.Exists(entity);
                }
            }

            found = default;
            return false;
        }

        /// <summary>A member as drawn, with its group; false when the group is gone since.</summary>
        private bool TryFindMember(Entity character, out RosterGroup group, out RosterCharacter member)
        {
            var roster = _roster.Snapshot.Value;
            for (int i = 0; i < roster.Groups.Count; i++)
            {
                group = roster.Groups[i];
                for (int k = 0; k < group.MemberCount; k++)
                {
                    member = roster.MemberOf(group, k);
                    if (member.Character == character)
                    {
                        return _entityManager.Exists(group.Group);
                    }
                }
            }

            group = default;
            member = default;
            return false;
        }
    }
}
