using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The tavern's test content: the test content's classes with starting gear (the warrior a sword, armor and a leather
    /// cap; the cleric, not a starter class, six pieces, one more than the window's lines) and a copy of the shipped catalog
    /// with a cleric asset (a copy of the warrior's) listed before the warrior, so the first class is not a starter class.
    /// </summary>
    public sealed class TavernContent
    {
        public const string Cleric = "cleric";
        public const string Warrior = "warrior";

        /// <param name="created">Gets every object made here, for the caller to destroy.</param>
        public (ContentCatalog Catalog, ContentDefinitions Content) Create(List<Object> created)
        {
            var content = new TestContent().Create();
            content.Items.Add(new ItemDefinition { Key = "cloth_gloves", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Gloves, Armor = ArmorType.Robe, Price = 100 });
            content.Items.Add(new ItemDefinition { Key = "cloth_boots", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Boots, Armor = ArmorType.Robe, Price = 100 });
            content.Classes.Find(c => c.Key == Warrior).StartingGear = new List<string> { "rusty_sword", "cloth_armor", "leather_cap" };
            content.Classes.Find(c => c.Key == Cleric).StartingGear = new List<string> { "rusty_sword", "wooden_shield", "leather_cap", "cloth_armor", "cloth_cloak", "cloth_gloves" };

            var shipped = new ShippedContent().LoadCatalog();
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets = new List<ScriptableObject>(shipped.Assets);
            created.Add(catalog);
            int warrior = catalog.Assets.FindIndex(asset => asset is ClassAsset && asset.name == Warrior);
            var cleric = Object.Instantiate((ClassAsset)catalog.Assets[warrior]);
            cleric.name = Cleric;
            cleric.DisplayName = "Cleric";
            cleric.IsStarter = false;
            created.Add(cleric);
            catalog.Assets.Insert(warrior, cleric);
            return (catalog, content);
        }
    }
}
