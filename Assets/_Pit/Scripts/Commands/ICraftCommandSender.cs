using Pit.Sim.Content;

namespace Pit.Commands
{
    /// <summary>Crafting commands; invalid ones come back as CommandRejectedEvents.</summary>
    public interface ICraftCommandSender
    {
        /// <summary>Runs a recipe <paramref name="times"/> times with ingredients from the stash.</summary>
        void Craft(ContentId recipeId, int times);
    }
}
