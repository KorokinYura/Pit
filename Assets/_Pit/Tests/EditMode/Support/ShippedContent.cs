using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Mathematics;
using UnityEditor;

namespace Pit.Tests.Support
{
    /// <summary>The game's shipped content: the one catalog that Main.unity and the simulation subscene use.</summary>
    public sealed class ShippedContent
    {
        public const string CatalogPath = "Assets/_Pit/Content/ContentCatalog.asset";

        /// <summary>The shipped catalog; an asset, so nothing to destroy.</summary>
        public ContentCatalog LoadCatalog()
        {
            return AssetDatabase.LoadAssetAtPath<ContentCatalog>(CatalogPath);
        }

        /// <summary>Everything the game ships, as the simulation reads it.</summary>
        public ContentDefinitions Create()
        {
            return new ContentAssetConverter(new MapReader()).Convert(LoadCatalog().Assets);
        }

        /// <summary>The same with every class's base stats neutral, so that its stats are its own and its gear's plain numbers.</summary>
        public ContentDefinitions CreateNeutral()
        {
            var content = Create();
            foreach (var characterClass in content.Classes)
            {
                characterClass.CharacterStats = new TestContent().NeutralStats();
            }

            return content;
        }

        /// <summary>The test content's locations in place of the shipped ones, and no quests: they name the people and places of those. A boss key, which would open none, is a part there.</summary>
        public void UseTestMaps(ContentDefinitions content)
        {
            content.Locations = new TestContent().Create().Locations;
            content.Quests.Clear();
            content.Items.FindAll(item => item.Kind == ItemKind.BossKey).ForEach(key => key.Kind = ItemKind.Part);
        }

        /// <summary>The neutral content on the test content's locations, its rats with this much health.</summary>
        public ContentDefinitions CreateOnTestMaps(int ratHealth)
        {
            var content = CreateNeutral();
            UseTestMaps(content);
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = ratHealth;
            return content;
        }

        /// <summary>Three rats in the arena of the test maps that attack first and come back soon after they die.</summary>
        public void AddFightingRats(ContentDefinitions content)
        {
            MakeEnemiesAggressive(content);
            var zone = new TestContent().Zone("rat", 50, new int2(7, 7), new int2(7, 2), new int2(2, 7));
            zone.Count = 3;
            content.Locations.Find(location => location.Key == "arena").SpawnZones.Add(zone);
        }

        /// <summary>
        /// Has every enemy of shipped content but the dummies attack first, for a test that measures a fight or a chase nobody has to start: by
        /// themselves the shipped animals are calm.
        /// </summary>
        public void MakeEnemiesAggressive(ContentDefinitions content)
        {
            foreach (var enemy in content.Enemies.FindAll(enemy => !enemy.IsDummy))
            {
                enemy.Temperament = Temperament.Aggressive;
            }
        }
    }
}
