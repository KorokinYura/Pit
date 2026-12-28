namespace Pit.Sim.Content
{
    /// <summary>Whether an enemy attacks first; in all else the two fight alike.</summary>
    public enum Temperament
    {
        /// <summary>Goes for whoever comes into its aggro range.</summary>
        Aggressive = 0,
        /// <summary>Goes for whoever is in its aggro range only once it was attacked, until it has nobody left to fight.</summary>
        Passive = 10,
    }
}
