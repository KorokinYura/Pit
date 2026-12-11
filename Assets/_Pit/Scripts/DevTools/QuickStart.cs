using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// One button from an empty roster to a fight, one step per new tick: a group waiting in the hub (the one with the
    /// smallest PersistentId, such as a group recalled after a wipe) is sent to the first combat location and
    /// watched; without one, it hires a hero of the first starter class when the pool is empty, groups the first pool
    /// character, sends the group and watches it. While the watched group is already in a location (a wiped-out one too,
    /// lying there until Recall) it does nothing. A rejected command, or a step whose result doesn't show up on the next
    /// tick, stops it. While player commands wait for the save to load (CommandHold), it waits too. It reads the world
    /// with read-only queries and acts only through the command sender.
    /// </summary>
    public sealed class QuickStart
    {
        private readonly EntityManager _entityManager;
        private readonly ISimCommandSender _commands;
        private readonly Recruiter _recruiter;
        private readonly EntityQuery _clock;
        private readonly EntityQuery _content;
        private readonly EntityQuery _characters;
        private readonly EntityQuery _groups;
        private readonly EntityQuery _observed;
        private readonly EntityQuery _rejections;
        private readonly EntityQuery _hold;
        private Step _step;
        private bool _hasActed;
        private uint _actedTick;
        private Entity _character;
        private Entity _group;

        public QuickStart(World world, ISimCommandSender commands, Recruiter recruiter)
        {
            _entityManager = world.EntityManager;
            _commands = commands;
            _recruiter = recruiter;
            // Owned by the world and disposed with it.
            _clock = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _characters = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>(), ComponentType.ReadOnly<GroupMember>(), ComponentType.ReadOnly<PersistentId>());
            _groups = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Group>(), ComponentType.ReadOnly<GroupMemberEntry>(), ComponentType.ReadOnly<PersistentId>());
            _observed = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ObservedGroup>());
            _rejections = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            _hold = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandHold>());
        }

        private enum Step
        {
            /// <summary>Sends a group waiting in the hub, or groups a pool character, or hires one.</summary>
            Begin = 0,
            Group = 10,
            Send = 20,
            Watch = 30,
            Check = 40,
        }

        public bool IsRunning { get; private set; }

        /// <summary>
        /// Starts from the first step. While running it does nothing, so a double click hires once; while the watched
        /// group is in a location there is nothing to start, so it neither hires nor switches the watch away.
        /// </summary>
        public void Start()
        {
            if (IsRunning || IsWatchingLocation())
            {
                return;
            }

            IsRunning = true;
            _step = Step.Begin;
            _hasActed = false;
            _character = Entity.Null;
            _group = Entity.Null;
        }

        /// <summary>Call every frame; takes the next step once the previous one's tick has run.</summary>
        public void Advance()
        {
            if (!IsRunning || !_hold.IsEmpty || !_clock.TryGetSingleton<SimClock>(out var clock))
            {
                return;
            }

            if (_hasActed)
            {
                if (clock.Tick == _actedTick)
                {
                    return;
                }

                if (!_rejections.IsEmpty)
                {
                    IsRunning = false;
                    return;
                }
            }

            _hasActed = true;
            _actedTick = clock.Tick;
            switch (_step)
            {
                case Step.Begin:
                    Begin();
                    break;
                case Step.Group:
                    CreateGroup();
                    break;
                case Step.Send:
                    Send();
                    break;
                case Step.Watch:
                    Watch();
                    break;
                case Step.Check:
                    // Done either way: watching the group in its location, or the watch didn't take.
                    IsRunning = false;
                    break;
            }
        }

        private void Begin()
        {
            _group = FindFirstHubGroup();
            if (_group != Entity.Null)
            {
                SendGroup();
                return;
            }

            if (FindFirstInPool() != Entity.Null)
            {
                CreateGroup();
                return;
            }

            var classId = FindFirstStarterClass();
            if (classId.IsNone)
            {
                IsRunning = false;
                return;
            }

            _recruiter.Hire(classId);
            _step = Step.Group;
        }

        private void CreateGroup()
        {
            _character = FindFirstInPool();
            if (_character == Entity.Null)
            {
                IsRunning = false;
                return;
            }

            _commands.CreateGroup(new[] { _character }, GroupTargetMode.Defend, string.Empty);
            _step = Step.Send;
        }

        private void Send()
        {
            _group = _entityManager.Exists(_character) && _entityManager.HasComponent<GroupMember>(_character)
                ? _entityManager.GetComponentData<GroupMember>(_character).Group
                : Entity.Null;
            SendGroup();
        }

        private void SendGroup()
        {
            var locationId = FindFirstCombatLocation();
            if (_group == Entity.Null || locationId.IsNone)
            {
                IsRunning = false;
                return;
            }

            _commands.SendGroup(_group, locationId);
            _step = Step.Watch;
        }

        private void Watch()
        {
            if (!_entityManager.Exists(_group) || !_entityManager.HasComponent<Group>(_group) || _entityManager.GetComponentData<Group>(_group).Location == Entity.Null)
            {
                IsRunning = false;
                return;
            }

            _commands.ObserveGroup(_group);
            _step = Step.Check;
        }

        /// <summary>Whether the watched group is in a location (fighting), as of the last tick.</summary>
        private bool IsWatchingLocation()
        {
            if (!_observed.TryGetSingleton<ObservedGroup>(out var observed))
            {
                return false;
            }

            var group = observed.Group;
            return _entityManager.Exists(group) && _entityManager.HasComponent<Group>(group) && _entityManager.GetComponentData<Group>(group).Location != Entity.Null;
        }

        /// <summary>The group in the hub with members and the smallest PersistentId, or Entity.Null.</summary>
        private Entity FindFirstHubGroup()
        {
            using var groups = _groups.ToEntityArray(Allocator.Temp);
            using var data = _groups.ToComponentDataArray<Group>(Allocator.Temp);
            using var ids = _groups.ToComponentDataArray<PersistentId>(Allocator.Temp);
            var first = Entity.Null;
            ulong firstId = ulong.MaxValue;
            for (int i = 0; i < groups.Length; i++)
            {
                if (data[i].Location == Entity.Null && ids[i].Value < firstId && _entityManager.GetBuffer<GroupMemberEntry>(groups[i], true).Length > 0)
                {
                    first = groups[i];
                    firstId = ids[i].Value;
                }
            }

            return first;
        }

        /// <summary>The pool character with the smallest PersistentId, or Entity.Null.</summary>
        private Entity FindFirstInPool()
        {
            using var characters = _characters.ToEntityArray(Allocator.Temp);
            using var members = _characters.ToComponentDataArray<GroupMember>(Allocator.Temp);
            using var ids = _characters.ToComponentDataArray<PersistentId>(Allocator.Temp);
            var first = Entity.Null;
            ulong firstId = ulong.MaxValue;
            for (int i = 0; i < characters.Length; i++)
            {
                if (members[i].Group == Entity.Null && ids[i].Value < firstId)
                {
                    first = characters[i];
                    firstId = ids[i].Value;
                }
            }

            return first;
        }

        private ContentId FindFirstStarterClass()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                return default;
            }

            ref var classes = ref database.Blob.Value.Classes;
            for (int i = 0; i < classes.Length; i++)
            {
                if (classes[i].IsStarter)
                {
                    return classes[i].Id;
                }
            }

            return default;
        }

        /// <summary>The first location in definition order that isn't the hub.</summary>
        private ContentId FindFirstCombatLocation()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                return default;
            }

            ref var blob = ref database.Blob.Value;
            for (int i = 0; i < blob.LocationOrder.Length; i++)
            {
                ref var location = ref blob.Locations[blob.LocationOrder[i]];
                if (!location.IsHub)
                {
                    return location.Id;
                }
            }

            return default;
        }
    }
}
