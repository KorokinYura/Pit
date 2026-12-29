using Pit.Sim.Core;
using Pit.Sim.Physics;
using Unity.Mathematics;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// Whether a character is at a passage: at most SimConfig.PassageRange from its body's edge to the passage's place, walls or not.
    /// Finding one (FindPassageSystem) and going through it (ManualOrders) ask this one call.
    /// </summary>
    public readonly struct PassageRule
    {
        private readonly float _range;

        public PassageRule(in SimConfig config)
        {
            _range = config.PassageRange;
        }

        /// <param name="isTogether">The character is a living unit in the passage's location; its body is read only then.</param>
        public bool IsAt(bool isTogether, in UnitBody character, float2 passagePlace)
        {
            return isTogether && character.EdgeDistanceTo(passagePlace) <= _range;
        }
    }
}
