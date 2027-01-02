namespace Pit.Sim.Items
{
    /// <summary>
    /// The words of an item order's refusal that several systems say, or the interface too before it sends the order. A
    /// Burst system assigns one to a FixedString (never <c>new FixedString…(…)</c>, BC1016).
    /// </summary>
    public struct ItemRefusals
    {
        /// <summary>An order that names an inventory or equipment that isn't there (ItemContainers.Exists).</summary>
        public const string NoContainer = "Item container does not exist.";
        public const string DeadCharacter = "A dead character takes no item orders.";
        public const string MaxLevel = "The item is at its maximum level.";
        public const string NoChance = "The item can't be enhanced further.";
        public const string WrongScroll = "This scroll can't enhance this item.";
        /// <summary>HandOver.TooFar.</summary>
        public const string TooFar = "The characters are too far apart.";
        /// <summary>The shared stash has no room (SharedStash.Capacity) for anything of what would go in, or for all of an all-or-nothing result.</summary>
        public const string StashFull = "The stash is full.";
        /// <summary>A one-handed weapon into the off hand of a character whose HandRights.Paired is empty.</summary>
        public const string OffHandWeapon = "A weapon in the off hand needs the Dual wield skill.";
        /// <summary>
        /// A one-handed weapon that is not in HandRights.Paired into the off hand of a character that may hold others there, and
        /// any move that leaves two hands that make no pair.
        /// </summary>
        public const string NoPair = "This weapon can't be one of a pair.";
        /// <summary>HandOver.NotHere, and anything from the stash to a character out in a location.</summary>
        public const string NotHere = "Items reach a character out in a location only from a character close to it there.";
        /// <summary>An order for a slot that holds something else than the player saw in it.</summary>
        public const string ItemGone = "The slot no longer holds that item.";
        /// <summary>A dismantle line whose stash slot no longer holds the listed item and instance (the page drops such a line itself).</summary>
        public const string SlotChanged = "Only the expected item in an unlocked stash slot can be dismantled.";
        /// <summary>DismantleCheck.Locked.</summary>
        public const string Locked = "Locked items can't be dismantled.";
        /// <summary>DismantleCheck.NotDismantlable.</summary>
        public const string NotDismantlable = "This item can't be dismantled.";
    }
}
