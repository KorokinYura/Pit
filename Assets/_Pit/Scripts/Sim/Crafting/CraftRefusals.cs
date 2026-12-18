using Pit.Sim.Items;

namespace Pit.Sim.Crafting
{
    /// <summary>
    /// The words of a craft's refusal, said by <see cref="CraftItemSystem"/> and compared by the forge window, which shows
    /// only these. A Burst system assigns one to a FixedString (never <c>new FixedString…(…)</c>, BC1016).
    /// </summary>
    public struct CraftRefusals
    {
        /// <summary>A recipe the content doesn't have.</summary>
        public const string Unknown = "Unknown recipe.";
        /// <summary>Times below 1, or a result count that doesn't fit an int.</summary>
        public const string InvalidCount = "Invalid craft count.";
        /// <summary>The stash's plain stacks hold too few of an ingredient.</summary>
        public const string NotEnough = "Not enough ingredients in the stash.";
        /// <summary>The result doesn't fit the stash, the slots its ingredients free counted as free.</summary>
        public const string StashFull = ItemRefusals.StashFull;
    }
}
