namespace Pit.Sim.Roster
{
    /// <summary>
    /// The words of a hire's or a look change's refusal, said by <see cref="HireCharacterSystem"/>, <see cref="StartGameSystem"/> and
    /// <see cref="SetAppearanceSystem"/> and compared by the tavern window and the creation screen, which show only these. A Burst system assigns
    /// one to a FixedString (never <c>new FixedString…(…)</c>, BC1016).
    /// </summary>
    public struct RosterRefusals
    {
        /// <summary>HireCheck.TooMany: the limit of all characters, not of those in groups.</summary>
        public const string TooMany = "No room for another character: dismiss one first.";
        /// <summary>HireCheck.NoName: empty or only spaces.</summary>
        public const string NoName = "A character needs a name.";
        /// <summary>HireCheck.UnknownClass.</summary>
        public const string UnknownClass = "Unknown character class.";
        /// <summary>HireCheck.NotStarter: no one is hired yet and the class is not a starter class.</summary>
        public const string NotStarter = "Only a starter class can be the first character.";
        /// <summary>HireCheck.UnknownLook, and a look change's look that AppearanceOptions.IsValid refuses.</summary>
        public const string UnknownLook = "No such look: an unknown option, or one the body can't have.";
        /// <summary>HireCheck.NoGold: its own words, so the tavern never takes the shop's or a skill's for its own.</summary>
        public const string NoGold = "Not enough gold to hire.";
        /// <summary>A StartGameRequest in a world that has a character.</summary>
        public const string GameBegun = "The game has already begun.";
        /// <summary>A second look change for one character in one tick.</summary>
        public const string LookTwice = "The character's look was already changed this tick.";
        /// <summary>A look change with another body: the body is chosen at the hire and never changes (Yura, 2026-12-18; decision 55).</summary>
        public const string BodyFixed = "The body is chosen at hire.";
        /// <summary>A look change for something that is not a character.</summary>
        public const string NotACharacter = "Only a character has a look.";
    }
}
