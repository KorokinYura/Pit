namespace Pit.Sim.Content
{
    /// <summary>What an enemy is; only humanoids carry gold. Checked at the bake, no rule reads it.</summary>
    public enum CreatureKind
    {
        Humanoid = 0,
        /// <summary>Pays with trophies, never with gold.</summary>
        Beast = 10,
    }
}
