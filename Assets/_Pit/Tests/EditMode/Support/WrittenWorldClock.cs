using Pit.Presentation.Units;
using Pit.Sim.Core;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The tick clock of a stage whose tests write the world directly, with no tick: every frame it observes with
    /// <see cref="ObserveWritten"/> has a new tick, while the simulation's tick number stays, so a reader that walks only on
    /// a new tick (RosterReader) sees what a test just wrote.
    /// </summary>
    public sealed class WrittenWorldClock
    {
        private readonly EntityQuery _simClock;

        public WrittenWorldClock(SimTestWorld sim)
        {
            Clock = new TickClock(sim.World);
            // Owned by the world and disposed with it.
            _simClock = sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<SimClock>());
        }

        public TickClock Clock { get; }

        /// <summary>A frame with a new tick, whatever the simulation did.</summary>
        public void ObserveWritten()
        {
            var tick = _simClock.GetSingleton<SimClock>();
            // Another number seen in between, so the real one is new again.
            _simClock.SetSingleton(new SimClock { Tick = tick.Tick + 1 });
            Clock.Observe(0f);
            _simClock.SetSingleton(tick);
            Clock.Observe(0f);
        }

        /// <summary>A frame as in the game: a new tick only when the simulation ticked since the last one.</summary>
        public void Observe()
        {
            Clock.Observe(0f);
        }
    }
}
