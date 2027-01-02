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
        /// <summary>Damage a shield took a part of: the word before the number; follows the damage numbers' switch.</summary>
        Block = 60,
        /// <summary>The same of a crit.</summary>
        CritBlock = 70,
        /// <summary>A hit that two swords turned aside: the word alone; follows the damage numbers' switch.</summary>
        Parry = 80,
    }
}
