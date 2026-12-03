using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Singleton: how many characters may be in groups at once. Starts at SimConfig.StartingActiveCharacterLimit and
    /// grows with quest rewards; saved.
    /// </summary>
    public struct ActiveCharacterLimit : IComponentData
    {
        public int Value;
    }
}
