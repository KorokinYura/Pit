using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>Singleton with the player's gold and free hires, shared by all groups.</summary>
    public struct PlayerWallet : IComponentData
    {
        public long Gold;
        /// <summary>Free hires from quests, beside EconomyRules.FreeHires, which are used first.</summary>
        public int FreeHires;
    }
}
