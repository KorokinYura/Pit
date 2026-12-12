#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>
    /// The debug panel's test tools; only in the editor and development builds, so a release build has no way to give.
    /// Refusals come back as CommandRejectedEvents. Only Pit.DevTools calls it.
    /// </summary>
    public interface IDevCommandSender
    {
        /// <summary>Puts <paramref name="count"/> of the item into the character's inventory, anywhere; what doesn't fit is dropped.</summary>
        void GiveItem(Entity character, ContentId item, int count);

        /// <summary>Adds a positive <paramref name="amount"/> to the player's gold.</summary>
        void GiveGold(int amount);
    }
}
#endif
