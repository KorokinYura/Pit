#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>
    /// The debug panel's test tools; only in the editor and development builds, so a release build has none of them.
    /// Refusals come back as CommandRejectedEvents. Only Pit.DevTools calls it.
    /// </summary>
    public interface IDevCommandSender
    {
        /// <summary>Puts <paramref name="count"/> of the item into the character's inventory, anywhere; what doesn't fit is dropped.</summary>
        void GiveItem(Entity character, ContentId item, int count);

        /// <summary>Adds a positive <paramref name="amount"/> to the player's gold.</summary>
        void GiveGold(int amount);

        /// <summary>
        /// Adds <paramref name="amount"/> (1 to GiveXpRules.MaxAmount) to the character's experience, anywhere; it levels up as
        /// from kills.
        /// </summary>
        void GiveXp(Entity character, long amount);

        /// <summary>
        /// Kills every living enemy of the location the group is in, as damage dealt by <paramref name="killer"/>. With
        /// Entity.Null, or a killer not alive in that location, nobody is credited: no gold, experience or quest progress.
        /// </summary>
        void KillEnemies(Entity group, Entity killer);

        /// <summary>Full health for the group's living members in its location, and its fallen ones raised as Rejoin does, without the delay.</summary>
        void HealGroup(Entity group);

        /// <summary>Completes the training's quests, without their rewards, and opens every location, the hub too; done before the other commands of the same tick.</summary>
        void CompleteTraining();
    }
}
#endif
