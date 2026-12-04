using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.App;
using Pit.Authoring;
using Pit.Presentation;
using Pit.Sim.Content;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Presentation
{
    public sealed class MainSceneTests
    {
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string RendererPath = "Assets/Settings/Renderer2D.asset";

        [Test]
        public void MainScene_PresentationWired()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(MainScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(MainScenePath) : EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            try
            {
                var presentation = FindInScene<PresentationScene>(scene);
                Assert.That(presentation.Grid, Is.Not.Null);
                Assert.That(presentation.FloorTilemap, Is.Not.Null);
                Assert.That(presentation.WallTilemap, Is.Not.Null);
                Assert.That(presentation.ViewRoot, Is.Not.Null);
                Assert.That(presentation.CameraTarget, Is.Not.Null);
                Assert.That(presentation.Camera, Is.Not.Null);
                Assert.That(presentation.Camera.orthographic, Is.True);
                Assert.That(presentation.Grid.cellLayout, Is.EqualTo(GridLayout.CellLayout.Isometric));
                Assert.That(presentation.Grid.cellSize, Is.EqualTo(new Vector3(1f, 0.5f, 1f)));
                Assert.That(presentation.FloorTilemap.layoutGrid, Is.EqualTo(presentation.Grid));
                Assert.That(presentation.WallTilemap.layoutGrid, Is.EqualTo(presentation.Grid));
                AssertRenderer(presentation.FloorTilemap, TilemapRenderer.Mode.Chunk, "Ground");
                AssertRenderer(presentation.WallTilemap, TilemapRenderer.Mode.Individual, "Units");

                var scope = new SerializedObject(FindInScene<PitLifetimeScope>(scene));
                Assert.That(scope.FindProperty("_presentationScene").objectReferenceValue, Is.EqualTo(presentation));
                var config = scope.FindProperty("_presentationConfig").objectReferenceValue as PresentationConfig;
                Assert.That(config, Is.Not.Null);
                Assert.That(config!.FloorTile, Is.Not.Null);
                Assert.That(config.WallTile, Is.Not.Null);
                AssertUnitLook(config);
                AssertLootLook(config, presentation.FloorTilemap.GetComponent<TilemapRenderer>());
            }
            finally
            {
                // A scene someone already had open stays open.
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [Test]
        public void ProjectSettings_SortingLayersAndCustomAxis()
        {
            var names = new List<string>();
            foreach (var layer in SortingLayer.layers)
            {
                names.Add(layer.name);
            }

            Assert.That(names, Is.EqualTo(new[] { "Default", "Ground", "Units", "Overlay" }));
            var renderer = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(RendererPath));
            Assert.That(renderer.FindProperty("m_TransparencySortMode").intValue, Is.EqualTo((int)TransparencySortMode.CustomAxis));
            Assert.That(renderer.FindProperty("m_TransparencySortAxis").vector3Value, Is.EqualTo(new Vector3(0f, 1f, 0f)));
        }

        [Test]
        public void ShippedField_EveryFloorCellReachable()
        {
            var assets = new List<ScriptableObject>();
            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Pit/Content" }))
            {
                assets.Add(AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid)));
            }

            var blob = new ContentBlobBuilder().Build(new ContentAssetConverter().Convert(assets));
            try
            {
                ref var field = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("field"))];
                Assert.That(field.Size, Is.EqualTo(new int2(24, 24)));
                Assert.That(field.EntryPosition, Is.EqualTo(new float2(1.5f, 1.5f)));
                var entryCell = (int2)math.floor(field.EntryPosition);
                int entryRegion = field.Regions[entryCell.y * field.Size.x + entryCell.x];
                int blockedCount = 0;
                for (int cell = 0; cell < field.Walkable.Length; cell++)
                {
                    if (!field.Walkable[cell])
                    {
                        blockedCount++;
                        continue;
                    }

                    Assert.That(field.Regions[cell], Is.EqualTo(entryRegion), $"cell ({cell % field.Size.x}, {cell / field.Size.x}) is cut off");
                }

                Assert.That(blockedCount, Is.GreaterThan(0), "the field has walls");
                Assert.That(field.SpawnPoints.Length, Is.EqualTo(8));
                for (int i = 0; i < field.SpawnPoints.Length; i++)
                {
                    Assert.That(field.SpawnPoints[i].EnemyId, Is.EqualTo(new ContentId("rat")));
                    Assert.That(math.distance(field.SpawnPoints[i].Position, field.EntryPosition), Is.GreaterThanOrEqualTo(5f), $"spawn point {i}");
                }
            }
            finally
            {
                blob.Dispose();
            }
        }

        private void AssertRenderer(Tilemap tilemap, TilemapRenderer.Mode mode, string sortingLayer)
        {
            var renderer = tilemap.GetComponent<TilemapRenderer>();
            Assert.That(renderer, Is.Not.Null, tilemap.name);
            Assert.That(renderer.mode, Is.EqualTo(mode), tilemap.name);
            Assert.That(renderer.sortingLayerName, Is.EqualTo(sortingLayer), tilemap.name);
        }

        /// <summary>The shipped unit and health bar look is set and sane; the exact values are the designer's.</summary>
        private void AssertUnitLook(PresentationConfig config)
        {
            Assert.That(config.UnitSprite, Is.Not.Null);
            Assert.That(config.BarSprite, Is.Not.Null);
            Assert.That(config.CharacterColor.a, Is.GreaterThan(0f));
            Assert.That(config.EnemyColor.a, Is.GreaterThan(0f));
            Assert.That(config.CharacterColor, Is.Not.EqualTo(config.EnemyColor), "characters and enemies are told apart");
            Assert.That(config.HealthBarBack.a, Is.GreaterThan(0f));
            Assert.That(config.HealthBarFill.a, Is.GreaterThan(0f));
            Assert.That(config.HealthBarSize.x, Is.GreaterThan(0f));
            Assert.That(config.HealthBarSize.y, Is.GreaterThan(0f));
            Assert.That(config.HealthBarOffset, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.SnapDistance, Is.GreaterThan(0f));
            AssertSortingLayerExists(config.UnitLayer);
            AssertSortingLayerExists(config.OverlayLayer);
        }

        /// <summary>The shipped loot look is set and sane: a color for every rarity, told apart, drawn above the floor.</summary>
        private void AssertLootLook(PresentationConfig config, TilemapRenderer floor)
        {
            Assert.That(config.LootSprite, Is.Not.Null);
            Assert.That(config.LootSize, Is.GreaterThan(0f));
            AssertSortingLayerExists(config.GroundLayer);
            Assert.That(config.GroundLayer, Is.EqualTo(floor.sortingLayerName), "the loot shares the floor's layer");
            Assert.That(config.LootOrder, Is.GreaterThan(floor.sortingOrder), "loot sorts above the floor tilemap");
            Assert.That(config.RarityColors, Is.Not.Empty);
            foreach (ItemRarity rarity in Enum.GetValues(typeof(ItemRarity)))
            {
                Assert.That((int)rarity / 10, Is.LessThan(config.RarityColors.Length), $"a color for {rarity}");
            }

            Assert.That(config.RarityColors, Is.Unique);
            foreach (var color in config.RarityColors)
            {
                Assert.That(color.a, Is.GreaterThan(0f));
            }
        }

        private void AssertSortingLayerExists(string name)
        {
            var names = new List<string>();
            foreach (var layer in SortingLayer.layers)
            {
                names.Add(layer.name);
            }

            Assert.That(names, Has.Member(name), $"sorting layer '{name}'");
        }

        private T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            Assert.Fail(typeof(T).Name + " is missing from " + scene.path);
            return null!;
        }
    }
}
