using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// A character's own autobattle search distance: it looks for enemies and loot only this far from its body (edge
    /// distance). Within DecisionRules.MinSearchRadius…MaxSearchRadius; manual orders ignore it.
    /// </summary>
    public struct SearchRadius : IComponentData
    {
        public float Value;
    }
}
