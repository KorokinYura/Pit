namespace Pit.Sim.Content
{
    /// <summary>A normal scroll destroys the item on failure; a stable one leaves it untouched.</summary>
    public enum ScrollType
    {
        Normal = 0,
        Stable = 10,
    }
}
