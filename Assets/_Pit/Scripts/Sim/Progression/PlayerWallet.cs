using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>Singleton with the player's gold and what the next hire's price counts, shared by all groups.</summary>
    public struct PlayerWallet : IComponentData
    {
        public long Gold;
        /// <summary>Free hires from quests, beside EconomyRules.FreeHires, which are used first.</summary>
        public int FreeHires;
        /// <summary>
        /// How many characters were ever hired, the dismissed too: never fewer than there are, so a dismissal brings back no
        /// free hire.
        /// </summary>
        public int HiredCount;
    }
}
