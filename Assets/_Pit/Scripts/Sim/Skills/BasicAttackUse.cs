using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// A character's own setting: whether autobattle keeps its basic attack back while its looped attack skills cool down.
    /// Held back, it waits at their range, and still attacks when none of them could strike once ready
    /// (LoopedSkills.TryFindAttackReach). Manual orders ignore it.
    /// </summary>
    public struct BasicAttackUse : IComponentData
    {
        public bool IsHeldBack;
    }
}
