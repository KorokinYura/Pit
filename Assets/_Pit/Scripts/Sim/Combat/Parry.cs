using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A character's chances to parry a blow (SkillHits) and to strike back after one (<see cref="Counter"/>), in permille: the
    /// sums over its known passives whose requirements are met, at most 1000. ApplyPermanentStatsSystem writes it with the
    /// permanent stats. On characters alone (CharacterFactory): an enemy's chunk has no room for it, and no enemy parries.
    /// </summary>
    public struct Parry : IComponentData
    {
        public const int MaxPermille = 1000;

        public int ChancePermille;
        public int CounterPermille;
    }
}
