using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.Tests.UI;
using Pit.UI;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace Pit.Tests.Presentation
{
    public sealed class MainSceneTests
    {
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string RendererPath = "Assets/Settings/Renderer2D.asset";
        private const string ArtFolder = "Assets/_Pit/Art/Placeholders/";
        // The stress case of the numbers' speed test (HitNumbers_150Active).
        private const int MostNumbersAtOnce = 150;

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
                var config = (scope.FindProperty("_presentationConfig").objectReferenceValue as PresentationConfig)!;
                Assert.That(config, Is.Not.Null);
                AssertUnitLook(config);
                AssertLootLook(config);
                AssertNumberLook(config);
                AssertReactionLook(config);
                AssertHitEffectLook(config);
                AssertFollowCamera(presentation, config);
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
        public void UiCanvas_OverlayPixelPerfect_ConstantPixelSize()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(MainScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(MainScenePath) : EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            try
            {
                var scope = new SerializedObject(FindInScene<PitLifetimeScope>(scene));
                var canvas = scope.FindProperty("_uiCanvas").objectReferenceValue as Canvas;
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas, Is.EqualTo(FindInScene<Canvas>(scene)), "the scene's one canvas");
                Assert.That(canvas!.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                Assert.That(canvas.pixelPerfect, Is.True);
                Assert.That(canvas.sortingOrder, Is.GreaterThan(FieldCurtain.Order), "a fade darkens the field, never the interface");
                var scaler = canvas.GetComponent<CanvasScaler>();
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ConstantPixelSize));
                Assert.That(scaler.referencePixelsPerUnit, Is.EqualTo(UiArtImportTests.PixelsPerUnit), "a UI sprite is drawn at its own pixel size");
                AssertUiConfig(scope.FindProperty("_uiConfig").objectReferenceValue as UiConfig);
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
        public void UiCanvas_RaycastWiring()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(MainScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(MainScenePath) : EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            try
            {
                var raycaster = FindInScene<Canvas>(scene).GetComponent<GraphicRaycaster>();
                Assert.That(raycaster, Is.Not.Null, "the canvas takes clicks");
                Assert.That(raycaster.enabled, Is.True);
                var module = FindInScene<EventSystem>(scene).GetComponent<InputSystemUIInputModule>();
                Assert.That(module, Is.Not.Null, "the Input System drives it");
                Assert.That(module.enabled, Is.True);
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>
        /// No UI control takes keyboard focus: Space and Enter are the game's and must never press a button. The bar's
        /// slots made at run time copy its one.
        /// </summary>
        [Test]
        public void UiPrefabs_SelectablesHaveNoNavigation()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(MainScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(MainScenePath) : EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            try
            {
                var scope = new SerializedObject(FindInScene<PitLifetimeScope>(scene));
                var config = scope.FindProperty("_uiConfig").objectReferenceValue as UiConfig;
                Assert.That(config, Is.Not.Null);
                var selectables = new List<Selectable>(FindInScene<Canvas>(scene).GetComponentsInChildren<Selectable>(true));
                foreach (var window in config!.WindowPrefabs)
                {
                    selectables.AddRange(window.Prefab.GetComponentsInChildren<Selectable>(true));
                }

                selectables.AddRange(config.BottomBarPrefab.GetComponentsInChildren<Selectable>(true));
                Assert.That(selectables, Is.Not.Empty);
                foreach (var selectable in selectables)
                {
                    Assert.That(selectable.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None), selectable.name);
                }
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

        /// <summary>The shipped UI values are set and sane; the exact values are the designer's.</summary>
        private void AssertUiConfig(UiConfig? config)
        {
            Assert.That(config, Is.Not.Null);
            Assert.That(config!.ReferenceHeight, Is.GreaterThan(0));
            Assert.That(config.RejectionSeconds, Is.GreaterThan(0f));
            Assert.That(config.LoopLapSeconds, Is.GreaterThan(0f));
            Assert.That(config.SlotsPerPage, Is.GreaterThan(0));
            Assert.That(config.RarityColors, Has.Length.EqualTo(Enum.GetValues(typeof(ItemRarity)).Length), "one color per rarity");
            var colors = new List<Color>(config.RarityColors)
            {
                config.SkillRoleColors.Attack, config.SkillRoleColors.Buff, config.SkillRoleColors.Support, config.SkillRoleColors.Passive,
                config.TextColor, config.DigitColor, config.HotkeyColor, config.DisabledTextColor, config.EmptySlotColor, config.TextShadowColor,
            };
            Assert.That(colors, Is.Unique);
            Assert.That(colors, Has.All.Matches<Color>(color => color.a == 1f), "opaque");
            Assert.That(config.CooldownColor.a, Is.GreaterThan(0f).And.LessThan(1f), "the icon shows through its cooldown");
            Assert.That(config.DimColor.a, Is.GreaterThan(0f).And.LessThan(1f), "and through its dimming");
            Assert.That(config.DimmedSlotColor.a, Is.GreaterThan(0f).And.LessThan(config.DimColor.a), "a dimmed slot's grey icon shows through, lighter");
            Assert.That(config.DimmedIconMaterial, Is.Not.Null);
            Assert.That(config.DimmedIconMaterial.shader.name, Is.EqualTo("Pit/UI/GreyIcon"));
            Assert.That(config.TooltipTextWidth, Is.GreaterThan(0f));
            Assert.That(config.BottomBarPrefab, Is.Not.Null);
            Assert.That(config.TooltipPrefab, Is.Not.Null);
        }

        /// <summary>The shipped unit and health bar look is set and sane; the exact values are the designer's.</summary>
        private void AssertUnitLook(PresentationConfig config)
        {
            // The fallback look is checked clip by clip in LooksTests.
            Assert.That(config.FallbackLook, Is.Not.Null);
            Assert.That(config.MoveThreshold, Is.GreaterThan(0f));
            AssertManifestSprite(config.HealthBarFrame);
            AssertManifestSprite(config.HealthBarFill);
            var frame = config.HealthBarFrame.rect.size;
            Assert.That(frame - config.HealthBarFill.rect.size, Is.EqualTo(new Vector2(2f, 2f)), "the fill sits a pixel inside the frame");
            Assert.That(config.HealthBarSize * config.HealthBarFrame.pixelsPerUnit, Is.EqualTo(frame), "drawn at the art's own size, its pixels whole");
            Assert.That(config.HealthBarOffset, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.MarkOffset, Is.GreaterThan(0f), "an effect's sign stands clear of the bar");
            Assert.That(config.MarkOrder, Is.GreaterThan(0), "and over the bars, in an order of its own");
            Assert.That(config.PassageMarkSprite, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Sprite>(PresentationRig.PassageMarkPath)));
            Assert.That(config.PassageMarkOrder, Is.LessThan(config.HitEffectOrder).And.LessThan(0), "below the hits and the health bars");
            Assert.That(config.SnapDistance, Is.GreaterThan(0f));
            Assert.That(config.HitHoldSeconds, Is.GreaterThan(0f), "a hit past its clip's last blow holds the hit frame before it winds up again");
            Assert.That(config.ReadySeconds, Is.GreaterThan(SecondsBetweenShots()), "an archer stands ready between its shots");
            Assert.That(config.CorpseSeconds, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.CorpseFadeSeconds, Is.GreaterThan(0f), "a corpse fades out, it doesn't pop");
            Assert.That(config.ProjectileHeight, Is.GreaterThan(0f), "an arrow flies above the ground");
            Assert.That(config.PropFadeAlpha, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), "a prop over a unit fades, never out of sight");
            Assert.That(config.PropFadeSeconds, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.PropFadeVisibleShare, Is.GreaterThan(0f).And.LessThan(1f), "a unit under many props is seen, and so are they");
            Assert.That(config.PropFadeAlpha, Is.LessThanOrEqualTo(1f - config.PropFadeVisibleShare), "a lone prop fades to PropFadeAlpha, not as the share says");
            Assert.That(config.PropFadeMinAlpha, Is.GreaterThan(0f).And.LessThan(config.PropFadeAlpha), "nor does one of many");
            Assert.That(config.PropFadeScreenMargin, Is.GreaterThan(0f), "props are faded before the unit comes into view");
            Assert.That(config.RoadGapDepth, Is.GreaterThan(0), "trees are taller than a cell");
            Assert.That(config.RoadGapAside, Is.GreaterThan(0));
            Assert.That(config.RoadGapOnMap, Is.GreaterThan(0));
            AssertSortingLayerExists(config.UnitLayer);
            AssertSortingLayerExists(config.OverlayLayer);
        }

        private float SecondsBetweenShots()
        {
            using var subscene = new SimulationSubscene();
            var shot = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(skill => skill.name == "bow_shot");
            return (float)shot.CooldownTicks / subscene.Find<SimConfigAuthoring>().TicksPerSecond;
        }

        /// <summary>The shipped loot look is set and sane: drawn above every map's floor and its blends, its names dark-plated between the health bars and the damage numbers.</summary>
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
                    // In play each blend tile of the floor draws on its own tilemap, one order above the floor and the one before.
                    var blendTiles = new HashSet<MapTile>();
                    foreach (var cell in map.Ground.cellBounds.allPositionsWithin)
                    {
                        if (map.Ground.GetTile(cell) is MapTile { Blend: { Length: > 0 } } tile)
                        {
                            blendTiles.Add(tile);
                        }
                    }

                    Assert.That(config.LootOrder, Is.GreaterThan(floor.sortingOrder + blendTiles.Count), $"loot sorts above {map.name}'s floor and its blends");
                }
            }

            Assert.That(config.LootLabelMax, Is.GreaterThan(0));
            Assert.That(config.LootLabelSize, Is.GreaterThan(0f));
            Assert.That(config.LootLabelOffset, Is.GreaterThan(config.LootSize * 0.5f), "a name stands clear of its icon");
            Assert.That(config.LootLabelPadding, Is.EqualTo(Vector2Int.Max(config.LootLabelPadding, Vector2Int.one)), "a margin on every side");
            Assert.That(config.LootLabelSpacing, Is.GreaterThan(0), "stacked names stay apart");
            Assert.That(config.LootLabelOrder, Is.GreaterThan(config.MarkOrder), "above the effects' signs, which are above the health bars");
            Assert.That(config.LootLabelOrder + 1, Is.LessThan(config.NumberOrder), "plates and names below the damage numbers");
            var names = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
            Assert.That(config.LootLabelPlateColor.a, Is.GreaterThan(0.5f));
            foreach (ItemRarity rarity in Enum.GetValues(typeof(ItemRarity)))
            {
                Assert.That(config.LootLabelPlateColor.grayscale, Is.LessThan(names.NameColorOf(rarity).grayscale * 0.5f), $"{rarity} reads on the plate");
            }
        }

        /// <summary>The old key loads through FormerlySerializedAs, but the shipped asset is written with the field's own name.</summary>
        [Test]
        public void ShippedConfig_WrittenWithTheFieldFontKey()
        {
            var lines = File.ReadAllLines(ShippedPresentation.ConfigPath);
            Assert.That(lines, Has.Some.StartsWith("  FieldFont: "));
            Assert.That(lines, Has.None.StartsWith("  NumberFont: "));
        }

        /// <summary>
        /// The shipped damage and heal number look: the UI's static pixel font holding the digits and the plus sign, without
        /// fallbacks (none of its own, none in the TextMeshPro settings) and at scale 1; six colors told apart; a crit
        /// bigger; a number that lives a while, at first undimmed.
        /// </summary>
        private void AssertNumberLook(PresentationConfig config)
        {
            var font = config.FieldFont;
            Assert.That(font, Is.Not.Null);
            Assert.That(font, Is.SameAs(AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath).Font), "the interface's pixel font");
            Assert.That(font.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static));
            Assert.That(font.HasCharacters("0123456789+Block "), Is.True, "every glyph of a number is baked in");
            Assert.That(font.fallbackFontAssetTable, Is.Null.Or.Empty, "no fallback fonts of its own");
            Assert.That(TMP_Settings.fallbackFontAssets, Is.Null.Or.Empty, "no general fallback fonts");
            Assert.That(font.faceInfo.scale, Is.EqualTo(1f));
            var colors = new[] { config.EnemyHitColor, config.EnemyCritColor, config.CharacterHitColor, config.HealColor, config.ManaColor, config.BlockColor };
            Assert.That(colors, Is.Unique);
            foreach (var color in colors)
            {
                Assert.That(color.a, Is.GreaterThan(0f));
            }

            Assert.That(config.NumberShader, Is.SameAs(AssetDatabase.LoadAssetAtPath<Shader>(PresentationRig.NumberShaderPath)));
            Assert.That(ShaderUtil.ShaderHasError(config.NumberShader), Is.False);
            Assert.That(config.NumberOutlineWidth, Is.GreaterThan(0f).And.LessThan(0.5f), "thin: two digits' outlines don't overlap where a font pixel is more than one screen pixel");
            Assert.That(config.NumberOutlineColor.a, Is.GreaterThan(0.5f));
            foreach (var color in colors)
            {
                Assert.That(config.NumberOutlineColor.grayscale, Is.LessThan(color.grayscale * 0.5f), "darker than every number");
            }

            Assert.That(config.NumberOrder, Is.GreaterThan(0), "above the health bars");
            Assert.That(config.NumberSize, Is.GreaterThan(0f));
            float taken = -config.NumberWordSpacing * config.FieldFont.faceInfo.pointSize / 100f;
            Assert.That(taken, Is.EqualTo(Mathf.Round(taken)).Within(1e-3f), "whole font pixels between a blocked hit's word and its number");
            Assert.That(taken, Is.InRange(0f, 5f), "of the six a space leaves empty one stays");
            Assert.That(config.NumberStartHeight, Is.GreaterThan(0f), "a number starts above its unit's feet");
            Assert.That(config.ManaNumberStartHeight, Is.GreaterThan(0f), "a mana number too");
            Assert.That(Mathf.Abs(config.NumberStartHeight - config.ManaNumberStartHeight), Is.GreaterThanOrEqualTo(config.NumberSize), "health and mana regained in one tick are both read");
            Assert.That(config.BlockNumberStartHeight - config.NumberStartHeight, Is.GreaterThanOrEqualTo(config.NumberSize), "a blocked hit's word above a plain number");
            Assert.That(config.ManaColor.b, Is.GreaterThan(config.ManaColor.r).And.GreaterThan(config.ManaColor.g), "blue");
            Assert.That(config.CritNumberScale, Is.GreaterThan(1f), "a crit is bigger");
            Assert.That(config.NumberRise, Is.GreaterThanOrEqualTo(0f));
            Assert.That(config.NumberSeconds, Is.GreaterThan(0f));
            Assert.That(config.NumberHoldShare, Is.GreaterThan(0f).And.LessThan(1f), "a number is undimmed for a while, then fades");
            Assert.That(config.HitNumberPrewarm, Is.GreaterThanOrEqualTo(MostNumbersAtOnce), "enough for the stress case");
        }

        /// <summary>The shipped flash and recoil of one who is hit: short, dying away, each kind in a color of its own.</summary>
        private void AssertReactionLook(PresentationConfig config)
        {
            Assert.That(config.FlashShader, Is.SameAs(AssetDatabase.LoadAssetAtPath<Shader>(PresentationRig.FlashShaderPath)));
            Assert.That(ShaderUtil.ShaderHasError(config.FlashShader), Is.False);
            foreach (var steps in new[] { config.EnemyFlashSteps, config.CharacterFlashSteps, config.HealFlashSteps })
            {
                Assert.That(steps, Is.Not.Empty);
                Assert.That(steps, Has.Length.EqualTo(config.EnemyFlashSteps.Length), "every flash is as long");
                Assert.That(steps, Is.Ordered.Descending);
                Assert.That(steps, Has.All.GreaterThan(0f).And.All.LessThanOrEqualTo(1f));
            }

            Assert.That(config.EnemyFlashSteps[0], Is.GreaterThan(0.8f), "an enemy is a white shape for a moment");
            Assert.That(config.CharacterFlashSteps[0], Is.LessThanOrEqualTo(0.5f), "a character's face and armor stay readable");
            Assert.That(config.HealFlashSteps[0], Is.LessThanOrEqualTo(0.5f), "so do a healed one's");
            Assert.That(config.FlashStepSeconds, Is.GreaterThan(0f));
            Assert.That(config.EnemyFlashColor, Is.EqualTo(Color.white));
            Assert.That(config.CharacterFlashColor.r, Is.GreaterThan(config.CharacterFlashColor.g).And.GreaterThan(config.CharacterFlashColor.b), "red");
            Assert.That(config.HealFlashColor.g, Is.GreaterThan(config.HealFlashColor.r).And.GreaterThan(config.HealFlashColor.b), "green");
            Assert.That(config.RecoilSeconds, Is.GreaterThan(0f));
            Assert.That(config.RecoilDistance, Is.GreaterThan(0f).And.LessThan(0.5f), "a few pixels");
            Assert.That(config.CritRecoilScale, Is.GreaterThan(1f), "a crit's is longer");
        }

        /// <summary>The shipped hit effects' place and limits (HitArtImportTests has their clips).</summary>
        private void AssertHitEffectLook(PresentationConfig config)
        {
            Assert.That(config.HitEffectOrder + 2, Is.LessThan(0), "the stars, the topmost, too are below the health bars");
            Assert.That(config.HitHeightShare, Is.GreaterThan(0f).And.LessThan(1f), "on the body");
            Assert.That(config.HitDebrisMax, Is.GreaterThan(0).And.LessThan(config.HitEffectMax), "the trails and stars are the last to go missing");
            Assert.That(config.HitEffectPrewarm, Is.GreaterThanOrEqualTo(config.HitEffectMax), "an effect takes at least one, an area one for each part");
            Assert.That(config.ChargeClipSpeed, Is.GreaterThan(1f), "a charge runs faster than a walk");
            Assert.That(config.SplashStride, Is.GreaterThan(0f).And.LessThan(config.SnapDistance), "a longer way in one frame is a jump");
            Assert.That(config.SplashMax, Is.GreaterThan(0));
            Assert.That(config.WadeReturnSeconds, Is.GreaterThan(0f), "or the ring flickers along a far shore");
        }

        /// <summary>
        /// The recorded states are of the two shaders the first hits bring, and of the graphics the game is built for. That they
        /// are the ones it draws with shows only in a player (docs/architecture/presentation-units-and-world.md).
        /// </summary>
        [Test]
        public void HitPipelines_AreOfTheNumbersAndTheFlash()
        {
            var config = new ShippedPresentation().LoadConfig();
            Assert.That(config.HitPipelines, Is.SameAs(AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>(PresentationRig.HitPipelinesPath)));
            var variants = new List<GraphicsStateCollection.ShaderVariant>();
            config.HitPipelines.GetVariants(variants);
            Assert.That(variants.Select(variant => variant.shader), Is.EquivalentTo(new[] { config.NumberShader, config.FlashShader }));
            Assert.That(config.HitPipelines.totalGraphicsStateCount, Is.EqualTo(2));
            Assert.That(config.HitPipelines.graphicsDeviceType, Is.EqualTo(GraphicsDeviceType.Direct3D12));
        }

        /// <summary>
        /// What lies on the ground layer over a map's floor and its blends, the lowest first: the darkness covers the
        /// tufts, and a hall's walls hide no path, an item on a path or in an aimed skill's shape stays seen, and a unit's shadow
        /// falls on all of it. What gets an order on this layer goes into this list.
        /// </summary>
        [Test]
        public void GroundLayerOrders_InSequence_NoneShared()
        {
            var config = new ShippedPresentation().LoadConfig();
            var orders = new (string Name, int Order)[]
            {
                ("tufts", config.TuftOrder),
                ("waters", config.WaterOrder),
                ("what lies flat on the water", config.FlatOrder),
                ("darkness past the map", config.EdgeShadeOrder),
                ("a hall's walls", config.EdgeWallsOrder),
                ("paths", config.PathOrder),
                ("the aimed skill's shape, a landed area on the ground and the trails of charges and pushes", config.AimOrder),
                ("loot", config.LootOrder),
                ("shadows", config.ShadowOrder),
            };
            for (int i = 1; i < orders.Length; i++)
            {
                Assert.That(orders[i].Order, Is.GreaterThan(orders[i - 1].Order), $"{orders[i].Name} above {orders[i - 1].Name}");
            }
        }

        /// <summary>The path line and its goal ring sort on the ground layer above every shipped map's floor and its blends, as the loot does.</summary>
        [Test]
        public void PathOrder_AboveBlends()
        {
            var config = new ShippedPresentation().LoadConfig();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is LocationAsset { Map: { } map })
                {
                    var floor = map.Ground.GetComponent<TilemapRenderer>();
                    var blendTiles = new HashSet<MapTile>();
                    foreach (var cell in map.Ground.cellBounds.allPositionsWithin)
                    {
                        if (map.Ground.GetTile(cell) is MapTile { Blend: { Length: > 0 } } tile)
                        {
                            blendTiles.Add(tile);
                        }
                    }

                    Assert.That(config.PathOrder, Is.GreaterThan(floor.sortingOrder + blendTiles.Count), $"paths sort above {map.name}'s floor and its blends");
                }
            }
        }

        /// <summary>The shipped look of the aimed skill's shape: seen, its inside clearer than its edge, red when blocked, its lines thin.</summary>
        [Test]
        public void AimLook_FilledIn()
        {
            var config = new ShippedPresentation().LoadConfig();
            Assert.That(config.AimFillColor.a, Is.GreaterThan(0f).And.LessThan(config.AimEdgeColor.a), "the ground shows through");
            Assert.That(config.AimRangeColor.a, Is.GreaterThan(0f));
            Assert.That(config.AimBlockedColor.a, Is.GreaterThan(0f));
            Assert.That(config.AimBlockedColor.r, Is.GreaterThan(config.AimBlockedColor.g * 2f).And.GreaterThan(config.AimBlockedColor.b * 2f), "red");
            Assert.That(config.AimEdgeWidth, Is.GreaterThan(0f).And.LessThan(0.25f));
            Assert.That(config.AimRangeWidth, Is.GreaterThan(0f).And.LessThanOrEqualTo(config.AimEdgeWidth), "the thinnest line");
            // A tile across the screen is 1 by 0.5 units: a line that runs flat is its ground width times sqrt(2) / 4.
            float pixelsPerUnit = 1080f / (2f * config.MaxZoom);
            Assert.That(config.AimRangeWidth * Mathf.Sqrt(2f) / 4f * pixelsPerUnit, Is.GreaterThanOrEqualTo(1f), "never less than a pixel at 1080p");
            Assert.That(config.AimSegments, Is.GreaterThanOrEqualTo(32), "round");
            Assert.That(config.AimClickGuard, Is.InRange(0.2f, 0.4f), "as long as a double click, too short to be in the way");
        }

        /// <summary>What lies on the ground has the shader the tall grass leaves out, which needs a depth buffer.</summary>
        [Test]
        public void MarkMaterial_CutsTheTallGrass()
        {
            var config = new ShippedPresentation().LoadConfig();
            Assert.That(config.MarkMaterial, Is.Not.Null);
            Assert.That(config.MarkMaterial.shader.name, Is.EqualTo(PresentationRig.MarkShader));
            Assert.That(config.MarkLineMaterial, Is.Not.Null.And.Not.SameAs(config.MarkMaterial), "a mesh would get the texture of the sprite before it");
            Assert.That(config.MarkLineMaterial.shader.name, Is.EqualTo(PresentationRig.MarkShader));
            Assert.That(config.AimFillMaterial, Is.Not.Null);
            Assert.That(config.AimFillMaterial.shader.name, Is.EqualTo(PresentationRig.UnlitShader), "the ground an aimed skill would hit cuts nothing");
            Assert.That(config.GroundAreaMaterial, Is.Not.Null);
            Assert.That(config.GroundAreaMaterial.shader.name, Is.EqualTo(PresentationRig.GroundAreaShader));
            Assert.That(config.GroundAreaMaterial.GetFloat("_Cut"), Is.GreaterThan(0.22f).And.LessThan(0.38f), "between the alphas of the taunt wave's inner band and of its edge in the last frame");
            var renderer = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/Renderer2D.asset");
            using var asset = new SerializedObject(renderer);
            Assert.That(asset.FindProperty("m_UseDepthStencilBuffer").boolValue, Is.True, "Depth/Stencil Buffer");
        }

        /// <summary>The shipped look and times of an NPC's remark over its head.</summary>
        [Test]
        public void RemarkLook_FilledIn()
        {
            var config = new ShippedPresentation().LoadConfig();
            Assert.That(config.RemarkOrder, Is.GreaterThan(config.NumberOrder), "over the damage numbers");
            Assert.That(config.RemarkOffset, Is.GreaterThan(0f).And.LessThan(0.5f));
            Assert.That(config.RemarkMargin, Is.GreaterThan(0), "clear of the screen's edge");
            Assert.That(config.RemarkWidth, Is.GreaterThan(0), "a long one is broken");
        }

        /// <summary>The shipped outline of the body a click would raise: yellow and thin, its name just over the body.</summary>
        [Test]
        public void RaiseLook_FilledIn()
        {
            var config = new ShippedPresentation().LoadConfig();
            var outline = config.TargetOutlineColor;
            Assert.That(Mathf.Min(outline.r, outline.g), Is.GreaterThan(0.7f).And.GreaterThan(outline.b * 2f), "yellow");
            Assert.That(config.TargetOutlineWidth, Is.EqualTo(0.5f), "half an art pixel of the map");
            Assert.That(config.RaiseNameOffset, Is.GreaterThan(0f).And.LessThan(0.5f));
            Assert.That(config.RaiseNameOrder, Is.GreaterThan(config.LootLabelOrder + 1), "above the loot's plates and names");
            Assert.That(config.RaiseNameOrder + 1, Is.LessThan(config.NumberOrder), "plate and name below the damage numbers");
        }

        /// <summary>
        /// The shipped path look is the art manifest's pathLine (art px at 64 per unit), and its goal ring is the manifest's
        /// path_goal, imported as a map sprite: 64 pixels per unit, point filter, no compression, no mipmaps, its pivot on the
        /// ring's center.
        /// </summary>
        [Test]
        public void PathLook_MatchesManifestPathLine_GoalSpriteImported()
        {
            const float artPixel = 1f / 64f;
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"));
            var line = manifest["pathLine"]!;
            var config = new ShippedPresentation().LoadConfig();
            Assert.That(config.PathDashLength, Is.EqualTo((float)line["dash"]! * artPixel).Within(1e-6f), "dash");
            Assert.That(config.PathGapLength, Is.EqualTo((float)line["gap"]! * artPixel).Within(1e-6f), "gap");
            Assert.That(config.PathThickness, Is.EqualTo((float)line["thickness"]! * artPixel).Within(1e-6f), "thickness");
            Assert.That(config.PathShadowOffset, Is.EqualTo((float)line["shadowOffset"]! * artPixel).Within(1e-6f), "shadow offset");
            Assert.That(config.PathFeetClear, Is.EqualTo((float)line["skipUnderFeet"]! * artPixel).Within(1e-6f), "feet clear");
            Assert.That(config.PathGoalClear, Is.EqualTo((float)line["goalClear"]! * artPixel).Within(1e-6f), "goal clear");
            Assert.That((Color32)config.PathColor, Is.EqualTo(ManifestColor(line["color"]!)), "color");
            Assert.That((Color32)config.PathSelectedColor, Is.EqualTo(ManifestColor(line["selectedColor"]!)), "selected color");
            Assert.That((Color32)config.PathShadowColor, Is.EqualTo(ManifestColor(line["shadowColor"]!)), "shadow color");

            var goal = manifest["mapSprites"]!["path_goal"]!;
            string goalPath = "Assets/_Pit/Art/" + (string)goal["file"]!;
            Assert.That(goalPath, Is.EqualTo(PresentationRig.PathGoalPath));
            Assert.That(config.PathGoalSprite, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Sprite>(goalPath)), "the manifest's ring");
            var importer = (TextureImporter)AssetImporter.GetAtPath(goalPath);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo((float)goal["pixelsPerUnit"]!));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            Assert.That(importer.mipmapEnabled, Is.False);
            var pivot = goal["pivot"]!;
            Assert.That(importer.spritePivot, Is.EqualTo(new Vector2((float)pivot[0]!, (float)pivot[1]!)));
            var size = goal["size"]!;
            Assert.That(config.PathGoalSprite.rect.size, Is.EqualTo(new Vector2((float)size[0]!, (float)size[1]!)));
        }

        /// <summary>
        /// The shipped shadow's sprite is the art manifest's, imported as a map sprite: 64 pixels per unit, point filter, no
        /// compression, no mipmaps, its pivot where the manifest has it.
        /// </summary>
        [Test]
        public void ShadowLook_SpriteImported()
        {
            var config = new ShippedPresentation().LoadConfig();
            AssertManifestSprite(config.ShadowSprite);
            Assert.That(config.ShadowSprite, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Placeholders/unit_shadow.png")), "the manifest's shadow");
        }

        /// <summary>What lies past a map fades into the color of the empty scene: pure black (Yura, 2026-12-22), so nothing shows against it.</summary>
        [Test]
        public void CameraBackground_IsTheEdgeDarkness()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(MainScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(MainScenePath) : EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            try
            {
                var config = new ShippedPresentation().LoadConfig();
                Assert.That(config.EdgeDarkness, Is.EqualTo(Color.black));
                var background = FindInScene<PresentationScene>(scene).Camera.backgroundColor;
                Assert.That(new Color(background.r, background.g, background.b), Is.EqualTo(config.EdgeDarkness));
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>The shipped fade only darkens on the way out, from the picture as it is to the darkness alone.</summary>
        [Test]
        public void EdgeFade_FromNothingToDarkness()
        {
            var config = new ShippedPresentation().LoadConfig();
            float last = config.EdgeFade.Evaluate(0f);
            Assert.That(last, Is.EqualTo(0f).Within(1e-4f));
            for (int i = 1; i <= 32; i++)
            {
                float fade = config.EdgeFade.Evaluate(i / 32f);
                Assert.That(fade, Is.GreaterThanOrEqualTo(last - 1e-4f), $"at {i} of 32");
                last = fade;
            }

            Assert.That(last, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(config.EdgeShadeMaterial, Is.Not.Null);
            Assert.That(config.EdgeShadeMaterial.shader.name, Is.EqualTo(PresentationRig.UnlitShader), "unlit, blended by alpha, in the mesh's own colors");
            Assert.That(config.EdgeShadeMaterial.color, Is.EqualTo(Color.white), "and nothing but those");
        }

        /// <summary>The shipped wind's material: Pit's shader compiles, and instancing, which drew atlas tiles with other tiles' sprites, is off.</summary>
        [Test]
        public void PlantMaterial_DrawnByThePlantShader()
        {
            var config = new ShippedPresentation().LoadConfig();

            Assert.That(config.PlantMaterial, Is.SameAs(AssetDatabase.LoadAssetAtPath<Material>(PresentationRig.PlantMaterialPath)));
            Assert.That(config.PlantMaterial.shader.name, Is.EqualTo("Pit/Plant"));
            Assert.That(ShaderUtil.ShaderHasError(config.PlantMaterial.shader), Is.False);
            Assert.That(config.PlantMaterial.enableInstancing, Is.False);
        }

        /// <summary>The shipped wind blows and is sane; the exact values are the designer's.</summary>
        [Test]
        public void Wind_ShippedValuesAreSane()
        {
            var config = new ShippedPresentation().LoadConfig();

            Assert.That(config.LightWindStrength, Is.GreaterThan(0f));
            Assert.That(config.StrongWindStrength, Is.GreaterThan(config.LightWindStrength).And.LessThanOrEqualTo(1f), "the sway masks are drawn for 1 at most");
            Assert.That(config.LightGustSpeed, Is.GreaterThan(0f));
            Assert.That(config.StrongGustSpeed, Is.GreaterThan(config.LightGustSpeed));
            Assert.That(config.ChangingWindEase, Is.GreaterThan(0f).And.LessThan(config.ChosenWindEase), "by itself it takes its time");
            Assert.That(config.LightSpellSecondsMax, Is.GreaterThanOrEqualTo(config.LightSpellSecondsMin));
            Assert.That(config.StrongSpellSecondsMax, Is.GreaterThanOrEqualTo(config.StrongSpellSecondsMin));
            Assert.That(config.LightSpellSecondsMin, Is.GreaterThan(config.StrongSpellSecondsMax), "light most of the time");
            Assert.That(config.StrongSpellSecondsMin * config.ChangingWindEase, Is.GreaterThan(config.StrongWindStrength - config.LightWindStrength), "a strong spell reaches its full strength");
            Assert.That(config.GustSize.x, Is.GreaterThan(0f), "the shader divides by it");
            Assert.That(config.GustSize.y, Is.GreaterThan(0f), "the shader divides by it");
            Assert.That(config.MaxWindStep, Is.GreaterThan(1f / 30f).And.LessThan(1f), "an ordinary frame moves the wind by its whole length");
        }

        /// <summary>
        /// On every shipped edge the darkness is whole a cell and a half before the depth, and the last row before that all but
        /// dark, so the ground ends in no line; the trees of the row before still show, so the strip isn't cut.
        /// </summary>
        [Test]
        public void EdgeFade_WholeBeforeTheDepth()
        {
            var config = new ShippedPresentation().LoadConfig();
            int edges = 0;
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is not LocationAsset location)
                {
                    continue;
                }

                foreach (var edge in new[] { location.Edges.TopLeft, location.Edges.TopRight, location.Edges.BottomRight, location.Edges.BottomLeft })
                {
                    if (edge == null || edge.Depth <= 1)
                    {
                        continue;
                    }

                    edges++;
                    for (float distance = edge.Depth - 1.5f; distance <= edge.Depth; distance += 0.5f)
                    {
                        // Exactly: MapSurroundings leaves the props out at 1.
                        Assert.That(config.EdgeFade.Evaluate(distance / edge.Depth), Is.EqualTo(1f), $"{location.name}, {distance} past the outline");
                    }

                    Assert.That(config.EdgeFade.Evaluate((edge.Depth - 2.5f) / edge.Depth), Is.InRange(0.98f, 0.995f), $"{location.name}: the last row that shows");
                    Assert.That(config.EdgeFade.Evaluate((edge.Depth - 3.5f) / edge.Depth), Is.LessThan(0.95f), $"{location.name}: the row before");
                }
            }

            Assert.That(edges, Is.GreaterThan(0));
        }

        /// <summary>Every picture of the map edges' art, those a later task draws with too.</summary>
        [Test]
        public void MapEdgeArt_ImportedAsItsManifest()
        {
            foreach (var entry in JObject.Parse(File.ReadAllText(ArtFolder + "map_edges.manifest.json")))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + entry.Key + ".png");
                Assert.That(sprite, Is.Not.Null, entry.Key);
                AssertManifestSprite(sprite);
            }
        }

        /// <summary>
        /// The health bar's two sprites share one atlas of their own, or no bar would be drawn together with the next one; it
        /// is imported as they are (point filter, no mipmaps, not turned, not tight) and ships.
        /// </summary>
        [Test]
        public void HealthBarSprites_InOneAtlas()
        {
            const string atlasPath = "Assets/_Pit/Art/Placeholders/HealthBarAtlas.spriteatlasv2";
            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            Assert.That(importer, Is.Not.Null, "a Sprite Atlas V2 ships");
            Assert.That(importer!.includeInBuild, Is.True, "packed into players");
            Assert.That(importer.textureSettings.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureSettings.generateMipMaps, Is.False);
            Assert.That(importer.packingSettings.enableRotation, Is.False);
            Assert.That(importer.packingSettings.enableTightPacking, Is.False);
            var config = new ShippedPresentation().LoadConfig();
            // A packed sprite's texture is its atlas's page, here in EditMode too.
            Assert.That(config.HealthBarFrame.packed, Is.True);
            Assert.That(config.HealthBarFrame.texture, Is.SameAs(config.HealthBarFill.texture), "one page");
            var packables = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath).GetPackables();
            Assert.That(packables.Select(AssetDatabase.GetAssetPath), Is.EquivalentTo(new[] { AssetDatabase.GetAssetPath(config.HealthBarFrame), AssetDatabase.GetAssetPath(config.HealthBarFill) }));
        }

        /// <summary>A sprite of the visual pass's art, imported at its manifest's size and pivot, its pixels whole.</summary>
        private void AssertManifestSprite(Sprite sprite)
        {
            Assert.That(sprite, Is.Not.Null);
            // By its file: a packed sprite's texture is its atlas's page.
            string name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(sprite));
            JToken? entry = null;
            foreach (var manifest in new[] { "visual_pass_m1.manifest.json", "map_edges.manifest.json" })
            {
                entry ??= JObject.Parse(File.ReadAllText(ArtFolder + manifest))[name];
            }

            Assert.That(entry, Is.Not.Null, $"{name} in a manifest");
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2((float)entry!["w"]!, (float)entry["h"]!)));
            Assert.That(sprite.pivot, Is.EqualTo(new Vector2((float)entry["pivot_x"]!, (float)entry["pivot_y"]!)));
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(64f));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            Assert.That(importer.mipmapEnabled, Is.False);
        }

        private Color32 ManifestColor(JToken rgba)
        {
            return new Color32((byte)(int)rgba[0]!, (byte)(int)rgba[1]!, (byte)(int)rgba[2]!, (byte)(int)rgba[3]!);
        }

        /// <summary>The shipped fades are short enough not to be in the way, and an ordinary frame moves them by its whole length.</summary>
        [Test]
        public void SwitchFade_ShippedValuesAreSane()
        {
            var config = new ShippedPresentation().LoadConfig();

            foreach (var times in new[] { config.VillageFade, config.LocationFade })
            {
                Assert.That(times.IsCut, Is.False);
                Assert.That(times.OutSeconds + times.InSeconds, Is.LessThan(1f));
            }

            Assert.That(config.MaxFadeStep, Is.GreaterThan(1f / 30f).And.LessThan(0.05f));
        }

        [Test]
        public void Config_InCombatSeconds_Set()
        {
            Assert.That(new ShippedPresentation().LoadConfig().InCombatSeconds, Is.GreaterThan(0f));
        }

        /// <summary>Else the mark goes and comes between two hits of one enemy.</summary>
        [Test]
        public void Config_AttackedSeconds_LongerThanAnyEnemysBasicAttackTakes()
        {
            using var subscene = new SimulationSubscene();
            int ticksPerSecond = subscene.Find<SimConfigAuthoring>().TicksPerSecond;
            var enemies = new ShippedContent().LoadCatalog().Assets.OfType<EnemyAsset>().Where(enemy => !enemy.IsDummy).ToArray();
            Assert.That(enemies, Is.Not.Empty, "precondition");

            float slowest = enemies.Max(enemy => enemy.BasicAttack!.CooldownTicks * 100f / enemy.Stats.AttackSpeed / ticksPerSecond);

            Assert.That(new ShippedPresentation().LoadConfig().AttackedSeconds, Is.GreaterThan(slowest));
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
            var composer = follow.GetComponent<CinemachinePositionComposer>();
            Assert.That(composer, Is.Not.Null, "a position composer");
            Assert.That(composer.CenterOnActivate, Is.True, "a canceled damping centers the target (CameraRig, another location)");
            Assert.That(follow.Lens.ModeOverride, Is.EqualTo(LensSettings.OverrideModes.Orthographic));
            Assert.That(follow.Lens.OrthographicSize, Is.EqualTo(config.DefaultZoom));
            Assert.That(Vector3.Angle(follow.transform.forward, Vector3.forward), Is.LessThan(0.01f), "looks along +z, unrotated, as the 2D views expect");
            Assert.That(config.MinZoom, Is.GreaterThan(0f));
            Assert.That(config.MinZoom, Is.LessThanOrEqualTo(config.DefaultZoom));
            Assert.That(config.DefaultZoom, Is.LessThanOrEqualTo(config.MaxZoom));
            Assert.That(config.ZoomStep, Is.GreaterThan(0f));
            Assert.That(config.PanSpeed, Is.GreaterThan(0f));
            var offset = presentation.CameraOffset;
            Assert.That(offset, Is.Not.Null, "what the crit's shake writes");
            Assert.That(offset.gameObject, Is.EqualTo(follow.gameObject), "on the follow camera");
            Assert.That(offset.enabled, Is.True);
            Assert.That(offset.ApplyAfter, Is.EqualTo(CinemachineCore.Stage.Noise), "after the composer");
            Assert.That(offset.PreserveComposition, Is.False, "it would turn the camera");
            Assert.That(offset.Offset, Is.EqualTo(Vector3.zero), "at rest");
            Assert.That(config.ShakeSeconds, Is.GreaterThan(0f).And.LessThan(0.5f), "a fraction of a second");
            Assert.That(config.ShakePixels, Is.InRange(1f, 2f), "a pixel or two");
            Assert.That(config.ShakeTurns, Is.GreaterThan(0f));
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
