using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>A character's own threshold: below this percent of MaxHp autobattle drinks a looped healing potion.</summary>
    public struct HealThreshold : IComponentData
    {
        public int Percent;
    }
}
