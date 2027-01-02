using System;
using Pit.ContentAssets;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Spells;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using VContainer;
using VContainer.Unity;

namespace Pit.Presentation
{
    /// <summary>
    /// Registers the presentation: the scene objects, the config and the per-frame classes, driven by
    /// <see cref="PresentationLoop"/>, and the world's input, driven by <see cref="WorldInput"/>. Needs the simulation
    /// World and the command senders registered (SimInstaller). The content catalog is the one the simulation subscene bakes;
    /// <see cref="ContentAssetIndex"/> reads looks, maps and interface texts and icons from it. The game settings come in
    /// loaded (the composition root loads them before the first frame); saving them is the root's <see cref="ISettingsStore"/>,
    /// which every container registers beside this installer (tests a recording one). The colors of the items' names are the
    /// UI's (<see cref="IItemNameColors"/>), registered by its installer; a container without the UI registers them itself.
    /// </summary>
    public sealed class PresentationInstaller : IInstaller
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ContentCatalog _catalog;
        private readonly GameSettings _settings;

        public PresentationInstaller(PresentationScene scene, PresentationConfig config, ContentCatalog catalog, GameSettings settings)
        {
            _scene = scene;
            _config = config;
            _catalog = catalog;
            _settings = settings;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance(_scene);
            builder.RegisterInstance(_config);
            builder.RegisterInstance(_catalog);
            builder.RegisterInstance(_settings);
            builder.Register<ContentAssetIndex>(Lifetime.Singleton);
            builder.Register<ViewDestroyer>(Lifetime.Singleton);
            builder.Register<IsoProjection>(Lifetime.Singleton);
            builder.Register<WatchedLocation>(Lifetime.Singleton);
            builder.Register<GroundTiles>(Lifetime.Singleton);
            builder.Register<GroundBlend>(Lifetime.Singleton);
            builder.Register<EdgeShade>(Lifetime.Singleton);
            builder.Register<EdgeWalls>(Lifetime.Singleton);
            builder.Register<MapSurroundings>(Lifetime.Singleton);
            // The drawn map's props: built by MapView, read by the fade, the hub's pointer and the hover.
            builder.Register<PropIndex>(Lifetime.Singleton);
            // Its spells differ at every start.
            builder.Register<WindLevel>(Lifetime.Singleton).WithParameter((uint)Environment.TickCount);
            builder.Register<Wind>(Lifetime.Singleton);
            builder.Register<SortedSpriteMaterial>(Lifetime.Singleton);
            builder.Register<TuftMesh>(Lifetime.Singleton);
            builder.Register<FlatDecor>(Lifetime.Singleton);
            builder.Register<MeadowFinder>(Lifetime.Singleton);
            builder.Register<MeadowStrips>(Lifetime.Singleton);
            builder.Register<WaterCells>(Lifetime.Singleton);
            builder.Register<WaterSurface>(Lifetime.Singleton);
            builder.Register<MapView>(Lifetime.Singleton);
            builder.Register<ICameraRenderer, CameraRenderer>(Lifetime.Singleton);
            builder.Register<FieldCurtain>(Lifetime.Singleton);
            builder.Register<SwitchFade>(Lifetime.Singleton);
            builder.Register<TickClock>(Lifetime.Singleton);
            builder.Register<CombatEvents>(Lifetime.Singleton);
            builder.Register<IScreen, UnityScreen>(Lifetime.Singleton);
            builder.Register<ScreenMode>(Lifetime.Singleton);
            builder.Register<Rejections>(Lifetime.Singleton);
            builder.Register<FieldDetails>(Lifetime.Singleton);
            builder.Register<UnitViewFactory>(Lifetime.Singleton);
            builder.Register<UnitLooks>(Lifetime.Singleton);
            builder.Register<UnitLayers>(Lifetime.Singleton);
            builder.Register<UnitAnimator>(Lifetime.Singleton);
            builder.Register<HeldSet>(Lifetime.Singleton);
            builder.Register<UnitStyler>(Lifetime.Singleton);
            builder.Register<Corpses>(Lifetime.Singleton);
            builder.Register<SpriteFigures>(Lifetime.Singleton);
            builder.Register<Bodies>(Lifetime.Singleton);
            builder.Register<UnitMarks>(Lifetime.Singleton);
            builder.Register<UnitCasts>(Lifetime.Singleton);
            builder.Register<OverheadShots>(Lifetime.Singleton);
            builder.Register<UnitViews>(Lifetime.Singleton);
            builder.Register<NpcViews>(Lifetime.Singleton);
            builder.Register<PassageMarks>(Lifetime.Singleton);
            builder.Register<ProjectileViews>(Lifetime.Singleton);
            builder.Register<FallingSpells>(Lifetime.Singleton);
            builder.Register<FlashMaterials>(Lifetime.Singleton);
            builder.Register<HitWays>(Lifetime.Singleton);
            builder.Register<BlockMoves>(Lifetime.Singleton);
            builder.Register<HitReactions>(Lifetime.Singleton);
            builder.Register<HitEffects>(Lifetime.Singleton);
            builder.Register<MoveTrails>(Lifetime.Singleton);
            builder.Register<PropFade>(Lifetime.Singleton);
            builder.Register<PixelTextFactory>(Lifetime.Singleton);
            builder.Register<HitNumbers>(Lifetime.Singleton);
            // At the game's start, once.
            builder.RegisterEntryPoint<HitPrewarm>();
            builder.Register<LootViewFactory>(Lifetime.Singleton);
            builder.Register<LootViews>(Lifetime.Singleton);
            builder.Register<FieldLabelFactory>(Lifetime.Singleton);
            builder.Register<LootLabels>(Lifetime.Singleton);
            // Its chances differ at every start.
            builder.Register<NpcRemarks>(Lifetime.Singleton).WithParameter((uint)Environment.TickCount);
            builder.Register<Selection>(Lifetime.Singleton);
            builder.Register<PathLines>(Lifetime.Singleton);
            builder.Register<AimShape>(Lifetime.Singleton);
            builder.Register<CharacterHealth>(Lifetime.Singleton);
            builder.Register<CharacterMana>(Lifetime.Singleton);
            builder.Register<CharacterPlace>(Lifetime.Singleton);
            builder.Register<HandOverReach>(Lifetime.Singleton);
            builder.Register<TalkReach>(Lifetime.Singleton);
            builder.Register<RosterReader>(Lifetime.Singleton);
            builder.Register<StashCounts>(Lifetime.Singleton);
            builder.Register<StashReader>(Lifetime.Singleton);
            builder.Register<SendableLocations>(Lifetime.Singleton);
            // One for each reader: it counts for one group at a time.
            builder.Register<KeyCounts>(Lifetime.Transient);
            builder.Register<CameraRig>(Lifetime.Singleton);
            builder.Register<CameraShake>(Lifetime.Singleton);
            builder.Register<EventSystemPointer>(Lifetime.Singleton);
            // What the world's input asks before taking the pointer; a later UI adds its own check to it.
            builder.Register<PointerBlockers>(Lifetime.Singleton).AsSelf().As<IPointerOverUi>();
            builder.Register<WorldPointer>(Lifetime.Singleton);
            builder.Register<HubWalkers>(Lifetime.Singleton);
            // Who is on its feet, for the grass and the water under them.
            builder.Register<Standers>(Lifetime.Singleton);
            builder.Register<WaterSteps>(Lifetime.Singleton);
            builder.Register<GrassPressers>(Lifetime.Singleton);
            builder.Register<GrassPress>(Lifetime.Singleton);
            builder.Register<HubPointer>(Lifetime.Singleton);
            // One read of the quest log for the quests window, the group panel's mark and the NPCs; UiLoop syncs it.
            builder.Register<QuestsReader>(Lifetime.Singleton);
            builder.Register<TrainingProgress>(Lifetime.Singleton);
            builder.Register<NpcQuests>(Lifetime.Singleton);
            builder.Register<NpcPointer>(Lifetime.Singleton);
            builder.Register<PassagePointer>(Lifetime.Singleton);
            // What a click on a building opens; a later UI adds its own opener to it.
            builder.Register<BuildingOpeners>(Lifetime.Singleton);
            builder.Register<HoveredBuilding>(Lifetime.Singleton);
            builder.Register<HoveredPassage>(Lifetime.Singleton);
            builder.Register<CharacterOrders>(Lifetime.Singleton);
            builder.Register<Aiming>(Lifetime.Singleton);
            builder.Register<AimedPlaceReader>(Lifetime.Singleton);
            builder.Register<AimedUnitReader>(Lifetime.Singleton);
            builder.Register<AimedStrike>(Lifetime.Singleton);
            builder.Register<UnitOutline>(Lifetime.Singleton);
            builder.Register<AimedUnitHighlight>(Lifetime.Singleton);
            builder.Register<PlayerOrders>(Lifetime.Singleton);
            builder.Register<BuildingHover>(Lifetime.Singleton);
            builder.Register<HealThresholdEdits>(Lifetime.Singleton);
            builder.Register<ManaThresholdEdits>(Lifetime.Singleton);
            builder.Register<SearchRadiusEdits>(Lifetime.Singleton);
            // The input actions, shared with the UI.
            builder.RegisterEntryPoint<Controls>().AsSelf();
            builder.Register<KeyNames>(Lifetime.Singleton);
            builder.RegisterEntryPoint<PresentationLoop>();
            builder.RegisterEntryPoint<WorldInput>();
        }
    }
}
