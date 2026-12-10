using System.Collections.Generic;
using Pit.Presentation.Units;
using Pit.Sim.Core;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Why the simulation refused the player's commands: the newest tick's reasons, read once per new tick. A rejection
    /// lives one tick, so of a frame that ran several ticks only the last one's are seen.
    /// </summary>
    public sealed class Rejections
    {
        private readonly TickClock _clock;
        private readonly EntityQuery _events;
        private readonly List<string> _reasons = new List<string>();

        public Rejections(World world, TickClock clock)
        {
            _clock = clock;
            // Owned by the world and disposed with it.
            _events = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
        }

        /// <summary>The newest tick's reasons, in the query's order.</summary>
        public IReadOnlyList<string> Reasons => _reasons;

        /// <summary>Whether this frame read new <see cref="Reasons"/>.</summary>
        public bool IsNew { get; private set; }

        /// <summary>Every frame, after the tick clock.</summary>
        public void Sync()
        {
            IsNew = false;
            if (!_clock.IsNewTick)
            {
                return;
            }

            _reasons.Clear();
            if (_events.IsEmptyIgnoreFilter)
            {
                return;
            }

            using var events = _events.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            foreach (var rejection in events)
            {
                _reasons.Add(rejection.Reason.ToString());
            }

            IsNew = true;
        }
    }
}
