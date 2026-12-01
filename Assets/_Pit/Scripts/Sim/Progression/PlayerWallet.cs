using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>Singleton with the player's gold, shared by all groups.</summary>
    public struct PlayerWallet : IComponentData
    {
        public long Gold;
    }
}
