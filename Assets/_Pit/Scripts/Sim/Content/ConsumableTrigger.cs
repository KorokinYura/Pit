namespace Pit.Sim.Content
{
    /// <summary>When autobattle uses a consumable from a looped skill-bar slot.</summary>
    public enum ConsumableTrigger
    {
        /// <summary>A buff (potion or buff scroll): its use skill's effect is not active on the character.</summary>
        EffectMissing = 0,
        /// <summary>A healing potion: the character's health is below its HealThreshold.</summary>
        LowHealth = 10,
        /// <summary>A mana potion: the character's mana is below its ManaThreshold.</summary>
        LowMana = 20,
    }
}
