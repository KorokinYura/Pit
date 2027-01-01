using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using UnityEngine;

namespace Pit.DevTools
{
    /// <summary>
    /// One button from an empty roster to a fight, one step per new tick: a training not done, or a closed location, is done with first; a group waiting in the hub (the one with the
    /// smallest PersistentId, such as a group recalled after a wipe) is sent to the first location of the player's list and
    /// watched; without one, it hires a hero of the config's QuickStartClass when the pool is empty and switches it to
    /// autobattle, groups the first pool character, sends the group and watches it. While the watched group is
    /// already in a location (a wiped-out one too, lying there until Recall) it does nothing. A refused command, or a
    /// step whose result doesn't show up on the next tick, stops it. While player commands wait for the
    /// save to load (CommandHold), it waits too, and then for the first tick after the load, whose roster has what the save
    /// brought. It reads what the presentation read after the newest tick and acts only through the command senders.
    /// </summary>
    public sealed class QuickStart
    {
        private readonly DevToolsConfig _config;
        private readonly ISimCommandSender _commands;
        private readonly IDevCommandSender _devCommands;
        private readonly Recruiter _recruiter;
        private readonly TickClock _clock;
        private readonly WatchedLocation _watched;
        private readonly RosterReader _roster;
        private readonly SendableLocations _locations;
        private readonly TrainingProgress _training;
        private readonly Rejections _rejections;
        private readonly EntityQuery _hold;
        private Step _step;
        // Nothing to do until a tick other than _waitedTick is read.
        private bool _isWaiting;
        private uint _waitedTick;
        private uint _waitedRejections;
        private bool _wasHeld;
        private Entity _character;
        private Entity _group;

        public QuickStart(World world, DevToolsConfig config, ISimCommandSender commands, IDevCommandSender devCommands, Recruiter recruiter, TickClock clock, WatchedLocation watched, RosterReader roster, SendableLocations locations, TrainingProgress training, Rejections rejections)
        {
            _config = config;
            _commands = commands;
            _devCommands = devCommands;
            _recruiter = recruiter;
            _clock = clock;
            _watched = watched;
            _roster = roster;
            _locations = locations;
            _training = training;
            _rejections = rejections;
            // Owned by the world and disposed with it.
            _hold = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandHold>());
        }

        private enum Step
        {
            /// <summary>Completes the training, which opens the closed locations; with nothing left of both it begins at once.</summary>
            Open = 0,
            /// <summary>Sends a group waiting in the hub, or groups a pool character, or hires one.</summary>
            Begin = 5,
            /// <summary>Groups the hero it hired and switches it to autobattle: a hire starts under manual control.</summary>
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
            if (IsRunning || _watched.IsLocation)
            {
                return;
            }

            IsRunning = true;
            _step = Step.Open;
            _isWaiting = false;
            _wasHeld = false;
            _character = Entity.Null;
            _group = Entity.Null;
        }

        /// <summary>Call every frame; takes the next step once the previous one's tick has run and was read.</summary>
        public void Advance()
        {
            if (!IsRunning)
            {
                return;
            }

            if (!_hold.IsEmpty)
            {
                _wasHeld = true;
                return;
            }

            if (_wasHeld)
            {
                _wasHeld = false;
                WaitForTick();
                return;
            }

            if (_isWaiting)
            {
                if (_clock.Tick == _waitedTick)
                {
                    return;
                }

                if (_rejections.TickVersion != _waitedRejections)
                {
                    IsRunning = false;
                    return;
                }
            }

            WaitForTick();
            switch (_step)
            {
                case Step.Open:
                    Open();
                    break;
                case Step.Begin:
                    Begin();
                    break;
                case Step.Group:
                    GroupHired();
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

        private void WaitForTick()
        {
            _isWaiting = true;
            _waitedTick = _clock.Tick;
            _waitedRejections = _rejections.TickVersion;
        }

        private void Open()
        {
            _training.Read();
            if (_watched.IsLocation || (_locations.AreAllOpen && _training.IsFinished))
            {
                Begin();
                return;
            }

            _devCommands.CompleteTraining();
            _step = Step.Begin;
        }

        private void Begin()
        {
            if (_watched.IsLocation)
            {
                // Since Start the save may have brought a watched group that is out.
                IsRunning = false;
                return;
            }

            _group = FindFirstHubGroup();
            if (_group != Entity.Null)
            {
                SendGroup();
                return;
            }

            if (_roster.Snapshot.Value.Pool.Count > 0)
            {
                CreateGroup();
                return;
            }

            string problem = _config.CheckQuickStartClass();
            if (problem.Length > 0)
            {
                Debug.LogError(problem, _config);
                IsRunning = false;
                return;
            }

            _recruiter.Hire(new ContentId(_config.QuickStartClass.name));
            _step = Step.Group;
        }

        private void GroupHired()
        {
            CreateGroup();
            if (_character != Entity.Null)
            {
                _commands.SetControlMode(_character, ControlMode.Auto);
            }
        }

        private void CreateGroup()
        {
            var pool = _roster.Snapshot.Value.Pool;
            if (pool.Count == 0)
            {
                IsRunning = false;
                return;
            }

            _character = pool[0].Character;
            _commands.CreateGroup(new[] { _character }, GroupTargetMode.Defend, string.Empty);
            _step = Step.Send;
        }

        private void Send()
        {
            _group = _roster.Snapshot.Value.TryFindMember(_character, out var group, out _) ? group.Group : Entity.Null;
            SendGroup();
        }

        private void SendGroup()
        {
            var locations = _locations.All;
            if (_group == Entity.Null || locations.Count == 0)
            {
                IsRunning = false;
                return;
            }

            _commands.SendGroup(_group, locations[0].Id);
            _step = Step.Watch;
        }

        private void Watch()
        {
            if (!_roster.Snapshot.Value.TryFindGroup(_group, out var group) || group.IsInHub)
            {
                IsRunning = false;
                return;
            }

            _commands.ObserveGroup(_group);
            _step = Step.Check;
        }

        /// <summary>The first group (by PersistentId) that is in the hub and has members, or Entity.Null.</summary>
        private Entity FindFirstHubGroup()
        {
            foreach (var group in _roster.Snapshot.Value.Groups)
            {
                if (group.IsInHub && group.MemberCount > 0)
                {
                    return group.Group;
                }
            }

            return Entity.Null;
        }
    }
}
