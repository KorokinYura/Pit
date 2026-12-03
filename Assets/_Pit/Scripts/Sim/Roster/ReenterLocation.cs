using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// On a hub group that should go back into a location, such as a group loaded from a save that was out in the field.
    /// ReenterLocationSystem turns it into a SendGroupRequest at the end of the tick, after the members' stats are
    /// recalculated, so the group enters on the next tick with its real full health.
    /// </summary>
    public struct ReenterLocation : IComponentData
    {
        public ContentId LocationId;
    }
}
