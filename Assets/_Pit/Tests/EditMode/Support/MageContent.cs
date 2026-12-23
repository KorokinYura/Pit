using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>The shipped elemental mage (Plan 06 M6 Task 8) for the tests: its keys, and the shipped content on the test maps.</summary>
    public sealed class MageContent
    {
        public const string Mage = "elemental_mage";
        public const string Fireball = "fireball";
        public const string Spark = "spark";
        public const string WoodenStaff = "wooden_staff";
        public const string ClothArmor = "cloth_armor";

        /// <summary>Everything the game ships on the test content's locations, its rats with this much health.</summary>
        public ContentDefinitions Create(int ratHealth)
        {
            var content = new ShippedContent().Create();
            content.Locations = new TestContent().Create().Locations;
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = ratHealth;
            return content;
        }
    }
}
