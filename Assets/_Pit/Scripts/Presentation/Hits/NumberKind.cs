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
        /// <summary>Mana restored; follows the heal numbers' switch.</summary>
        Mana = 40,
        /// <summary>Drawn as restored mana; follows the regeneration numbers' switch.</summary>
        ManaRegeneration = 50,
    }
}
