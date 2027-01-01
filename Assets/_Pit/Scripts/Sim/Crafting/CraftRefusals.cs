using Pit.Sim.Items;

namespace Pit.Sim.Crafting
{
    /// <summary>
    /// The words of a refusal to craft, said by <see cref="CraftItemSystem"/> and compared by the forge window, which shows only
    /// its own system's, and to learn a recipe, said by <see cref="LearnRecipeSystem"/>. A Burst system assigns one
    /// to a FixedString (never <c>new FixedString…(…)</c>, BC1016).
    /// </summary>
    public struct CraftRefusals
    {
        /// <summary>A recipe the content doesn't have.</summary>
        public const string Unknown = "Unknown recipe.";
        /// <summary>A craft of a recipe the player doesn't know (KnownRecipeLookup).</summary>
        public const string NotLearned = "This recipe isn't learned.";
        /// <summary>Times below 1, or a result count that doesn't fit an int.</summary>
        public const string InvalidCount = "Invalid craft count.";
        /// <summary>The stash's plain stacks hold too few of an ingredient.</summary>
        public const string NotEnough = "Not enough ingredients in the stash.";
        /// <summary>The result doesn't fit the stash, the slots its ingredients free counted as free.</summary>
        public const string StashFull = ItemRefusals.StashFull;
        /// <summary>Learning from an item of another kind than Recipe.</summary>
        public const string TeachesNothing = "This item teaches no recipe.";
        /// <summary>Learning a recipe the player knows.</summary>
        public const string AlreadyKnown = "You know this recipe already.";
    }
}
