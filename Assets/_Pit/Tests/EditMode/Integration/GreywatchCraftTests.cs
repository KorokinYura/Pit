using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Content;
using Pit.Tests.Support;

namespace Pit.Tests.Integration
{
    /// <summary>The way to a weapon of Greywatch steel in a new game of the shipped content and config.</summary>
    public sealed class GreywatchCraftTests
    {
        private const string Sword = "greywatch_sword";
        private const string Page = "recipe_greywatch_sword";

        [Test]
        public void BuyTheRecipe_Learn_Refine_CraftTheSword()
        {
            using var subscene = new SimulationSubscene();
            using var sim = new SimTestWorld(new ShippedContent().Create(), settings: subscene.Find<SimConfigAuthoring>(), ticks: 1, startLocation: "outpost");
            sim.StartGame("Bran", "warrior");
            var stash = sim.InventoryOf(sim.Stash);
            // The steel drops nowhere yet; the ore, the leather and the gold are what play brings.
            sim.Give(sim.Stash, "greywatch_steel", 1);
            sim.Give(sim.Stash, "iron_ore", 25);
            sim.Give(sim.Stash, "leather", 15);
            sim.Gold = 5000;

            sim.Buy("general_store", Page, 1, stash);
            Assert.That((sim.Gold, sim.CountOf(sim.Stash, Page)), Is.EqualTo((0L, 1)));
            Assert.That(sim.IsRecipeKnown(Sword), Is.False);

            int slot = Enumerable.Range(0, 1000).First(index => sim.SeenStack(stash, index).ItemId.Equals(new ContentId(Page)));
            sim.LearnRecipe(stash, slot);
            Assert.That(sim.IsRecipeKnown(Sword), Is.True);

            sim.Craft("iron_ingot", 5);
            sim.Craft("treated_leather", 3);
            sim.Craft(Sword);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CountOf(sim.Stash, Sword), Is.EqualTo(1));
            foreach (string used in new[] { Page, "greywatch_steel", "iron_ore", "iron_ingot", "leather", "treated_leather" })
            {
                Assert.That(sim.CountOf(sim.Stash, used), Is.Zero, used);
            }
        }
    }
}
