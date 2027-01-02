using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.Roster;
using Pit.UI;
using TMPro;
using Unity.Cinemachine;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The presentation scene built in code (an isometric grid with cell size (1, 0.5, 1) and the map root under it, a
    /// view root, a camera target, an orthographic camera (1280×720 pixels) with a CinemachineBrain and a Cinemachine camera with its offset following the target) and a config with
    /// generated 4×4 sprites, the number font, colors, sizes, the project's sorting layers, a zoom range and the input values,
    /// a complete fallback look of generated frames, and the shipped content catalog with its looks.
    /// </summary>
    public sealed class PresentationRig : IDisposable
    {
        /// <summary>The font of the field's texts, the UI's pixel font, as PresentationConfig.asset uses it.</summary>
        public const string FieldFontPath = "Assets/_Pit/Art/UI/Fonts/ArkPixel10.asset";

        /// <summary>The shader that draws the numbers with their outline.</summary>
        public const string NumberShaderPath = "Assets/_Pit/Presentation/PixelTextOutline.shader";

        /// <summary>The shader that draws a flashing unit.</summary>
        public const string FlashShaderPath = "Assets/_Pit/Presentation/SpriteFlash.shader";

        /// <summary>How the two of them are drawn in the built game.</summary>
        public const string HitPipelinesPath = "Assets/_Pit/Presentation/HitPipelines.graphicsstate";

        /// <summary>The material the maps' plants are drawn with.</summary>
        public const string PlantMaterialPath = "Assets/_Pit/Presentation/Plant.mat";

        /// <summary>The material the maps' waters are drawn with.</summary>
        public const string WaterMaterialPath = "Assets/_Pit/Presentation/Water.mat";

        /// <summary>The shader of the shipped material for the ground inside an aimed area, an unlit sprite one.</summary>
        public const string UnlitShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        /// <summary>The shader of the shipped material for what no tall grass covers.</summary>
        public const string MarkShader = "Pit/GroundMark";

        /// <summary>The shader of the shipped material for an area that landed on the ground.</summary>
        public const string GroundAreaShader = "Pit/GroundArea";

        /// <summary>The shipped goal ring of the path line.</summary>
        public const string PathGoalPath = "Assets/_Pit/Art/Paths/path_goal.png";
        public const string PassageMarkPath = "Assets/_Pit/Art/Placeholders/passage_mark.png";

        /// <summary>The shipped health bar's frame.</summary>
        public const string HealthBarFramePath = "Assets/_Pit/Art/Placeholders/health_bar_frame.png";

        /// <summary>The shipped health bar's fill.</summary>
        public const string HealthBarFillPath = "Assets/_Pit/Art/Placeholders/health_bar_fill.png";

        private const float HitFramesPerSecond = 20f;

        private readonly List<Object> _created = new List<Object>();

        /// <param name="settings">What the looks and the unit views read; a new player's when null.</param>
        /// <param name="catalog">The content's assets; the shipped catalog when null. The caller destroys its own.</param>
        public PresentationRig(GameSettings? settings = null, ContentCatalog? catalog = null)
        {
            Settings = settings ?? TestSettings.Make();
            // First, before any object is created: the index throws on a bad catalog, and a throwing constructor
            // never reaches Dispose. The shipped catalog is an asset, so not destroyed with the rig.
            Catalog = catalog != null ? catalog : new ShippedContent().LoadCatalog();
            Assets = new ContentAssetIndex(Catalog);

            var grid = CreateObject("Grid").AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);

            Scene = CreateObject("Presentation").AddComponent<PresentationScene>();
            Scene.Grid = grid;
            Scene.MapRoot = CreateObject("Map", grid.transform).transform;
            Scene.ViewRoot = CreateObject("Views").transform;
            Scene.CameraTarget = CreateObject("CameraTarget").transform;
            Scene.Camera = CreateObject("Camera").AddComponent<Camera>();
            Scene.Camera.orthographic = true;
            // A target texture fixes the camera's pixel size, so screen points mean the same in every run (batchmode has no screen).
            Scene.Camera.targetTexture = Track(new RenderTexture(1280, 720, 0));
            // As in Main.unity: the brain applies the follow camera's lens mode, orthographic by default.
            var brain = Scene.Camera.gameObject.AddComponent<CinemachineBrain>();
            brain.LensModeOverride = new CinemachineBrain.LensModeOverrideSettings { Enabled = true, DefaultMode = LensSettings.OverrideModes.Orthographic };
            Scene.FollowCamera = CreateObject("FollowCamera").AddComponent<CinemachineCamera>();
            Scene.FollowCamera.Follow = Scene.CameraTarget;
            Scene.FollowCamera.Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            Scene.CameraOffset = Scene.FollowCamera.gameObject.AddComponent<CinemachineCameraOffset>();
            Scene.CameraOffset.ApplyAfter = CinemachineCore.Stage.Noise;

            Config = Track(ScriptableObject.CreateInstance<PresentationConfig>());
            Config.FallbackLook = new BodyLook
            {
                Idle = CreateClip(2),
                Walk = CreateClip(4),
                Die = CreateClip(3),
                Swings = { CreateSwing(SwingMotion.Strike, 4, 2) },
                Tint = new Color(0.8f, 0.8f, 0.8f),
            };
            Config.UnitLayer = "Units";
            Config.LayerOrder = new[] { UnitLayer.Cloak, UnitLayer.Body, UnitLayer.Boots, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.CloakOver, UnitLayer.Beard, UnitLayer.Hair, UnitLayer.Helmet, UnitLayer.OffHand, UnitLayer.MainHand };
            Config.MoveThreshold = 0.05f;
            Config.StopThreshold = 0.02f;
            Config.FacingDeadZone = 0.1f;
            Config.SnapDistance = 2f;
            Config.HitHoldSeconds = 0.1f;
            Config.ReadySeconds = 4f;
            Config.ChargeClipSpeed = 2.5f;
            Config.CorpseSeconds = 1f;
            Config.CorpseFadeSeconds = 0.5f;
            Config.ProjectileHeight = 0.4f;
            Config.PropFadeAlpha = 0.45f;
            Config.PropFadeSeconds = 0.15f;
            Config.PropFadeVisibleShare = 0.1f;
            Config.PropFadeMinAlpha = 0.1f;
            Config.PropFadeScreenMargin = 1f;
            // An asset, so not destroyed with the rig.
            Config.PlantMaterial = AssetDatabase.LoadAssetAtPath<Material>(PlantMaterialPath);
            Config.TuftOrder = -5;
            // An asset, so not destroyed with the rig.
            Config.WaterMaterial = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterialPath);
            Config.BedColor = new Color(0.55f, 0.5f, 0.35f);
            Config.ShallowTone = 3;
            Config.WaterOrder = -4;
            Config.FlatOrder = -3;
            Config.WaterEdge = new WaterEdge { Reach = 2f, ShallowReach = 4.5f, PatchNoise = 0.1f, PatchSize = new Vector2(9f, 4.5f), OwnNoise = 0.03f, BankHeight = 6f };
            Config.WaterCalmSpeed = 0.35f;
            Config.WaterWindSpeed = 1.1f;
            Config.WaterRings = new WaterRings { Rounds = 13, Chance = 0.1f, Seconds = 2.4f, Reach = 30f };
            // The shipped art's frame counts and values.
            Config.Wade = CreateWade();
            Config.SmallWade = CreateWade();
            Config.WideWade = CreateWade();
            Config.WideWadeFrom = 0.3125f;
            Config.Splash = CreateClip(12, HitFramesPerSecond);
            Config.SmallSplash = CreateClip(9, HitFramesPerSecond);
            Config.WadeGray = 0.9f;
            Config.WadeCover = 0.85f;
            Config.WadeReturnSeconds = 0.3f;
            Config.SplashStride = 0.7f;
            Config.SplashAside = 4f / 64f;
            Config.SplashMax = 60;
            Config.LightWindStrength = 0.4f;
            Config.LightGustSpeed = 0.6f;
            Config.StrongWindStrength = 0.9f;
            Config.StrongGustSpeed = 1.2f;
            Config.ChosenWindEase = 1f;
            Config.ChangingWindEase = 0.1f;
            Config.LightSpellSecondsMin = 20f;
            Config.LightSpellSecondsMax = 30f;
            Config.StrongSpellSecondsMin = 10f;
            Config.StrongSpellSecondsMax = 15f;
            Config.GustSize = new Vector2(1.5f, 1f);
            Config.MaxWindStep = 0.1f;
            Config.GrassWideZoom = 8f;
            Config.GrassAheadBands = 4;
            Config.GrassLean = 0.4f;
            Config.GrassPatchSize = new Vector2(20f, 12f);
            Config.GrassEdge = new MeadowEdge { Reach = 1.35f, PatchNoise = 0.17f, OwnNoise = 0.08f, EdgeHeight = 0.55f };
            Config.HighGrassEdge = new MeadowEdge { Reach = 1.35f, PatchNoise = 0.15f, OwnNoise = 0.1f, EdgeHeight = 0.6f };
            Config.SownEdge = new MeadowEdge { Reach = 0.75f, PatchNoise = 0.08f, OwnNoise = 0.04f, EdgeHeight = 0.85f };
            Config.HighGrassShare = 0.9f;
            Config.GrassBesideHigh = 1.1f;
            Config.GrassPressSpeed = 10f;
            Config.GrassHoldSeconds = 0.2f;
            Config.GrassRiseSeconds = 0.4f;
            Config.GrassPressed = 0.6f;
            Config.GrassFlat = 0.8f;
            Config.GrassTallUnit = 0.7f;
            Config.GrassTallReach = new PressReach { Aside = 0.2f, Behind = 0.2f, Before = 0.15f };
            Config.GrassLowReach = new PressReach { Aside = 0.25f, Behind = 0.22f, Before = 0.16f };
            Config.GrassLootReach = new PressReach { Aside = 0.1f, Behind = 0.12f, Before = 0.08f };
            Config.GrassPressEdge = 0.5f;
            Config.GrassPressLean = 0.4f;
            Config.GrassPressRoots = 0.5f;
            // Not the shipped values: any fade from nothing to darkness.
            Config.EdgeDarkness = new Color(0.02f, 0.03f, 0.02f);
            Config.EdgeFade = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            Config.EdgeShadeMaterial = Track(new Material(Shader.Find(UnlitShader)));
            Config.EdgeShadeOrder = -2;
            Config.EdgeWallsOrder = -1;
            Config.RoadGapDepth = 7;
            Config.RoadGapAside = 2;
            Config.RoadGapOnMap = 8;
            // Assets, so not destroyed with the rig; the shipped bar's size, its art pixels at 64 per unit.
            Config.HealthBarFrame = AssetDatabase.LoadAssetAtPath<Sprite>(HealthBarFramePath);
            Config.HealthBarFill = AssetDatabase.LoadAssetAtPath<Sprite>(HealthBarFillPath);
            Config.HealthBarSize = new Vector2(29f / 64f, 5f / 64f);
            Config.HealthBarOffset = 0.15f;
            Config.MarkOffset = 0.05f;
            Config.MarkOrder = 1;
            Config.PassageMarkSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PassageMarkPath);
            Config.PassageMarkOrder = -4;
            Config.OverlayLayer = "Overlay";
            Config.LootSprite = CreateSprite(Color.white, new Vector2(0.5f, 0.5f));
            Config.LootSize = 0.4f;
            Config.GroundLayer = "Ground";
            Config.MarkMaterial = Track(new Material(Shader.Find(MarkShader)));
            Config.MarkLineMaterial = Track(new Material(Shader.Find(MarkShader)));
            Config.LootOrder = 2;
            Config.LootLabelMax = 5;
            Config.LootLabelSize = 0.25f;
            Config.LootLabelOffset = 0.25f;
            Config.LootLabelPadding = new Vector2Int(2, 1);
            Config.LootLabelSpacing = 1;
            Config.LootLabelPlateColor = new Color(0f, 0f, 0f, 0.7f);
            Config.LootLabelOrder = 2;
            Config.ShadowSprite = CreateSprite(Color.black, new Vector2(0.5f, 0.5f));
            Config.ShadowOrder = 3;
            // The shipped path look: art pixels at 64 per unit.
            Config.PathDashLength = 5f / 64f;
            Config.PathGapLength = 3f / 64f;
            Config.PathThickness = 2f / 64f;
            Config.PathShadowOffset = 1f / 64f;
            Config.PathFeetClear = 10f / 64f;
            Config.PathGoalClear = 4f / 64f;
            Config.PathOrder = 0;
            Config.PathColor = new Color(0.9f, 0.9f, 0.7f, 0.85f);
            Config.PathSelectedColor = new Color(1f, 0.85f, 0.5f, 0.85f);
            Config.PathShadowColor = new Color(0.05f, 0.05f, 0.03f, 0.4f);
            Config.AimFillMaterial = Track(new Material(Shader.Find(UnlitShader)));
            Config.GroundAreaMaterial = Track(new Material(Shader.Find(GroundAreaShader)));
            // An asset, so not destroyed with the rig.
            Config.PathGoalSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PathGoalPath);
            Config.AimFillColor = new Color(1f, 0.8f, 0.4f, 0.2f);
            Config.AimEdgeColor = new Color(1f, 0.8f, 0.4f, 0.9f);
            Config.AimBlockedColor = new Color(0.9f, 0.1f, 0.1f, 0.9f);
            Config.AimRangeColor = new Color(0.9f, 0.9f, 0.7f, 0.5f);
            Config.AimEdgeWidth = 0.1f;
            Config.AimRangeWidth = 0.05f;
            Config.AimClickGuard = 0.3f;
            Config.AimSegments = 32;
            Config.AimOrder = 1;
            Config.TargetOutlineColor = new Color(1f, 0.8f, 0.2f);
            Config.TargetOutlineWidth = 1f;
            Config.RaiseNameOffset = 0.1f;
            Config.RaiseNameOrder = 4;
            Config.RemarkDistance = 3f;
            Config.RemarkChance = 1f / 3f;
            Config.RemarkSeconds = 4f;
            Config.RemarkSilenceSeconds = 60f;
            Config.RemarkOffset = 0.08f;
            Config.RemarkSize = 0.25f;
            Config.RemarkColor = new Color(0.9f, 0.85f, 0.7f);
            Config.RemarkMargin = 4;
            Config.RemarkWidth = 125;
            Config.RemarkOrder = 7;
            Config.InCombatSeconds = 2f;
            Config.AttackedSeconds = 3f;
            Config.DefaultZoom = 6f;
            Config.MinZoom = 3f;
            Config.MaxZoom = 12f;
            Config.ZoomStep = 1f;
            Config.PanSpeed = 1f;
            Config.ShakeSeconds = 0.2f;
            Config.ShakePixels = 2f;
            Config.ShakeTurns = 3f;
            // An asset, so not destroyed with the rig.
            Config.FieldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FieldFontPath);
            Config.NumberOrder = 6;
            // An asset, so not destroyed with the rig.
            Config.NumberShader = AssetDatabase.LoadAssetAtPath<Shader>(NumberShaderPath);
            Config.NumberOutlineColor = new Color(0.1f, 0.1f, 0.1f, 1f);
            Config.NumberOutlineWidth = 0.4f;
            Config.EnemyHitColor = Color.white;
            Config.EnemyCritColor = new Color(1f, 0.6f, 0f);
            Config.CharacterHitColor = Color.red;
            Config.HealColor = Color.green;
            Config.ManaColor = Color.blue;
            Config.BlockColor = Color.cyan;
            // The size, the gap after the word and the start heights as the game ships them: whether two numbers of one tick overlap depends on the size and the heights.
            Config.NumberSize = 0.35f;
            Config.NumberWordSpacing = -30f;
            Config.NumberStartHeight = 0.7f;
            Config.ManaNumberStartHeight = 1.1f;
            Config.BlockNumberStartHeight = 1.1f;
            Config.CritNumberScale = 1.5f;
            Config.NumberRise = 0.6f;
            Config.NumberSeconds = 1f;
            Config.NumberHoldShare = 0.4f;
            Config.HitNumberPrewarm = 4;
            // An asset, so not destroyed with the rig.
            Config.FlashShader = AssetDatabase.LoadAssetAtPath<Shader>(FlashShaderPath);
            Config.EnemyFlashSteps = new[] { 0.9f, 0.6f, 0.2f };
            Config.CharacterFlashSteps = new[] { 0.5f, 0.3f, 0.1f };
            Config.HealFlashSteps = new[] { 0.4f, 0.25f, 0.15f };
            Config.FlashStepSeconds = 0.05f;
            Config.EnemyFlashColor = Color.white;
            Config.CharacterFlashColor = Color.red;
            Config.HealFlashColor = Color.green;
            Config.RecoilSeconds = 0.3f;
            Config.RecoilDistance = 0.11f;
            Config.CritRecoilScale = 1.35f;
            // The shipped art's frame counts.
            Config.HitEffects = new HitEffectClips
            {
                Trail = CreateClip(3, HitFramesPerSecond),
                TrailCrit = CreateClip(3, HitFramesPerSecond),
                TrailWide = CreateClip(4, HitFramesPerSecond),
                TrailWideCrit = CreateClip(4, HitFramesPerSecond),
                Impact = CreateClip(3, HitFramesPerSecond),
                ImpactCrit = CreateClip(3, HitFramesPerSecond),
                BlockSparks = CreateClip(8, HitFramesPerSecond),
                ParrySparks = CreateClip(7, HitFramesPerSecond),
                Blood = new[] { CreateClip(9, HitFramesPerSecond), CreateClip(9, HitFramesPerSecond) },
                BloodCrit = CreateClip(10, HitFramesPerSecond),
                Dust = CreateClip(8, HitFramesPerSecond),
                Heal = CreateLight(18),
                Mana = CreateLight(20),
                Rise = CreateClip(20, HitFramesPerSecond),
                ChargeStreaks = CreateStreaks(),
                PushDust = CreateClip(10, HitFramesPerSecond),
            };
            Config.CastOffset = new Vector2(27f, 33f) / 64f;
            Config.HitEffectOrder = -3;
            Config.HitHeightShare = 0.45f;
            Config.HitDebrisMax = 100;
            Config.HitEffectMax = 150;
            Config.HitEffectPrewarm = 8;
            // An asset, so not destroyed with the rig.
            Config.HitPipelines = AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>(HitPipelinesPath);
            Config.Village = Track(ScriptableObject.CreateInstance<VillageConfig>());
            Config.Village.Seed = 1;
            Config.Village.WalkSpeed = 2f;
            Config.Village.IdleSecondsMin = 1f;
            Config.Village.IdleSecondsMax = 2f;
            Config.Village.LinkCells = 8f;
            // An asset, so not destroyed with the rig.
            NameColors = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
            Looks = new UnitLooks(Assets, Config);
            Layers = new UnitLayers(Assets, Config, Settings);
            Animator = new UnitAnimator(Config, Layers);
            Wind = new Wind(Config, new WindLevel(Config, Settings, 1), Destroyer);
            Meadows = new MeadowStrips(Config, Scene, Wind, new MeadowFinder(Config, Scene), Destroyer);
            Waters = new WaterSurface(Config, new WaterCells(), Wind, Destroyer);
            SortedSpriteMaterial = new SortedSpriteMaterial(Config, Destroyer);
        }

        /// <summary>The fallback look's clips with a cast of its own.</summary>
        public BodyLook CreateCastingLook()
        {
            var look = Config.FallbackLook;
            return new BodyLook
            {
                Idle = look.Idle,
                Walk = look.Walk,
                Die = look.Die,
                Swings = { look.Swings[0], CreateSwing(SwingMotion.Cast, 6, 4) },
                Tint = look.Tint,
            };
        }

        /// <summary>Generated clips as long as the look's, a swing for each of its motions.</summary>
        public BodyLook CreateLookLike(BodyLook look)
        {
            return new BodyLook
            {
                Idle = CreateClip(look.Idle.Frames.Length),
                Ready = CreateClip(look.Ready.Frames.Length),
                Block = CreateClip(look.Block.Frames.Length),
                Walk = CreateClip(look.Walk.Frames.Length),
                Die = CreateClip(look.Die.Frames.Length),
                Swings = look.Swings.ConvertAll(swing => CreateSwing(swing.Motion, swing.Clip.Frames.Length, swing.HitFrames)),
                Tint = look.Tint,
                ShadowWidth = look.ShadowWidth,
            };
        }

        /// <summary>Generated gear that fits the look, with a clip for each of its motions.</summary>
        public GearClips CreateGearFor(BodyLook look)
        {
            return new GearClips
            {
                Idle = CreateClip(look.Idle.Frames.Length),
                Ready = CreateClip(look.Ready.Frames.Length),
                Block = CreateClip(look.Block.Frames.Length),
                Walk = CreateClip(look.Walk.Frames.Length),
                Die = CreateClip(look.Die.Frames.Length),
                Swings = look.Swings.ConvertAll(swing => CreateSwing(swing.Motion, swing.Clip.Frames.Length)),
            };
        }

        public SwingClip CreateSwing(SwingMotion motion, int frames, params int[] hitFrames)
        {
            return new SwingClip { Motion = motion, Clip = CreateClip(frames), HitFrames = hitFrames };
        }

        public PresentationScene Scene { get; }

        public PresentationConfig Config { get; }

        public ContentCatalog Catalog { get; }

        /// <summary>The settings the gear layers and the unit views read, until a test changes one.</summary>
        public GameSettings Settings { get; }

        /// <summary>The shipped catalog's assets by id, as the presentation container builds them.</summary>
        public ContentAssetIndex Assets { get; }

        /// <summary>The looks of the shipped catalog's classes and enemies, with the config's fallback look.</summary>
        public UnitLooks Looks { get; }

        /// <summary>The gear layers of the shipped catalog's items.</summary>
        public UnitLayers Layers { get; }

        public UnitAnimator Animator { get; }

        /// <summary>The waters of the rig's drawn map, as <see cref="Meadows"/>.</summary>
        public WaterSurface Waters { get; }

        /// <summary>The wind the rig's maps are drawn with, one for all of them.</summary>
        public Wind Wind { get; }

        /// <summary>The meadows of the rig's drawn map; one for all of its map views, as the wind.</summary>
        public MeadowStrips Meadows { get; }

        /// <summary>What the rig's units and projectiles are drawn with.</summary>
        public SortedSpriteMaterial SortedSpriteMaterial { get; }

        /// <summary>The shipped colors of the items' names, the UI config's.</summary>
        public IItemNameColors NameColors { get; }

        /// <summary>Destroys presentation objects, as the presentation container's one does.</summary>
        public ViewDestroyer Destroyer { get; } = new ViewDestroyer();

        /// <summary>
        /// A map view on this rig's scene, the one place its constructor is called from in tests. The content index defaults
        /// to the rig's; the caller disposes the view (before the rig).
        /// </summary>
        public MapView CreateMapView(SimTestWorld sim, WatchedLocation watched, PropIndex props, ContentAssetIndex? assets = null)
        {
            var surroundings = new MapSurroundings(Config, new EdgeShade(Config, Destroyer), new EdgeWalls(Config));
            return new MapView(sim.World, watched, Scene, assets ?? Assets, Destroyer, surroundings, new GroundTiles(), new GroundBlend(Destroyer), new TuftMesh(Config, Wind, Destroyer), new FlatDecor(Config, Destroyer), Meadows, Waters, props, Wind);
        }

        /// <summary>
        /// A unit view factory on this rig's scene, the one place its constructor is called from in tests. The projection
        /// defaults to one of its own on the rig's scene.
        /// </summary>
        public UnitViewFactory CreateUnitViewFactory(IsoProjection? projection = null)
        {
            return new UnitViewFactory(Scene, Config, projection ?? new IsoProjection(Scene), SortedSpriteMaterial);
        }

        /// <summary>
        /// Unit views with their corpses and bodies on this rig's scene, the one place the unit views' constructor is
        /// called from in tests. Looks, layers, animator and the content index default to the rig's (looks and layers
        /// built on another index pass that index too), the settings to the rig's, the field's details to ones no key
        /// shows; the caller disposes the bodies (an out parameter, as UnitViews does not own them).
        /// </summary>
        public UnitViews CreateUnitViews(SimTestWorld sim, WatchedLocation watched, TickClock clock, IsoProjection projection, out Bodies bodies, UnitLooks? looks = null, UnitLayers? layers = null, UnitAnimator? animator = null, ContentAssetIndex? assets = null, GameSettings? settings = null, FieldDetails? details = null)
        {
            settings ??= Settings;
            details ??= new FieldDetails(new Controls(), new FakeScreen(FullScreenMode.FullScreenWindow));
            looks ??= Looks;
            layers ??= Layers;
            animator ??= Animator;
            assets ??= Assets;
            var factory = CreateUnitViewFactory(projection);
            var styler = new UnitStyler(assets, factory, looks, layers, new HeldSet(assets));
            var corpses = new Corpses(sim.World, watched, factory, clock, animator, new CharacterHealth(sim.World), Config);
            bodies = new Bodies(sim.World, watched, clock, factory, styler, layers, animator, new SpriteFigures(), Destroyer);
            return new UnitViews(sim.World, watched, projection, clock, factory, styler, looks, animator, new UnitMarks(assets, factory), new UnitCasts(assets, factory), new OverheadShots(assets, factory, clock), assets, corpses, bodies, Config, settings, details, Destroyer);
        }

        /// <summary>
        /// The hub's walkers on this rig's scene, the one place their constructor is called from in tests, with the rig's
        /// looks, layers and animator; the caller disposes them (before the rig).
        /// </summary>
        public HubWalkers CreateHubWalkers(SimTestWorld sim, WatchedLocation watched, MapView map, RosterReader roster, IsoProjection projection)
        {
            var factory = CreateUnitViewFactory(projection);
            var styler = new UnitStyler(Assets, factory, Looks, Layers, new HeldSet(Assets));
            return new HubWalkers(sim.World, watched, map, roster, projection, factory, styler, Animator, Assets, Config, Destroyer);
        }

        /// <summary>
        /// The watched location's NPCs on this rig's scene, the one place their constructor is called from in tests; the caller
        /// disposes them (before the rig).
        /// </summary>
        public NpcViews CreateNpcViews(SimTestWorld sim, WatchedLocation watched, IsoProjection projection, ContentAssetIndex? assets = null)
        {
            var looks = assets == null ? Looks : new UnitLooks(assets, Config);
            assets ??= Assets;
            var factory = CreateUnitViewFactory(projection);
            return new NpcViews(sim.World, watched, projection, factory, new UnitStyler(assets, factory, looks, Layers, new HeldSet(assets)), Animator, Config, Destroyer);
        }

        /// <summary>Finds an NPC with a quest under the pointer; by default the NPCs are never synced, so it finds none.</summary>
        public NpcPointer CreateNpcPointer(SimTestWorld sim, WatchedLocation watched, IsoProjection projection, NpcViews? npcs = null, NpcQuests? quests = null)
        {
            return new NpcPointer(Scene, npcs ?? CreateNpcViews(sim, watched, projection), Looks, quests ?? new NpcQuests(new QuestsReader(sim.World, Assets), Assets));
        }

        /// <summary>
        /// The marks over the watched location's passages on this rig's scene, the one place their constructor is called from in
        /// tests; the caller disposes them (before the rig).
        /// </summary>
        public PassageMarks CreatePassageMarks(SimTestWorld sim, WatchedLocation watched, IsoProjection projection)
        {
            return new PassageMarks(sim.World, watched, projection, Scene, Config, Destroyer);
        }

        /// <summary>Finds a marked passage under the pointer; by default the marks are never synced, so it finds none.</summary>
        public PassagePointer CreatePassagePointer(SimTestWorld sim, WatchedLocation watched, IsoProjection projection, PassageMarks? marks = null)
        {
            return new PassagePointer(Scene, projection, marks ?? CreatePassageMarks(sim, watched, projection));
        }

        /// <summary>Who is on its feet among these units, NPCs and walkers; the caller syncs it once they are drawn.</summary>
        public Standers CreateStanders(UnitViews units, NpcViews npcs, HubWalkers walkers)
        {
            return new Standers(units, npcs, walkers, Config);
        }

        /// <summary>The steps in the water of <see cref="Waters"/>, the one place their constructor is called from in tests; the caller disposes them (before the rig).</summary>
        public WaterSteps CreateWaterSteps(WatchedLocation watched, Standers standers, IsoProjection projection)
        {
            return new WaterSteps(Config, Scene, watched, standers, Waters, projection, CreateUnitViewFactory(projection), SortedSpriteMaterial, Destroyer);
        }

        /// <summary>The roster's read of a test world, with this rig's content and config.</summary>
        public RosterReader CreateRoster(SimTestWorld sim, TickClock clock)
        {
            return new CharacterReads(sim.World).CreateRoster(Assets, clock, Config, new LoadStatus());
        }

        /// <summary>
        /// A hub pointer for a test whose frames don't sync the village: its own map view and walkers are never synced, so
        /// they draw nothing (no building, no walker is picked) and need no disposing.
        /// </summary>
        public HubPointer CreateHubPointer(SimTestWorld sim, WatchedLocation watched, TickClock clock, IsoProjection projection)
        {
            var props = new PropIndex();
            var map = CreateMapView(sim, watched, props);
            return new HubPointer(Scene, watched, props, Looks, CreateHubWalkers(sim, watched, map, CreateRoster(sim, clock), projection));
        }

        /// <summary>The shipped appearance's body a character is drawn with (complete, so drawn as it is).</summary>
        public BodyLook ShippedBodyOf(SimTestWorld sim, Entity character, WeaponSet set = WeaponSet.OneHanded)
        {
            var appearance = Assets.Appearance;
            Assert.That(appearance, Is.Not.Null, "the shipped appearance");
            var look = sim.EntityManager.GetComponentData<Appearance>(character);
            var body = (look.Body == BodyType.Female ? appearance!.FemaleBody : appearance!.MaleBody).Of(set);
            Assert.That(body, Is.Not.Null, $"the shipped body holds {set}");
            return body!;
        }

        /// <summary>The body layer's color of a character drawn with the shipped content: its body's tint times its skin tone's color.</summary>
        public Color SkinTintOf(SimTestWorld sim, Entity character)
        {
            var look = sim.EntityManager.GetComponentData<Appearance>(character);
            Assert.That(Assets.TryGetSkinTone(look.Skin, out var tone), Is.True, "a shipped skin tone");
            return ShippedBodyOf(sim, character).Tint * tone!.Color;
        }

        /// <summary>The screen point (camera pixels) that shows a point of the view root's space.</summary>
        public Vector2 ToScreen(Vector3 viewPosition)
        {
            return Scene.Camera.WorldToScreenPoint(Scene.ViewRoot.TransformPoint(viewPosition));
        }

        /// <summary>The middle of a view's drawn figure, not of its frame, in the view root's space; on the figure for a lying or a standing body of the shipped art.</summary>
        public Vector2 FigureMiddle(UnitView view)
        {
            var vertices = view.Body.sprite.vertices;
            var (min, max) = (vertices[0], vertices[0]);
            foreach (var vertex in vertices)
            {
                min = Vector2.Min(min, vertex);
                max = Vector2.Max(max, vertex);
            }

            return (Vector2)view.Position + Vector2.Scale((min + max) / 2f, view.Layers.localScale);
        }

        /// <summary>A 4×4 sprite of one color, one unit wide, with a normalized pivot; destroyed with the rig.</summary>
        public Sprite CreateSprite(Color color, Vector2 pivot)
        {
            var texture = Track(new Texture2D(4, 4));
            var pixels = new Color[16];
            Array.Fill(pixels, color);
            texture.SetPixels(pixels);
            texture.Apply();
            return Track(Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), pivot, 4f));
        }

        /// <summary>A square picture one unit wide on its feet, its mesh cut from its pixels as the import cuts the shipped ones.</summary>
        public Sprite CreateTightSprite(Color[] pixels, int size)
        {
            var texture = Track(new Texture2D(size, size));
            texture.SetPixels(pixels);
            texture.Apply();
            return Track(Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0f), size, 0, SpriteMeshType.Tight));
        }

        /// <summary>A clip of distinct generated frames (pivot at the feet).</summary>
        /// <param name="sunk">How much of a frame's height is under the feet, 0..1.</param>
        public SpriteClip CreateClip(int frames, float framesPerSecond = 8f, float sunk = 0f)
        {
            var clip = new SpriteClip { Frames = new Sprite[frames], FramesPerSecond = framesPerSecond };
            for (int i = 0; i < frames; i++)
            {
                clip.Frames[i] = CreateSprite(Color.white, new Vector2(0.5f, sunk));
            }

            return clip;
        }

        /// <summary>A light on a unit, as the shipped ones are cut: a part on the ground, a strip behind the body and one before it.</summary>
        private AreaClip CreateLight(int frames)
        {
            return new AreaClip
            {
                Ground = CreateClip(frames).Frames,
                Strips = new[]
                {
                    new AreaStrip { Place = 9f / 64f, Frames = CreateClip(frames).Frames },
                    new AreaStrip { Place = -11f / 64f, Frames = CreateClip(frames).Frames },
                },
                FramesPerSecond = HitFramesPerSecond,
            };
        }

        private WadeClips CreateWade()
        {
            // As high over the soles as a human's: 9 art pixels.
            return new WadeClips { Patch = CreateClip(4, sunk: 1f - 9f / 64f), Ring = CreateClip(4) };
        }

        /// <summary>One clip for each drawn way on the screen.</summary>
        private SpriteClip[] CreateStreaks()
        {
            var streaks = new SpriteClip[SkillAsset.DrawnConeWays];
            for (int way = 0; way < streaks.Length; way++)
            {
                streaks[way] = CreateClip(6, HitFramesPerSecond);
            }

            return streaks;
        }

        public void Dispose()
        {
            SortedSpriteMaterial.Dispose();
            Meadows.Clear();
            Waters.Clear();
            Wind.Dispose();
            // A camera still rendering into its texture logs an error when the texture goes first.
            if (Scene.Camera != null)
            {
                Scene.Camera.targetTexture = null;
            }

            // Children go with their parents; destroying them again would touch destroyed objects.
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        private GameObject CreateObject(string name, Transform? parent = null)
        {
            var gameObject = Track(new GameObject(name));
            gameObject.transform.SetParent(parent, false);
            return gameObject;
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
