using System;
using System.Linq;
using System.Text.RegularExpressions;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.UI;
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
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped group panel over a test world where nobody decides anything and many characters may be active. The
    /// sender only writes down what it was asked. A throw while building disposes what was built.
    /// </summary>
    public sealed class GroupPanelStage : IDisposable
    {
        private readonly PresentationRig? _rig;
        private readonly Bodies? _bodies;
        // The roster's own: the tests write the world between ticks.
        private readonly WrittenWorldClock _rosterClock = null!;
        private FieldCurtain? _curtain;
        private SwitchFade? _fade;
        private float _now;
        private int _hired;

        /// <param name="hasWindows">The shipped windows can be opened.</param>
        /// <param name="hasEnhancement">So can the enhancement window.</param>
        /// <param name="catalog">The content the UI shows; null for the shipped catalog.</param>
        /// <param name="content">The simulation's content; null for the test content.</param>
        /// <param name="startLocation">Where a new game begins, the only open location; null for every location open.</param>
        public GroupPanelStage(bool hasWindows = false, bool hasEnhancement = false, ContentCatalog? catalog = null, ContentDefinitions? content = null, string? startLocation = null)
        {
            Sim = new SimTestWorld(content, decisions: false, ticks: 1, startLocation: startLocation);
            try
            {
                Sim.SetSingleton(new ActiveCharacterLimit { Value = 100 });
                Ui = new UiStage(Sim.World);
                Watched = new WatchedLocation(Sim.World);
                Selection = new Selection(Sim.World, Watched, new CharacterPlace(Sim.World), new CharacterHealth(Sim.World));
                Assets = new ContentAssetIndex(catalog != null ? catalog : new ShippedContent().LoadCatalog());
                Locations = new SendableLocations(Sim.World, Assets);
                Clock = new TickClock(Sim.World);
                _rosterClock = new WrittenWorldClock(Sim);
                Roster = new CharacterReads(Sim.World).CreateRoster(Assets, _rosterClock.Clock, new ShippedPresentation().LoadConfig(), Load);
                Quests = new QuestsReader(Sim.World, Assets);
                NpcQuests = new NpcQuests(Quests, Assets);
                Talk = new NpcTalk(Sim.World, Watched, new TalkReach(Sim.World));
                _rig = new PresentationRig(Settings);
                var projection = new IsoProjection(_rig.Scene);
                var units = _rig.CreateUnitViews(Sim, Watched, Clock, projection, out _bodies);
                BarOrders = new CharacterOrders(Sim.World, Orders, Watched);
                var pointer = new WorldPointer(_rig.Scene, projection, Watched, units);
                Aiming = new Aiming(Sim.World, Watched, Selection, BarOrders, Controls, pointer, _rig.Config);
                Rejections = new Rejections(Sim.World, Clock);
                var strike = new AimedStrike(Aiming, new AimedPlaceReader(Sim.World, Watched, units, projection, pointer, Aiming), new AimedUnitReader(Sim.World, Watched, pointer, Aiming), BarOrders, Rejections);
                Camera = new CameraRig(_rig.Scene, _rig.Config, Selection, units, Watched, projection, _rig.Assets);
                Parts = new UiParts(Ui, Assets, Controls, Selection);
                View = Object.Instantiate(Ui.Config.GroupPanelPrefab, Ui.Canvas.transform, false);
                View.Attach(Ui.Config, Assets, Parts.Facts, Tooltip, BarHeight);
                TopBar = Object.Instantiate(Ui.Config.TopBarPrefab, Ui.Canvas.transform, false);
                TopBar.Attach(Ui.Config, Tooltip);
                Focus = new RosterFocus(Sim.World, Roster, Watched, Selection, Camera, Orders);
                HealEdits = new HealThresholdEdits(CharacterOrders);
                ManaEdits = new ManaThresholdEdits(CharacterOrders);
                SearchEdits = new SearchRadiusEdits(CharacterOrders);
                Reorders = new GroupReorders(GroupOrders, Roster, Clock);
                Stash = new StashReader(Sim.World);
                ItemCategories = new ItemCategories(Assets);
                StashOrder = new StashOrder(Assets, ItemCategories);
                ItemOrders = new ItemOrders(Sim.World, Clock, Items);
                BagUse = new BagUse(new CharacterReads(Sim.World).CreateBar(Selection, Parts.Looks, Assets, Roster), Selection, Aiming, BarOrders, Assets, Rejections);
                WikiFacts = new WikiFacts(Sim.World, Assets);
                Wiki = new WikiKnowledge(Sim.World, WikiFacts, Parts.KnownRecipes, Locations, Quests);
                if (hasWindows)
                {
                    Ui.UseShippedWindows();
                    // The enhancement window last: without it the others are shipped.
                    var shipped = new IWindowFactory[] { CreateGroupsFactory(Ui), CreateInventoryFactory(), CreateSkillsFactory(), CreateStatsFactory(), CreateStashFactory(), CreateShopFactory(), CreateQuestsFactory(), CreateNpcFactory(), CreateForgeFactory(), CreateTavernFactory(), CreateSettingsFactory(), CreateWikiFactory(), CreateEnhancementFactory() };
                    Windows = Ui.CreateStack(shipped.Take(hasEnhancement ? shipped.Length : shipped.Length - 1).ToArray());
                }
                else
                {
                    Windows = Ui.CreateStack();
                }

                Talks = new NpcTalks(Talk, NpcQuests, Windows);
                TopBarController = new TopBarController(TopBar, Roster, Windows, Controls, Keys);
                Units = units;
                Statistics = Object.Instantiate(Ui.Config.StatisticsPrefab, Ui.Canvas.transform, false);
                Statistics.Attach(Ui.Config);
                StatisticsController = new StatisticsController(Statistics, Ui.Config, Settings, Counters, Watched, units, Screen, Load, new ViewDestroyer());
                Controller = new GroupPanelController(View, Roster, Quests, Watched, Selection, Locations, Focus, Orders, Windows, Controls, Keys, Aiming, strike);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public SimTestWorld Sim { get; }

        public UiStage Ui { get; } = null!;

        /// <summary>The bottom bar's height, as the panel is told.</summary>
        public float BarHeight => ((RectTransform)Ui.Config.BottomBarPrefab.transform).rect.height;

        /// <summary>The shipped content.</summary>
        public ContentAssetIndex Assets { get; } = null!;

        public WatchedLocation Watched { get; } = null!;

        public Selection Selection { get; } = null!;

        /// <summary>What a bottom bar over this stage orders through, sent to <see cref="Orders"/>.</summary>
        public CharacterOrders BarOrders { get; } = null!;

        public Aiming Aiming { get; } = null!;

        public CameraRig Camera { get; } = null!;

        public RosterReader Roster { get; } = null!;

        public SendableLocations Locations { get; } = null!;

        /// <summary>The quest log's one read, which the quests window and the panel's mark share.</summary>
        public QuestsReader Quests { get; } = null!;

        public NpcQuests NpcQuests { get; } = null!;

        /// <summary>What the wiki window shows as open.</summary>
        public WikiKnowledge Wiki { get; } = null!;

        private WikiFacts WikiFacts { get; } = null!;

        /// <summary>The newest talk with an NPC, which opens its window (<see cref="Talks"/>).</summary>
        public NpcTalk Talk { get; } = null!;

        public NpcTalks Talks { get; } = null!;

        public TickClock Clock { get; } = null!;

        public GroupReorders Reorders { get; } = null!;

        public UiParts Parts { get; } = null!;

        public Tooltip Tooltip => Parts.Tooltip;

        public GroupPanelView View { get; } = null!;

        public GroupPanelController Controller { get; } = null!;

        public TopBarView TopBar { get; } = null!;

        public TopBarController TopBarController { get; } = null!;

        /// <summary>The watched location's drawn units; a test syncs them.</summary>
        public UnitViews Units { get; } = null!;

        public StatisticsView Statistics { get; } = null!;

        /// <summary>Refreshed by the tests of it and by <see cref="CreateLoop"/>'s frames only.</summary>
        public StatisticsController StatisticsController { get; } = null!;

        /// <summary>Of the last <see cref="CreatePlate"/>.</summary>
        public QuestPlateView Plate { get; private set; } = null!;

        public FakeCounters Counters { get; } = new FakeCounters();

        public KeyNames Keys { get; } = new KeyNames();

        public RosterFocus Focus { get; } = null!;

        public WindowStack Windows { get; } = null!;

        /// <summary>No key reaches it until it is started.</summary>
        public Controls Controls { get; } = new Controls();

        public RecordingCommandSender Orders { get; } = new RecordingCommandSender();

        /// <summary>What a creation screen of <see cref="CreateNewGame"/> sent.</summary>
        public RecordingNewGameSender NewGames { get; } = new RecordingNewGameSender();

        public RecordingGroupSender GroupOrders { get; } = new RecordingGroupSender();

        public RecordingItemSender Items { get; } = new RecordingItemSender();

        public RecordingShopSender Shops { get; } = new RecordingShopSender();

        public RecordingQuestSender QuestOrders { get; } = new RecordingQuestSender();

        public RecordingCraftSender CraftOrders { get; } = new RecordingCraftSender();

        public RecordingCharacterSender CharacterOrders { get; } = new RecordingCharacterSender();

        public HealThresholdEdits HealEdits { get; } = null!;

        public ManaThresholdEdits ManaEdits { get; } = null!;

        public SearchRadiusEdits SearchEdits { get; } = null!;

        public EnhancementChoice Choice { get; } = new EnhancementChoice();

        /// <summary>The stash's one read, which the stash window and the stash's enhancement window share.</summary>
        public StashReader Stash { get; } = null!;

        public StashOrder StashOrder { get; } = null!;

        /// <summary>The shop filter's categories, which the stash order and the shop window share.</summary>
        public ItemCategories ItemCategories { get; } = null!;

        /// <summary>Why commands were refused; the inventory says its own refusals there too. Synced by a stage with a bar.</summary>
        public Rejections Rejections { get; } = null!;

        /// <summary>The load's end, as SaveSession tells it; a test finishes it (no save session here).</summary>
        public LoadStatus Load { get; } = new LoadStatus();

        /// <summary>The game settings the settings window shows and changes and the drawings follow, as the tests build them.</summary>
        public GameSettings Settings { get; } = TestSettings.Make();

        /// <summary>Where the settings window saves them: no file.</summary>
        public RecordingSettingsStore SettingsStore { get; } = new RecordingSettingsStore();

        /// <summary>The built game's window (not the editor's), as the settings window's Screen line sees it.</summary>
        public FakeScreen Screen { get; } = new FakeScreen(UnityEngine.FullScreenMode.FullScreenWindow);

        /// <summary>The settings window's category last shown.</summary>
        public SettingsPage Page { get; } = new SettingsPage();

        /// <summary>Save and quit's way out: it quits nothing.</summary>
        public RecordingGameExit Exit { get; } = new RecordingGameExit();

        /// <summary>The settings window's lines, over <see cref="Settings"/> and the defaults.</summary>
        public SettingsCatalog Catalog { get; private set; } = null!;

        /// <summary>The windows' item orders, sent to <see cref="Items"/>.</summary>
        public ItemOrders ItemOrders { get; private set; } = null!;

        /// <summary>The uses of the inventory windows' consumables, sent to <see cref="Orders"/>.</summary>
        public BagUse BagUse { get; } = null!;

        /// <summary>The groups the panel shows, in order.</summary>
        public GroupEntryView[] Shown => View.Groups.Where(group => group.gameObject.activeSelf).ToArray();

        /// <summary>The members an entry shows, in order.</summary>
        public MemberEntryView[] MembersOf(GroupEntryView group)
        {
            return group.Members.Where(member => member.gameObject.activeSelf).ToArray();
        }

        /// <summary>A group of new warriors in the hub, or sent to a location.</summary>
        public Entity CreateGroup(int members, string? location = null)
        {
            var group = Sim.CreateGroup(Enumerable.Range(0, members).Select(_ => Sim.Hire($"hero{_hired++}", "warrior")).ToArray());
            if (location != null)
            {
                Sim.SendGroup(group, location);
            }

            return group;
        }

        public Entity Member(Entity group, int index)
        {
            return Sim.EntityManager.GetBuffer<GroupMemberEntry>(group, true)[index].Character;
        }

        /// <summary>A buff or a debuff on a character out in a location, after those it has, as if it was just put on it at that strength, its damage over time by hits of so much.</summary>
        public void AddEffect(Entity character, string key, int ticks, int powerPercent = 100, int hitDamage = 0)
        {
            Sim.EntityManager.GetBuffer<ActiveEffect>(character).Add(new ActiveEffect { EffectId = new ContentId(key), RemainingTicks = ticks, Level = 1, PowerPercent = powerPercent, HitDamage = PointReads.Hundredths(hitDamage) });
        }

        /// <summary>One frame, with a new tick for the roster: what is watched and selected, the roster, the quests, the waiting reorders, the open windows, the panel, the top bar, then what goes with what it came from.</summary>
        public void Refresh()
        {
            _rosterClock.ObserveWritten();
            RunFrame();
        }

        /// <summary>As <see cref="Refresh"/>, but as in the game: the roster has a new tick only if the simulation ticked since the last frame.</summary>
        public void RefreshOnRealTicks()
        {
            _rosterClock.Observe();
            RunFrame();
        }

        /// <summary>The roster alone, read as in a frame with a new tick.</summary>
        public void ReadRosterOnNewTick()
        {
            _rosterClock.ObserveWritten();
            Roster.Read();
        }

        private void RunFrame()
        {
            _now += 1f;
            Watched.Refresh();
            Clock.Observe(_now);
            HealEdits.Send(Clock.Tick);
            ManaEdits.Send(Clock.Tick);
            SearchEdits.Send(Clock.Tick);
            Selection.Sync();
            Camera.Sync();
            Roster.Read();
            Quests.Read();
            Reorders.Sync();
            Talks.Sync();
            Parts.KnownRecipes.Read();
            Windows.Refresh(_now);
            Controller.Refresh(_now);
            TopBarController.Refresh();
            Parts.Sync();
        }

        /// <summary>The shipped quest plate, attached and hidden, with its steps.</summary>
        /// <param name="bar">Says whether the character is on autobattle.</param>
        public QuestPlateController CreatePlate(BottomBarReader bar)
        {
            Plate = Object.Instantiate(Ui.Config.QuestPlatePrefab, Ui.Canvas.transform, false);
            Plate.Attach(Ui.Config);
            return new QuestPlateController(Plate, Statistics, new TrainingProgress(Quests), Roster, Watched, bar, new StashCounts(Sim.World), Controls, Keys, Assets, Ui.Config);
        }

        /// <summary>The UI's frames, over this stage's windows, a bar and its aiming.</summary>
        public UiLoop CreateLoop(BottomBarController bar, Aiming aiming)
        {
            return new UiLoop(new UiScale(Ui.Config, Ui.Scaler), Controls, Reorders, Quests, Windows, Controller, TopBarController, bar, Parts.Drag, Parts.Confirm, aiming, Parts.Card, new CharacterWindowKeys(Controls, Selection, Windows), Parts.Facts, CreateBuildingTip(new HoveredPassage()), CreateNewGame(), new LoadCurtain(Load, Ui.Canvas), Talks, Parts.Message, Parts.Messages, Parts.SelectedSets, Parts.KnownRecipes, Parts.ItemTooltip, StatisticsController, CreatePlate(new CharacterReads(Sim.World).CreateBar(Selection, Parts.Looks, Assets, Roster)));
        }

        /// <summary>The fade between places, which the creation screen waits for; it runs only while a test syncs it.</summary>
        public SwitchFade Fade
        {
            get
            {
                _curtain ??= new FieldCurtain(_rig!.Scene, _rig.Destroyer, new FakeCameraRenderer());
                return _fade ??= new SwitchFade(Sim.World, Watched, _curtain, _rig!.Config);
            }
        }

        /// <summary>The field's config, a copy of this stage's own.</summary>
        public PresentationConfig FieldConfig => _rig!.Config;

        /// <summary>A new game's creation screen, over this stage's load, roster, view, windows and save notices; what it sends goes to <see cref="NewGames"/>.</summary>
        public NewGameScreen CreateNewGame()
        {
            var factory = new NewGameFactory(Sim.World, Roster, Clock, NewGames, Exit, Rejections, Assets, Ui.Config, _rig!.Config, CreateStyler(), Parts.Looks, Tooltip, Parts.SkillTooltip, Windows);
            return new NewGameScreen(Load, Roster, Watched, Locations, Controls, Parts.Notices, Windows, Fade, factory, new ViewDestroyer());
        }

        /// <summary>The name at the pointer of this passage, with no building hovered, on this stage's canvas.</summary>
        public BuildingTip CreateBuildingTip(HoveredPassage passage)
        {
            var owner = new GameObject("BuildingTip", typeof(RectTransform));
            owner.transform.SetParent(Ui.Canvas.transform, false);
            return new BuildingTip(Sim.World, new HoveredBuilding(), passage, Selection, Assets, Locations, new KeyCounts(Sim.World, Locations), Parts.Tooltip, Ui.Config, (RectTransform)owner.transform);
        }

        /// <summary>The groups window's factory over this world, for a UI's windows.</summary>
        public GroupsWindowFactory CreateGroupsFactory(UiStage ui)
        {
            return new GroupsWindowFactory(Sim.World, Roster, Focus, Reorders, Locations, new KeyCounts(Sim.World, Locations), Orders, GroupOrders, ui.Config, Tooltip, Parts.Drag, Parts.Confirm);
        }

        private SettingsWindowFactory CreateSettingsFactory()
        {
            Catalog = new SettingsCatalog(Settings, new SettingsDefaults(TestSettings.Make()), Screen);
            return new SettingsWindowFactory(Catalog, Page, Settings, SettingsStore, Exit, Load, Roster, Ui.Config, Tooltip);
        }

        private UnitStyler CreateStyler()
        {
            return new UnitStyler(Assets, _rig!.CreateUnitViewFactory(), _rig.Looks, _rig.Layers, new HeldSet(Assets));
        }

        private TavernWindowFactory CreateTavernFactory()
        {
            return new TavernWindowFactory(Sim.World, Roster, Clock, Orders, CharacterOrders, Rejections, Assets, Watched, Ui.Config, _rig!.Config, CreateStyler(), Tooltip, Parts.Confirm);
        }

        private InventoryWindowFactory CreateInventoryFactory()
        {
            return new InventoryWindowFactory(Sim.World, Roster, new HandOverReach(Sim.World, new CharacterPlace(Sim.World), new CharacterHealth(Sim.World)), Clock, CreateStyler(), _rig!.Config, Ui.Config, Assets, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.Drag, Parts.Card, ItemOrders, BagUse, Choice, Stash, Rejections, Controls);
        }

        private EnhancementWindowFactory CreateEnhancementFactory()
        {
            return new EnhancementWindowFactory(Sim.World, Roster, Clock, Ui.Config, Assets, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.ItemText, Parts.Drag, Parts.Confirm, ItemOrders, Choice, Stash);
        }

        private StashWindowFactory CreateStashFactory()
        {
            return new StashWindowFactory(Stash, StashOrder, Watched, Selection, Roster, ItemOrders, Assets, Ui.Config, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.Drag, Parts.Card, Choice, Controls);
        }

        private ShopWindowFactory CreateShopFactory()
        {
            return new ShopWindowFactory(new ShopReader(Sim.World, Assets), Stash, StashOrder, ItemCategories, Watched, Selection, Roster, Shops, Rejections, Ui.Config, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.ItemText, Parts.Card, Controls);
        }

        private QuestsWindowFactory CreateQuestsFactory()
        {
            return new QuestsWindowFactory(Quests, Clock, QuestOrders, Rejections, Ui.Config, Assets, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.Card, Parts.Confirm);
        }

        private WikiWindowFactory CreateWikiFactory()
        {
            return new WikiWindowFactory(WikiFacts, Wiki, new EnemyNumbersReader(Sim.World), Ui.Config, Assets, ItemCategories, Parts.ItemText, Parts.Looks, Tooltip, Parts.ItemTooltip);
        }

        private NpcWindowFactory CreateNpcFactory()
        {
            return new NpcWindowFactory(Talk, NpcQuests, Clock, QuestOrders, Rejections, Ui.Config, Assets, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.Card);
        }

        private ForgeWindowFactory CreateForgeFactory()
        {
            return new ForgeWindowFactory(Sim.World, new StashCounts(Sim.World), Stash, StashOrder, Clock, CraftOrders, Items, Rejections, Assets, ItemCategories, Watched, Ui.Config, Parts.Looks, Tooltip, Parts.ItemTooltip, Parts.ItemText, Parts.Card, Parts.Confirm, Parts.KnownRecipes);
        }

        private SkillsWindowFactory CreateSkillsFactory()
        {
            return new SkillsWindowFactory(Sim.World, Roster, new StashCounts(Sim.World), Clock, CharacterOrders, Ui.Config, Assets, Parts.Looks, Tooltip, Parts.SkillTooltip, Parts.SkillNeeds, Parts.Drag);
        }

        private StatsWindowFactory CreateStatsFactory()
        {
            return new StatsWindowFactory(Sim.World, Roster, Clock, HealEdits, ManaEdits, SearchEdits, CharacterOrders, Ui.Config, Parts.Facts, Tooltip);
        }

        /// <summary>A character's window, opened or brought to the front, and the frame that fills it: its view.</summary>
        public T Open<T>(WindowId id, Entity character) where T : Component
        {
            Refresh();
            Windows.Open(id, character);
            Refresh();
            return Windows.Layer.GetChild(Windows.Layer.childCount - 1).GetComponent<T>();
        }

        public void Click(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
        }

        /// <summary>A right click; the second of a double click with a count of 2, as the input module counts them.</summary>
        public void RightClick(Component target, int clickCount = 1)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null) { button = PointerEventData.InputButton.Right, clickCount = clickCount }, ExecuteEvents.pointerClickHandler);
        }

        public void Hover(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
        }

        /// <summary>The pointer leaves it.</summary>
        public void Leave(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
        }

        public void Dispose()
        {
            if (Controls.Actions != null)
            {
                // The generated Dispose destroys its asset as in play mode.
                LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
                Controls.Dispose();
            }

            StatisticsController?.Dispose();
            Windows?.Dispose();
            StashOrder?.Dispose();
            Ui?.Dispose();
            _bodies?.Dispose();
            _curtain?.Dispose();
            _rig?.Dispose();
            Sim.Dispose();
        }
    }
}
