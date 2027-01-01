using Pit.Sim.Content;

namespace Pit.UI.Wiki
{
    /// <summary>One line of a tab's list.</summary>
    public readonly struct WikiEntry
    {
        /// <summary>What stands for the name of anything closed.</summary>
        public const string ClosedName = "???";
        /// <summary>What stands for its chance or count.</summary>
        public const string ClosedValue = "?";

        public readonly ContentId Id;
        /// <summary>A kept string; <see cref="ClosedName"/> for a closed entry.</summary>
        public readonly string Name;
        public readonly bool IsOpen;

        public WikiEntry(ContentId id, string name, bool isOpen)
        {
            Id = id;
            Name = name;
            IsOpen = isOpen;
        }
    }
}
