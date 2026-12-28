using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Core
{
    /// <summary>Singleton random source. All simulation randomness goes through it so a seed reproduces a run.</summary>
    public struct SimRandom : IComponentData
    {
        public Random Value;

        /// <summary>Rolls a chance given in permille (0 to 1000). Advances the random state.</summary>
        public bool RollPermille(int chancePermille)
        {
            return Value.NextInt(0, 1000) < chancePermille;
        }

        /// <summary>Rolls a chance given in millionths (0 to 1,000,000). Advances the random state.</summary>
        public bool RollPerMillion(int chancePerMillion)
        {
            return Value.NextInt(0, 1_000_000) < chancePerMillion;
        }
    }
}
