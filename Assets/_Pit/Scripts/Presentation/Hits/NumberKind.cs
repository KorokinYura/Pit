namespace Pit.Presentation.Hits
{
    /// <summary>What a number shows: its size, its text and which display switch it follows.</summary>
    public enum NumberKind
    {
        Damage = 0,
        CritDamage = 10,
        Heal = 20,
        /// <summary>Drawn as a heal, with a display switch of its own.</summary>
        Regeneration = 30,
    }
}
