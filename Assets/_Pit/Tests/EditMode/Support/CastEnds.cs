using System;
using Pit.Sim.Movement;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>What ends a cast.</summary>
    public enum CastEnd
    {
        Thrown,
        Stunned,
        Pushed,
        Ordered,
        Dead,
        OffTheScreen,
    }

    /// <summary>Ends a cast of a character on manual control in the watched group, on a content with <see cref="StunContent"/>.</summary>
    public sealed class CastEnds
    {
        private readonly SimTestWorld _sim;

        public CastEnds(SimTestWorld sim)
        {
            _sim = sim;
        }

        /// <param name="ticksLeft">To the cast's impact.</param>
        public void Finish(Entity caster, CastEnd end, int ticksLeft)
        {
            switch (end)
            {
                case CastEnd.Thrown:
                    _sim.Tick(ticksLeft);
                    break;
                case CastEnd.Stunned:
                    _sim.LandEffect(caster, StunContent.Stunned);
                    break;
                case CastEnd.Pushed:
                    _sim.Queue(new PushRequest { Target = caster, Direction = new float2(0f, -1f), Distance = 2f });
                    _sim.Tick();
                    break;
                case CastEnd.Ordered:
                    _sim.OrderManualMove(caster, _sim.LocalPosition(caster) + new float2(5f, 0f));
                    _sim.Tick();
                    break;
                case CastEnd.Dead:
                    _sim.RequestDamage(caster, 100000);
                    _sim.Tick();
                    break;
                case CastEnd.OffTheScreen:
                    _sim.Observe(Entity.Null);
                    _sim.Tick();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(end), end, null);
            }
        }
    }
}
