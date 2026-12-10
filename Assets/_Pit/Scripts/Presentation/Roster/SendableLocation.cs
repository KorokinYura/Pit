using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>A location a group can be sent to.</summary>
    public readonly struct SendableLocation
    {
        public readonly ContentId Id;
        public readonly string DisplayName;

        public SendableLocation(ContentId id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }
    }
}
