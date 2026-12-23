using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Request to raise a fallen character where its body lies (ReviveSystem), with this percent of its max health and mana.
    /// The impact of a FallenAlly skill creates it (SkillHits.Request); it is dropped without a word when the character is no
    /// longer fallen in a location or already gets up: that cast is wasted.
    /// </summary>
    public struct ReviveRequest : IComponentData
    {
        public Entity Character;
        /// <summary>1…100.</summary>
        public int Percent;
    }
}
