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
        /// <summary>
        /// A resurrection scroll: a dead member of the character's group lies within the use skill's range, doesn't get up yet and
        /// is raised by nobody else. The trigger of a FallenAlly use skill, and of no other.
        /// </summary>
        FallenMember = 30,
    }
}
