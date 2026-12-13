namespace Pit.Sim.Items
{
    /// <summary>
    /// The words of an item order's refusal that the interface says too, before it sends the order. A Burst system assigns
    /// one to a FixedString (never <c>new FixedString…(…)</c>, BC1016).
    /// </summary>
    public struct ItemRefusals
    {
        public const string DeadCharacter = "A dead character takes no item orders.";
        public const string MaxLevel = "The item is at its maximum level.";
        public const string NoChance = "The item can't be enhanced further.";
        public const string WrongScroll = "This scroll can't enhance this item.";
        /// <summary>HandOver.TooFar.</summary>
        public const string TooFar = "The characters are too far apart.";
        /// <summary>A one-handed weapon into the off hand of a character that knows no skill with AllowsDualWield.</summary>
        public const string OffHandWeapon = "A weapon in the off hand needs the Dual wield skill.";
        /// <summary>HandOver.NotHere, and anything from the stash to a character out in a location.</summary>
        public const string NotHere = "Items reach a character out in a location only from a character close to it there.";
    }
}
