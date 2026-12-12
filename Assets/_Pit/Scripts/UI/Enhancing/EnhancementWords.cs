namespace Pit.UI.Enhancing
{
    /// <summary>The enhancement window's words for where a broken item's crystals go and went.</summary>
    public sealed class EnhancementWords
    {
        private const string BagRisk = "If it fails, the item breaks; its crystals go to the bag.";
        private const string StashRisk = "If it fails, the item breaks; its crystals go to the stash.";
        private const string Broke = "The item broke.";

        /// <summary>What a breaking failure does; a constant, so a reference compares it.</summary>
        public string Risk(bool isStashItem)
        {
            return isStashItem ? StashRisk : BagRisk;
        }

        /// <summary>The result line of a broken item, with where its crystals went. One line: two places drop "The item" to fit two-digit counts.</summary>
        public string Broken(int bagCrystals, int stashCrystals)
        {
            if (bagCrystals > 0 && stashCrystals > 0)
            {
                return $"Broke: {bagCrystals} {Crystals(bagCrystals)} in the bag, {stashCrystals} in the stash.";
            }

            if (bagCrystals > 0)
            {
                return $"The item broke: {bagCrystals} {Crystals(bagCrystals)} in the bag.";
            }

            return stashCrystals > 0 ? $"The item broke: {stashCrystals} {Crystals(stashCrystals)} in the stash." : Broke;
        }

        private string Crystals(int count)
        {
            return count == 1 ? "crystal" : "crystals";
        }
    }
}
