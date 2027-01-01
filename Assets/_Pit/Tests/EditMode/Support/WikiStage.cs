using System;
using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Pit.Sim.Quests;
using Pit.UI.Common;
using Pit.UI.Wiki;
using Unity.Entities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// What the wiki knows over a world of the given content, after its first tick and read: a catalog that lists the content's
    /// enemies, quests, recipes and locations in its order (the hub with the content's first shop), the facts, the readers the
    /// answers come from and the answers to what is open. Every location is open unless <c>startLocation</c> names the one a new
    /// game begins in. A throw while building disposes what was built.
    /// </summary>
    public sealed class WikiStage : IDisposable
    {
        private readonly List<Object> _created = new List<Object>();

        public WikiStage(ContentDefinitions content, string? startLocation = null)
        {
            Sim = new SimTestWorld(content, decisions: false, ticks: 1, startLocation: startLocation);
            try
            {
                var assets = new ContentAssetIndex(CreateCatalog(content));
                Recipes = new KnownRecipes(Sim.World);
                Quests = new QuestsReader(Sim.World, assets);
                Facts = new WikiFacts(Sim.World, assets);
                Knowledge = new WikiKnowledge(Sim.World, Facts, Recipes, new SendableLocations(Sim.World, assets), Quests);
                Read();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public SimTestWorld Sim { get; }

        public KnownRecipes Recipes { get; } = null!;

        public QuestsReader Quests { get; } = null!;

        public WikiFacts Facts { get; } = null!;

        public WikiKnowledge Knowledge { get; } = null!;

        /// <summary>A frame with the window open: the interface reads the quest log and the known recipes first.</summary>
        public void Read()
        {
            Quests.Read();
            Recipes.Read();
            Knowledge.Read();
        }

        public void Meet(string enemy, int kills = 0)
        {
            Buffer<MetEnemy>().Add(new MetEnemy { EnemyId = new ContentId(enemy), Kills = kills });
        }

        public void FindDrop(string enemy, string item)
        {
            Buffer<FoundDrop>().Add(new FoundDrop { EnemyId = new ContentId(enemy), ItemId = new ContentId(item) });
        }

        public void FindItem(string item)
        {
            Buffer<FoundItem>().Add(new FoundItem { ItemId = new ContentId(item) });
        }

        public DynamicBuffer<ActiveQuest> TakenQuests => Buffer<ActiveQuest>();

        public DynamicBuffer<CompletedQuest> CompletedQuests => Buffer<CompletedQuest>();

        /// <summary>The singleton buffer, for writing.</summary>
        public DynamicBuffer<T> Buffer<T>() where T : unmanaged, IBufferElementData
        {
            using var query = Sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<T>());
            return query.GetSingletonBuffer<T>();
        }

        public void Dispose()
        {
            Sim.Dispose();
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }
        }

        private ContentCatalog CreateCatalog(ContentDefinitions content)
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(content.Enemies.Select(enemy => Create<EnemyAsset>(enemy.Key)));
            catalog.Assets.AddRange(content.Quests.Select(quest => Create<QuestAsset>(quest.Key)));
            catalog.Assets.AddRange(content.Recipes.Select(recipe => Create<RecipeAsset>(recipe.Key)));
            foreach (var definition in content.Locations)
            {
                var location = Create<LocationAsset>(definition.Key);
                location.DisplayName = definition.Key;
                location.IsHub = definition.IsHub;
                location.Shop = definition.IsHub ? Create<ShopAsset>(content.Shops[0].Key) : null;
                catalog.Assets.Add(location);
            }

            return catalog;
        }

        private T Create<T>(string key) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = key;
            _created.Add(asset);
            return asset;
        }
    }
}
