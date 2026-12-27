using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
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

        /// <summary>The neutral content on the test content's locations, its rats with this much health.</summary>
        public ContentDefinitions CreateOnTestMaps(int ratHealth)
        {
            var content = CreateNeutral();
            content.Locations = new TestContent().Create().Locations;
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = ratHealth;
            return content;
        }

        /// <summary>
        /// Has every enemy of shipped content attack first, for a test that measures a fight or a chase nobody has to start: by
        /// themselves the shipped animals are calm.
        /// </summary>
        public void MakeEnemiesAggressive(ContentDefinitions content)
        {
            foreach (var enemy in content.Enemies)
            {
                enemy.Temperament = Temperament.Aggressive;
            }
        }

        /// <summary>Has nobody call for help, for a test that sets its enemies on their attackers itself, each in its tick.</summary>
        public void RemoveClans(ContentDefinitions content)
        {
            foreach (var enemy in content.Enemies)
            {
                enemy.Clan = string.Empty;
                enemy.AssistRange = 0f;
            }
        }
    }
}
