using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>Singleton that exists while player requests wait (see <see cref="SimRequestWriter.Hold"/>).</summary>
    public struct CommandHold : IComponentData
    {
    }

    /// <summary>Marks a request written while requests wait; it is also Disabled until the release.</summary>
    public struct HeldRequest : IComponentData
    {
    }
}
