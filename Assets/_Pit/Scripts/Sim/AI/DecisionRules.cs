using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>Singleton with values the AI decision systems share.</summary>
    public struct DecisionRules : IComponentData
    {
        /// <summary>An idle enemy farther than this from its home walks back.</summary>
        public float ReturnHomeDistance;
    }
}
