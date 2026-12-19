using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// A window that can be opened on one of the player's groups, also when it was open on something else: the groups
    /// window on a group's settings. Whoever opens it asks for this instead of casting to the window's controller.
    /// </summary>
    public interface IOpensOnGroup
    {
        /// <summary>Goes to the group; to what it shows without one when the group is gone.</summary>
        void OpenGroup(Entity group);
    }
}
