using Pit.Sim.Content;
using Pit.Sim.Crafting;

namespace Pit.Commands
{
    public sealed class CraftCommandSender : ICraftCommandSender
    {
        private readonly SimRequestWriter _writer;

        public CraftCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void Craft(ContentId recipeId, int times)
        {
            _writer.Write(new CraftItemRequest { RecipeId = recipeId, Times = times });
        }
    }
}
