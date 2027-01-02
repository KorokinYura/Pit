namespace Pit.Sim.Locations
{
    /// <summary>
    /// The words of the refusals that name a closed location or a boss's den, said by the group commands and shown by the interface on a
    /// button that is off for the same reason. A Burst system assigns one to a FixedString (never
    /// <c>new FixedString…(…)</c>, BC1016).
    /// </summary>
    public struct LocationRefusals
    {
        /// <summary>A recall, the hub view or leaving a group while the hub isn't open yet.</summary>
        public const string HubClosed = "The way to the village isn't open yet.";
        /// <summary>A send to a location that isn't open yet.</summary>
        public const string LocationClosed = "The way there isn't open yet.";
        /// <summary>An entry into a boss location without its key.</summary>
        public const string NoKey = "You need a key to go in.";
        /// <summary>A rejoin in a boss location: only a resurrection raises the dead there.</summary>
        public const string NoRejoinInDen = "Nobody can rejoin in a boss's lair.";
        /// <summary>A move from the hub into a group that is in a boss location.</summary>
        public const string NoJoinInDen = "Nobody can join a group in a boss's lair.";
    }
}
