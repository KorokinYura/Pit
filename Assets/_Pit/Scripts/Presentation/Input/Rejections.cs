using System.Collections.Generic;
using Pit.Presentation.Units;
using Pit.Sim.Core;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Why the simulation refused the player's commands: the newest tick's reasons, read once per new tick. A rejection
    /// lives one tick, so of a frame that ran several ticks only the last one's are seen. The UI and the aiming add their own
    /// reason for what they didn't send (<see cref="Say"/>), shown as one of them; what follows the commands alone reads
    /// <see cref="TickReasons"/>.
    /// </summary>
    public sealed class Rejections
    {
        private readonly TickClock _clock;
        private readonly EntityQuery _events;
        private readonly List<string> _reasons = new List<string>();
        private readonly List<string> _tickReasons = new List<string>();
        // The reason of what wasn't sent since the last sync.
        private string? _said;

        public Rejections(World world, TickClock clock)
        {
            _clock = clock;
            // Owned by the world and disposed with it.
            _events = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
        }

        /// <summary>The newest tick's reasons, in the query's order, then what was said (<see cref="Say"/>).</summary>
        public IReadOnlyList<string> Reasons => _reasons;

        /// <summary>Whether this frame read new <see cref="Reasons"/>.</summary>
        public bool IsNew { get; private set; }

        /// <summary>Grows with every frame that read new <see cref="Reasons"/>: a window tells the ones read since it opened.</summary>
        public uint Version { get; private set; }

        /// <summary>The newest tick's reasons alone, in the query's order: the commands the simulation refused.</summary>
        public IReadOnlyList<string> TickReasons => _tickReasons;

        /// <summary>Grows with every frame that read new <see cref="TickReasons"/>; <see cref="Say"/> leaves it.</summary>
        public uint TickVersion { get; private set; }

        /// <summary>A reason the UI or the aiming refused an action itself, without sending it: read at the next sync, after the tick's.</summary>
        public void Say(string reason)
        {
            _said = reason;
        }

        /// <summary>Every frame, after the tick clock.</summary>
        public void Sync()
        {
            IsNew = false;
            if (_clock.IsNewTick)
            {
                ReadTick();
            }

            if (_said != null)
            {
                if (!IsNew)
                {
                    _reasons.Clear();
                }

                _reasons.Add(_said);
                _said = null;
                IsNew = true;
            }

            if (IsNew)
            {
                Version++;
            }
        }

        private void ReadTick()
        {
            _reasons.Clear();
            _tickReasons.Clear();
            if (_events.IsEmptyIgnoreFilter)
            {
                return;
            }

            using var events = _events.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            foreach (var rejection in events)
            {
                _tickReasons.Add(rejection.Reason.ToString());
            }

            _reasons.AddRange(_tickReasons);
            TickVersion++;
            IsNew = true;
        }
    }
}
