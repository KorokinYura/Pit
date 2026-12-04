using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// One button from an empty roster to a fight: hires a hero of the first starter class when the pool is empty,
    /// groups the first pool character, sends the group to the first combat location and watches it, one step per new
    /// tick. A rejected command, or a step whose result doesn't show up on the next tick, stops it. It reads the world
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
        private readonly EntityQuery _observed;
        private readonly EntityQuery _rejections;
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
            _observed = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ObservedGroup>());
            _rejections = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
        }

        private enum Step
        {
            Hire = 0,
            Group = 10,
            Send = 20,
            Watch = 30,
            Check = 40,
        }

        public bool IsRunning { get; private set; }

        /// <summary>Starts from the first step; while running it does nothing, so a double click hires once.</summary>
        public void Start()
        {
            if (IsRunning)
            {
                return;
            }

            IsRunning = true;
            _step = Step.Hire;
            _hasActed = false;
            _character = Entity.Null;
            _group = Entity.Null;
        }

        /// <summary>Call every frame; takes the next step once the previous one's tick has run.</summary>
        public void Advance()
        {
            if (!IsRunning || !_clock.TryGetSingleton<SimClock>(out var clock))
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
                case Step.Hire:
                    Hire();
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

        private void Hire()
        {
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

            _commands.CreateGroup(new[] { _character });
            _step = Step.Send;
        }

        private void Send()
        {
            _group = _entityManager.Exists(_character) && _entityManager.HasComponent<GroupMember>(_character)
                ? _entityManager.GetComponentData<GroupMember>(_character).Group
                : Entity.Null;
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
