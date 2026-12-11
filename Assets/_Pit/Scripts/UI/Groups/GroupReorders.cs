using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Unity.Entities;

namespace Pit.UI.Groups
{
    /// <summary>
    /// The orders the player gives groups' members, one request of a group in flight at a time: a newer order waits until
    /// a tick has handled the sent one, so the simulation never gets two of one group in a tick and the newest wins. An
    /// order of members who changed since is dropped. It outlives the window: closing that loses no order.
    /// </summary>
    public sealed class GroupReorders
    {
        private readonly IGroupCommandSender _commands;
        private readonly RosterReader _roster;
        private readonly TickClock _clock;
        private readonly List<Reorder> _pending = new List<Reorder>();

        public GroupReorders(IGroupCommandSender commands, RosterReader roster, TickClock clock)
        {
            _commands = commands;
            _roster = roster;
            _clock = clock;
        }

        /// <summary>Goes up when some group's order is the roster's again.</summary>
        public uint Version { get; private set; }

        /// <summary>The newest order the player gave a group that the roster doesn't show yet; null for none.</summary>
        public IReadOnlyList<Entity>? NewestOf(Entity group)
        {
            return Find(group)?.Newest;
        }

        /// <summary>Moves a member to an index of its group's order as the player sees it; another character is left where it is.</summary>
        public void Move(in RosterGroup group, Entity character, int index)
        {
            var pending = Find(group.Group);
            var order = pending?.Newest ?? MembersOf(_roster.Snapshot.Value, group);
            int from = order.IndexOf(character);
            int to = index > from ? index - 1 : index;
            if (from < 0 || to == from)
            {
                return;
            }

            order.RemoveAt(from);
            order.Insert(to, character);
            if (pending == null)
            {
                pending = new Reorder(group.Group, order);
                _pending.Add(pending);
                Send(pending);
            }
        }

        /// <summary>Every frame, after the roster is read: sends what waited and lets go of what is done.</summary>
        public void Sync()
        {
            var roster = _roster.Snapshot.Value;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (IsDone(roster, _pending[i]))
                {
                    _pending.RemoveAt(i);
                    Version++;
                }
            }
        }

        private bool IsDone(RosterSnapshot roster, Reorder reorder)
        {
            if (!roster.TryFindGroup(reorder.Group, out var group) || !HasSameMembers(roster, group, reorder.Newest))
            {
                return true;
            }

            if (_clock.Tick == reorder.SentAt)
            {
                return false;
            }

            if (reorder.IsNewestSent)
            {
                return true;
            }

            Send(reorder);
            return false;
        }

        private void Send(Reorder reorder)
        {
            reorder.MarkSent(_clock.Tick);
            _commands.ReorderGroup(reorder.Group, reorder.Sent);
        }

        private bool HasSameMembers(RosterSnapshot roster, in RosterGroup group, List<Entity> order)
        {
            if (group.MemberCount != order.Count)
            {
                return false;
            }

            for (int i = 0; i < order.Count; i++)
            {
                if (!roster.TryFindMember(order[i], out var current, out _) || current.Group != group.Group)
                {
                    return false;
                }
            }

            return true;
        }

        private List<Entity> MembersOf(RosterSnapshot roster, in RosterGroup group)
        {
            var members = new List<Entity>(group.MemberCount);
            for (int i = 0; i < group.MemberCount; i++)
            {
                members.Add(roster.MemberOf(group, i).Character);
            }

            return members;
        }

        private Reorder? Find(Entity group)
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                if (_pending[i].Group == group)
                {
                    return _pending[i];
                }
            }

            return null;
        }

        private sealed class Reorder
        {
            public Reorder(Entity group, List<Entity> newest)
            {
                Group = group;
                Newest = newest;
            }

            public Entity Group { get; }

            public List<Entity> Newest { get; }

            public List<Entity> Sent { get; } = new List<Entity>();

            /// <summary>The newest tick when it was sent; the next one handles it.</summary>
            public uint SentAt { get; private set; }

            public bool IsNewestSent
            {
                get
                {
                    for (int i = 0; i < Newest.Count; i++)
                    {
                        if (Newest[i] != Sent[i])
                        {
                            return false;
                        }
                    }

                    return true;
                }
            }

            public void MarkSent(uint tick)
            {
                SentAt = tick;
                Sent.Clear();
                Sent.AddRange(Newest);
            }
        }
    }
}
