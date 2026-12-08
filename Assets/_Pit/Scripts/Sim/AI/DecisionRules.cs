using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>Singleton with values the AI decision systems share.</summary>
    public struct DecisionRules : IComponentData
    {
        /// <summary>An idle enemy farther than this from its home walks back.</summary>
        public float ReturnHomeDistance;
        /// <summary>A new character's SearchRadius (edge distance).</summary>
        public float DefaultSearchRadius;
        /// <summary>
        /// The smallest SearchRadius a character can have; no enemy attack or enemy-targeted skill reaches farther, so
        /// nothing hits a character from outside its radius (checked at bake).
        /// </summary>
        public float MinSearchRadius;
        /// <summary>The largest SearchRadius a character can have.</summary>
        public float MaxSearchRadius;
    }
}
