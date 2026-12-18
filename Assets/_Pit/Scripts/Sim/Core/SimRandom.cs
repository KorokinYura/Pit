using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Core
{
    /// <summary>Singleton random source. All simulation randomness goes through it so a seed reproduces a run.</summary>
    public struct SimRandom : IComponentData
    {
        /// <summary>The chance, in permille, from which a roll always succeeds.</summary>
        public const int CertainPermille = 1000;

        public Random Value;

        /// <summary>Rolls a chance given in permille (0 to CertainPermille). Advances the random state.</summary>
        public bool RollPermille(int chancePermille)
        {
            return Value.NextInt(0, CertainPermille) < chancePermille;
        }
    }
}
