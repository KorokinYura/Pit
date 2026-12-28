using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The circle around an enemy's home in which it goes for its targets (EnemyDecisionSystem). Only where the target stands counts,
    /// never where the enemy is: its way there may lead outside.
    /// </summary>
    public readonly struct Territory
    {
        private readonly float2 _home;
        private readonly float _range;

        /// <param name="range">EnemyBlob.LeashRange, from center to center.</param>
        public Territory(float2 home, float range)
        {
            _home = home;
            _range = range;
        }

        public bool Contains(float2 targetPosition)
        {
            return math.distancesq(targetPosition, _home) <= _range * _range;
        }
    }
}
