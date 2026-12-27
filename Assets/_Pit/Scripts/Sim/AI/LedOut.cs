using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Enabled on an enemy that lost its target because that one went outside its Territory, until it is home or has a target again:
    /// HealLedOutSystem gives it its health back meanwhile. Full health doesn't end it, so one shot after that heals again. On enemies
    /// only, switched by EnemyDecisionSystem. Not saved, as no enemy is.
    /// </summary>
    public struct LedOut : IComponentData, IEnableableComponent
    {
        /// <summary>The health regained that no HealEvent has shown yet, in hundredths of a point.</summary>
        public int Unshown;
    }
}
