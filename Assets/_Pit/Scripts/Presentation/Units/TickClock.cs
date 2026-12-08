using Pit.Sim.Core;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The simulation's newest tick as presentation sees it, and how far the frame is into it. Time is the scaled
    /// <c>Time.time</c>, the same clock the fixed step follows, so a sped-up game stays smooth.
    /// </summary>
    public sealed class TickClock
    {
        private readonly EntityQuery _clockQuery;
        private readonly EntityQuery _configQuery;
        private bool _hasTick;
        private float _seenAt;
        private int _ticksPerSecond;

        public TickClock(World world)
        {
            // Owned by the world and disposed with it.
            _clockQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            _configQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
        }

        /// <summary>The newest tick seen.</summary>
        public uint Tick { get; private set; }

        /// <summary>True for the one <see cref="Observe"/> that first saw <see cref="Tick"/>.</summary>
        public bool IsNewTick { get; private set; }

        /// <summary>Reads the newest tick; a tick seen for the first time remembers <paramref name="now"/> as its start.</summary>
        public void Observe(float now)
        {
            IsNewTick = false;
            if (!_clockQuery.TryGetSingleton<SimClock>(out var clock) || !_configQuery.TryGetSingleton<SimConfig>(out var config))
            {
                return;
            }

            _ticksPerSecond = config.TicksPerSecond;
            if (_hasTick && clock.Tick == Tick)
            {
                return;
            }

            _hasTick = true;
            Tick = clock.Tick;
            _seenAt = now;
            IsNewTick = true;
        }

        /// <summary>How long <paramref name="ticks"/> simulation ticks last, in scaled seconds; 0 before any tick is seen.</summary>
        public float SecondsOf(uint ticks)
        {
            return _ticksPerSecond > 0 ? (float)ticks / _ticksPerSecond : 0f;
        }

        /// <summary>
        /// How far <paramref name="now"/> is from the moment the newest tick was seen to one tick later: 0 there, 1 a tick
        /// later and after; 1 before any tick, so views stand at their newest position.
        /// </summary>
        public float Alpha(float now)
        {
            if (!_hasTick || _ticksPerSecond <= 0)
            {
                return 1f;
            }

            return math.saturate((now - _seenAt) * _ticksPerSecond);
        }
    }
}
