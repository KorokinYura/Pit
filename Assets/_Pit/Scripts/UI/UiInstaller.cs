using System;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Village;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.Enhancing;
using Pit.UI.Forge;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Inventory;
using Pit.UI.NewGame;
using Pit.UI.Npc;
using Pit.UI.Quests;
using Pit.UI.Settings;
using Pit.UI.Shop;
using Pit.UI.Skills;
using Pit.UI.Stash;
using Pit.UI.Statistics;
using Pit.UI.Stats;
using Pit.UI.Tavern;
using Pit.UI.TopBar;
using Pit.UI.Training;
using Pit.UI.Village;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Pit.UI
{
    /// <summary>
    /// Registers the UI: its config, the scene's canvas, the window layer, the bottom bar, the group panel and the top bar, driven by
    /// <see cref="UiLoop"/>. Install it after PresentationInstaller: late tickables run in registration order, and the UI
    /// reads what the presentation of the same frame settled. A window's <see cref="IWindowFactory"/> is registered here, and
    /// the village's buildings open their windows through <see cref="BuildingWindows"/>, added to presentation's openers.
    /// </summary>
    public sealed class UiInstaller : IInstaller
    {
        private readonly UiConfig _config;
        private readonly Canvas _canvas;

        public UiInstaller(UiConfig config, Canvas canvas)
        {
            _config = config;
            _canvas = canvas;
        }

        public void Install(IContainerBuilder builder)
        {
            if (!_canvas.TryGetComponent<CanvasScaler>(out var scaler))
            {
                throw new InvalidOperationException($"The UI canvas '{_canvas.name}' needs a CanvasScaler.");
            }

            // The names of the loot on the field take the colors the windows give items' names.
            builder.RegisterInstance(_config).AsSelf().As<IItemNameColors>();
            builder.RegisterInstance(_canvas);
            builder.RegisterInstance(scaler);
            builder.Register<UiScale>(Lifetime.Singleton);
            builder.Register<ShownWindows>(Lifetime.Singleton).As<ITrainingWindows>();
            builder.Register<WindowStack>(Lifetime.Singleton);
            builder.Register<PointerPress>(Lifetime.Singleton);
            builder.RegisterEntryPoint<WindowFocus>();
            builder.RegisterEntryPoint<ItemCardDismissal>();
            builder.Register<SlotLooks>(Lifetime.Singleton);
            builder.Register<ContentFacts>(Lifetime.Singleton);
            builder.Register<SelectedSets>(Lifetime.Singleton);
            builder.Register<KnownRecipes>(Lifetime.Singleton);
            builder.Register<ItemSetText>(Lifetime.Singleton);
            builder.Register<ItemText>(Lifetime.Singleton);
            builder.Register<ItemTooltip>(Lifetime.Singleton);
            builder.Register<SkillTooltip>(Lifetime.Singleton);
            builder.Register<SkillNeedsText>(Lifetime.Singleton);
            builder.Register(CreateDragIcon, Lifetime.Singleton);
            builder.Register<UiDrag>(Lifetime.Singleton);
            builder.Register(CreateItemCard, Lifetime.Singleton);
            builder.Register(CreateConfirmDialog, Lifetime.Singleton);
            builder.Register<RosterFocus>(Lifetime.Singleton);
            builder.Register<GroupReorders>(Lifetime.Singleton);
            builder.Register<GroupsWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<CharacterWindowKeys>(Lifetime.Singleton);
            builder.Register<ItemOrders>(Lifetime.Singleton);
            builder.Register<BagUse>(Lifetime.Singleton);
            builder.Register<EnhancementChoice>(Lifetime.Singleton);
            builder.Register<InventoryWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<SkillsWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<StatsWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<EnhancementWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<ItemCategories>(Lifetime.Singleton);
            builder.Register<StashOrder>(Lifetime.Singleton);
            builder.Register<StashWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<ShopReader>(Lifetime.Singleton);
            builder.Register<ShopWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<QuestsWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<NpcTalk>(Lifetime.Singleton);
            builder.Register<NpcWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<NpcTalks>(Lifetime.Singleton);
            builder.Register<WikiFacts>(Lifetime.Singleton);
            builder.Register<WikiKnowledge>(Lifetime.Singleton);
            builder.Register<EnemyNumbersReader>(Lifetime.Singleton);
            builder.Register<WikiWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<ForgeWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            builder.Register<TavernWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            // The game settings window: its lines over the live settings and the defaults; the settings store, the
            // defaults, the category last shown and the exit come from the composition root.
            builder.Register<SettingsCatalog>(Lifetime.Singleton);
            builder.Register<SettingsWindowFactory>(Lifetime.Singleton).As<IWindowFactory>();
            // The save's messages, from the notices SimInstaller registers; before a new game's creation screen.
            builder.Register<IFolderOpener, UnityFolderOpener>(Lifetime.Singleton);
            builder.Register<SaveMessageText>(Lifetime.Singleton);
            builder.Register(CreateMessageDialog, Lifetime.Singleton);
            builder.Register<SaveMessages>(Lifetime.Singleton);
            // The creation screen, made only when a game has no character; LoadStatus and SaveNotices come from SimInstaller.
            builder.Register<NewGameFactory>(Lifetime.Singleton);
            builder.Register<NewGameScreen>(Lifetime.Singleton);
            builder.Register<LoadCurtain>(Lifetime.Singleton);
            builder.Register(CreateTooltip, Lifetime.Singleton);
            builder.Register<BottomBarReader>(Lifetime.Singleton);
            builder.Register(CreateBottomBar, Lifetime.Singleton);
            builder.Register<BarNews>(Lifetime.Singleton);
            builder.Register<BottomBarController>(Lifetime.Singleton);
            builder.Register(CreateGroupPanel, Lifetime.Singleton);
            builder.Register<GroupPanelController>(Lifetime.Singleton);
            builder.Register(CreateTopBar, Lifetime.Singleton);
            builder.Register<TopBarController>(Lifetime.Singleton);
            builder.Register<IGameCounters, ProfilerCounters>(Lifetime.Singleton);
            builder.Register(CreateStatistics, Lifetime.Singleton);
            builder.Register<StatisticsController>(Lifetime.Singleton);
            builder.Register(CreateQuestPlate, Lifetime.Singleton);
            builder.Register<QuestPlateController>(Lifetime.Singleton);
            builder.Register<BuildingWindows>(Lifetime.Singleton);
            builder.Register(CreateBuildingTip, Lifetime.Singleton);
            // Presentation is built without the UI too (the DevTools scene, its tests), so the UI adds its opener to it.
            builder.RegisterBuildCallback(resolver => resolver.Resolve<BuildingOpeners>().Add(resolver.Resolve<BuildingWindows>()));
            builder.RegisterEntryPoint<UiLoop>();
        }

        private Tooltip CreateTooltip(IObjectResolver resolver)
        {
            var tooltip = Object.Instantiate(_config.TooltipPrefab, _canvas.transform, false);
            tooltip.Attach(_config);
            return tooltip;
        }

        private DragIcon CreateDragIcon(IObjectResolver resolver)
        {
            var icon = Object.Instantiate(_config.DragIconPrefab, _canvas.transform, false);
            icon.Attach(_config);
            return icon;
        }

        private ItemCard CreateItemCard(IObjectResolver resolver)
        {
            var card = Object.Instantiate(_config.ItemCardPrefab, _canvas.transform, false);
            card.Attach(_config, resolver.Resolve<Tooltip>(), resolver.Resolve<ItemText>());
            return card;
        }

        private ConfirmDialog CreateConfirmDialog(IObjectResolver resolver)
        {
            var dialog = Object.Instantiate(_config.ConfirmDialogPrefab, _canvas.transform, false);
            dialog.Attach(_config, resolver.Resolve<Controls>(), resolver.Resolve<Tooltip>());
            return dialog;
        }

        private MessageDialog CreateMessageDialog(IObjectResolver resolver)
        {
            var dialog = Object.Instantiate(_config.MessageDialogPrefab, _canvas.transform, false);
            dialog.Attach(_config, resolver.Resolve<Controls>(), resolver.Resolve<Tooltip>(), resolver.Resolve<IFolderOpener>(), resolver.Resolve<IGameExit>(), resolver.Resolve<SaveMessageText>());
            return dialog;
        }

        private BottomBarView CreateBottomBar(IObjectResolver resolver)
        {
            var bar = Object.Instantiate(_config.BottomBarPrefab, _canvas.transform, false);
            // Under every window.
            bar.transform.SetAsFirstSibling();
            bar.Attach(_config, resolver.Resolve<SlotLooks>(), resolver.Resolve<Tooltip>(), resolver.Resolve<ItemTooltip>(), resolver.Resolve<SkillTooltip>(), resolver.Resolve<UiDrag>());
            return bar;
        }

        private GroupPanelView CreateGroupPanel(IObjectResolver resolver)
        {
            // Resolved first, so the panel goes under the bar too.
            var bar = resolver.Resolve<BottomBarView>();
            var panel = Object.Instantiate(_config.GroupPanelPrefab, _canvas.transform, false);
            panel.transform.SetAsFirstSibling();
            panel.Attach(_config, resolver.Resolve<ContentAssetIndex>(), resolver.Resolve<ContentFacts>(), resolver.Resolve<Tooltip>(), ((RectTransform)bar.transform).rect.height);
            return panel;
        }

        /// <summary>The building's or the passage's name at the pointer, owned by an empty rect of its own on the canvas (it takes no pointer).</summary>
        private BuildingTip CreateBuildingTip(IObjectResolver resolver)
        {
            var owner = new GameObject("BuildingTip", typeof(RectTransform));
            owner.layer = _canvas.gameObject.layer;
            owner.transform.SetParent(_canvas.transform, false);
            return new BuildingTip(resolver.Resolve<World>(), resolver.Resolve<HoveredBuilding>(), resolver.Resolve<HoveredPassage>(), resolver.Resolve<Selection>(), resolver.Resolve<ContentAssetIndex>(), resolver.Resolve<SendableLocations>(), resolver.Resolve<KeyCounts>(), resolver.Resolve<Tooltip>(), _config, (RectTransform)owner.transform);
        }

        private StatisticsView CreateStatistics(IObjectResolver resolver)
        {
            var statistics = Object.Instantiate(_config.StatisticsPrefab, _canvas.transform, false);
            // Under every window.
            statistics.transform.SetAsFirstSibling();
            statistics.Attach(_config);
            return statistics;
        }

        private QuestPlateView CreateQuestPlate(IObjectResolver resolver)
        {
            var plate = Object.Instantiate(_config.QuestPlatePrefab, _canvas.transform, false);
            // Under every window.
            plate.transform.SetAsFirstSibling();
            plate.Attach(_config);
            return plate;
        }

        private TopBarView CreateTopBar(IObjectResolver resolver)
        {
            var top = Object.Instantiate(_config.TopBarPrefab, _canvas.transform, false);
            // Under every window.
            top.transform.SetAsFirstSibling();
            top.Attach(_config, resolver.Resolve<Tooltip>());
            return top;
        }
    }
}
