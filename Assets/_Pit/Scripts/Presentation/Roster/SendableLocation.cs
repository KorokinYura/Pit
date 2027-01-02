using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>A location a group can be sent to.</summary>
    public readonly struct SendableLocation
    {
        public readonly ContentId Id;
        public readonly string DisplayName;
        /// <summary>The key an entry takes; none for an ordinary location.</summary>
        public readonly ContentId KeyId;
        /// <summary>The key's display name; empty without one.</summary>
        public readonly string KeyName;

        public SendableLocation(ContentId id, string displayName, ContentId keyId, string keyName)
        {
            Id = id;
            DisplayName = displayName;
            KeyId = keyId;
            KeyName = keyName;
        }

        /// <summary>A boss location, entered with a key.</summary>
        public bool NeedsKey => !KeyId.IsNone;

        /// <summary>The key with how many a group has: "Wolf lure: 2".</summary>
        public string KeyLine(int count) => $"{KeyName}: {count}";
    }
}
