using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.App;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Tests.Support;
using TMPro;
using Unity.Cinemachine;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
                Assert.That(presentation.MapRoot, Is.Not.Null);
                Assert.That(presentation.ViewRoot, Is.Not.Null);
                Assert.That(presentation.CameraTarget, Is.Not.Null);
                Assert.That(presentation.Camera, Is.Not.Null);
                Assert.That(presentation.Camera.orthographic, Is.True);
                Assert.That(presentation.Grid.cellLayout, Is.EqualTo(GridLayout.CellLayout.Isometric));
                Assert.That(presentation.Grid.cellSize, Is.EqualTo(new Vector3(1f, 0.5f, 1f)));
                // The drawn map's cells are the grid's: its root sits at the grid's origin, unrotated and unscaled.
                Assert.That(presentation.MapRoot.parent, Is.EqualTo(presentation.Grid.transform));
                Assert.That(presentation.MapRoot.localPosition, Is.EqualTo(Vector3.zero));
                Assert.That(presentation.MapRoot.localRotation, Is.EqualTo(Quaternion.identity));
                Assert.That(presentation.MapRoot.localScale, Is.EqualTo(Vector3.one));
                Assert.That(presentation.MapRoot.childCount, Is.EqualTo(0), "no map is painted into the scene: each location brings its own");
                Assert.That(presentation.Grid.GetComponentsInChildren<Tilemap>(true), Is.Empty);

                var scope = new SerializedObject(FindInScene<PitLifetimeScope>(scene));
                Assert.That(scope.FindProperty("_presentationScene").objectReferenceValue, Is.EqualTo(presentation));
                var config = scope.FindProperty("_presentationConfig").objectReferenceValue as PresentationConfig;
                Assert.That(config, Is.Not.Null);
                AssertUnitLook(config!);
                AssertLootLook(config);
                AssertNumberLook(config);
                AssertFollowCamera(presentation, config);
                Assert.That(config.SteerDistance, Is.GreaterThan(0f), "arrow keys walk somewhere");
                var eventSystem = FindInScene<EventSystem>(scene);
                Assert.That(eventSystem.GetComponent<InputSystemUIInputModule>(), Is.Not.Null, "the EventSystem reads the Input System");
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
        public void MainScene_ScopeHasCatalog()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(MainScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(MainScenePath) : EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            try
            {
                var scope = new SerializedObject(FindInScene<PitLifetimeScope>(scene));
                var catalog = scope.FindProperty("_contentCatalog").objectReferenceValue;
                Assert.That(catalog, Is.Not.Null);
                Assert.That(catalog, Is.EqualTo(new ShippedContent().LoadCatalog()), "the one catalog the subscene bakes");
            }
            finally
            {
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
        public void ProjectSettings_RunInBackground()
        {
            // Groups keep fighting while the window is unfocused (design: interface-and-graphics).
            Assert.That(PlayerSettings.runInBackground, Is.True);
        }

        [Test]
        public void ShippedField_EveryFloorCellReachable()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;

            var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
            try
            {
                ref var field = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("field"))];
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
                Assert.That(field.SpawnZones.Length, Is.GreaterThan(0), "the field has spawn zones");
                for (int z = 0; z < field.SpawnZones.Length; z++)
                {
                    ref var zone = ref field.SpawnZones[z];
                    Assert.That(zone.EnemyId, Is.EqualTo(new ContentId("rat")));
                    for (int c = 0; c < zone.Cells.Length; c++)
                    {
                        Assert.That(math.distance((float2)zone.Cells[c] + 0.5f, field.EntryPosition), Is.GreaterThanOrEqualTo(5f), $"zone {z} cell {zone.Cells[c]}");
                    }
                }
            }
            finally
            {
                blob.Dispose();
            }
        }

        /// <summary>The shipped unit and health bar look is set and sane; the exact values are the designer's.</summary>
        private void AssertUnitLook(PresentationConfig config)
        {
            // The fallback look is checked clip by clip in LooksTests.
            Assert.That(config.FallbackLook, Is.Not.Null);
            Assert.That(config.MoveThreshold, Is.GreaterThan(0f));
            Assert.That(config.BarSprite, Is.Not.Null);
            Assert.That(config.HealthBarBack.a, Is.GreaterThan(0f));
            Assert.That(config.HealthBarFill.a, Is.GreaterThan(0f));
            Assert.That(config.HealthBarSize.x, Is.GreaterThan(0f));
            Assert.That(config.HealthBarSize.y, Is.GreaterThan(0f));
            Assert.That(config.HealthBarOffset, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.SnapDistance, Is.GreaterThan(0f));
            Assert.That(config.CorpseSeconds, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.CorpseFadeSeconds, Is.GreaterThan(0f), "a corpse fades out, it doesn't pop");
            AssertSortingLayerExists(config.UnitLayer);
            AssertSortingLayerExists(config.OverlayLayer);
        }

        /// <summary>The shipped loot look is set and sane: a color for every rarity, told apart, drawn above every map's floor.</summary>
        private void AssertLootLook(PresentationConfig config)
        {
            Assert.That(config.LootSprite, Is.Not.Null);
            Assert.That(config.LootSize, Is.GreaterThan(0f));
            AssertSortingLayerExists(config.GroundLayer);
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is LocationAsset { Map: { } map })
                {
                    var floor = map.Ground.GetComponent<TilemapRenderer>();
                    Assert.That(config.GroundLayer, Is.EqualTo(floor.sortingLayerName), $"the loot shares {map.name}'s floor layer");
                    Assert.That(config.LootOrder, Is.GreaterThan(floor.sortingOrder), $"loot sorts above {map.name}'s floor");
                }
            }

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

        /// <summary>
        /// The shipped damage and heal number look: one static SDF font holding the digits and the plus sign, without
        /// fallbacks (none of its own, none in the TextMeshPro settings) and at scale 1; four colors told apart; a crit
        /// bigger; a number that lives a while.
        /// </summary>
        private void AssertNumberLook(PresentationConfig config)
        {
            var font = config.NumberFont;
            Assert.That(font, Is.Not.Null);
            Assert.That(font.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static));
            Assert.That(font.HasCharacters("0123456789+"), Is.True, "every glyph of a number is baked in");
            Assert.That(font.fallbackFontAssetTable, Is.Null.Or.Empty, "no fallback fonts of its own");
            Assert.That(TMP_Settings.fallbackFontAssets, Is.Null.Or.Empty, "no general fallback fonts");
            Assert.That(font.faceInfo.scale, Is.EqualTo(1f));
            var colors = new[] { config.EnemyHitColor, config.EnemyCritColor, config.CharacterHitColor, config.HealColor };
            Assert.That(colors, Is.Unique);
            foreach (var color in colors)
            {
                Assert.That(color.a, Is.GreaterThan(0f));
            }

            Assert.That(config.NumberSize, Is.GreaterThan(0f));
            Assert.That(config.NumberStartHeight, Is.GreaterThan(0f), "a number starts above its unit's feet");
            Assert.That(config.CritNumberScale, Is.GreaterThan(1f), "a crit is bigger");
            Assert.That(config.NumberRise, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.NumberSeconds, Is.GreaterThan(0f));
        }

        /// <summary>
        /// The main camera is driven by Cinemachine: a brain on it that applies lens mode overrides (orthographic by
        /// default), an orthographic follow camera on the camera target at the shipped default zoom, which lies in a sane
        /// zoom range, and a pan speed that moves the camera.
        /// </summary>
        private void AssertFollowCamera(PresentationScene presentation, PresentationConfig config)
        {
            var brain = presentation.Camera.GetComponent<CinemachineBrain>();
            Assert.That(brain, Is.Not.Null, "a CinemachineBrain on the main camera");
            Assert.That(brain.LensModeOverride.Enabled, Is.True, "the brain lets the follow camera's lens mode override the camera");
            Assert.That(brain.LensModeOverride.DefaultMode, Is.EqualTo(LensSettings.OverrideModes.Orthographic));
            var follow = presentation.FollowCamera;
            Assert.That(follow, Is.Not.Null);
            Assert.That(follow.Follow, Is.EqualTo(presentation.CameraTarget));
            Assert.That(follow.GetComponent<CinemachinePositionComposer>(), Is.Not.Null, "a position composer");
            Assert.That(follow.Lens.ModeOverride, Is.EqualTo(LensSettings.OverrideModes.Orthographic));
            Assert.That(follow.Lens.OrthographicSize, Is.EqualTo(config.DefaultZoom));
            Assert.That(Vector3.Angle(follow.transform.forward, Vector3.forward), Is.LessThan(0.01f), "looks along +z, unrotated, as the 2D views expect");
            Assert.That(config.MinZoom, Is.GreaterThan(0f));
            Assert.That(config.MinZoom, Is.LessThanOrEqualTo(config.DefaultZoom));
            Assert.That(config.DefaultZoom, Is.LessThanOrEqualTo(config.MaxZoom));
            Assert.That(config.ZoomStep, Is.GreaterThan(0f));
            Assert.That(config.PanSpeed, Is.GreaterThan(0f));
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
