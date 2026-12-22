using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// A character's own threshold: below this percent of MaxMana autobattle drinks a looped mana potion, and any looped
    /// skill that restores mana is worth using on it.
    /// </summary>
    public struct ManaThreshold : IComponentData
    {
        public int Percent;
    }
}
