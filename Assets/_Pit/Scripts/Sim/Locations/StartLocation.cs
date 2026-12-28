using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// Singleton, baked from authoring: where a new game begins, the one location open then (OpenedLocation), into which
    /// StartGameSystem sends the first character. None: every location is open and the first group stays in the hub.
    /// </summary>
    public struct StartLocation : IComponentData
    {
        public ContentId LocationId;
    }
}
