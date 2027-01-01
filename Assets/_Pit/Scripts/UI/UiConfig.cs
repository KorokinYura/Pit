using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Menu;
using Pit.UI.NewGame;
using Pit.UI.Statistics;
using Pit.UI.TopBar;
using Pit.UI.Training;
using Pit.UI.Village;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

namespace Pit.UI
{
    /// <summary>
    /// Every look-and-feel value of the UI and its prefabs. Sizes are in art pixels (canvas units); the canvas draws each
    /// as a whole number of screen pixels (<see cref="Common.UiScale"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/UI Config")]
    public sealed class UiConfig : ScriptableObject, IItemNameColors
    {
        [Header("Scale and text")]
        [Tooltip("The UI is drawn at the largest whole scale at which the screen is at least this many pixels times it tall, at least 1.")]
        [Min(1)]
        public int ReferenceHeight;
        [Tooltip("The pixel font the prefabs' texts are built with: a point-sampled bitmap font asset at its native size. A test checks the prefabs against it; nothing reads it at run time.")]
        public TMP_FontAsset Font = null!;
        [Tooltip("The font's native size: the prefabs' texts are built with it or a whole multiple of it, else its pixels blur. A test checks the prefabs against it; nothing reads it at run time.")]
        [Min(1)]
        public int TextSize;

        [Header("Text colors")]
        public Color TextColor;
        [Tooltip("A window's title.")]
        public Color TitleColor;
        [Tooltip("Bright: stack counts, the page number, health and mana values.")]
        public Color DigitColor;
        [Tooltip("Muted: a slot's hotkey digit.")]
        public Color HotkeyColor;
        [Tooltip("Muted: a group's place in the groups window, a disabled button's label, a text field's hint.")]
        public Color DisabledTextColor;
        [Tooltip("What a character doesn't have (an unmet need), a loss or a refusal.")]
        public Color WarningColor;
        [Tooltip("A chosen option's label (a settings choice, the chosen settings category).")]
        public Color ChosenColor;
        [Tooltip("An enhancement that succeeded.")]
        public Color SuccessColor;
        [Tooltip("Dark: the ring round a slot's digits, which keeps them readable on a bright icon.")]
        public Color TextShadowColor;
        [Tooltip("An item's name by rarity, indexed by the rarity value divided by 10 (common first); apart from the slots' RarityColors.")]
        public Color[] RarityNameColors = new Color[0];
        [Tooltip("The description line of an item's card and of a skill's tooltip: a little dimmer than the text.")]
        public Color DescriptionColor;

        [Tooltip("An item's name on its card and in its tooltip, whatever its rarity (Yura, 2026-12-21); the rarity shows only in the slot's frame.")]
        public Color ItemNameColor;
        [Tooltip("An item card's kind line (\"One-handed sword · Rank 1\") and the hover tooltip's type at an item's name's right; muted.")]
        public Color ItemKindColor;
        [Tooltip("An item's enhancement: the +N before its name, the enhancement's part of a stat (\"(6 +3)\") (Yura, 2026-12-21: one color).")]
        public Color EnhancementColor;
        [Tooltip("An item card's price line.")]
        public Color PriceColor;
        [Tooltip("An item card's hints: what a right click or a Shift+click does; muted.")]
        public Color HintColor;

        [Tooltip("An item card's set block: a set piece its owner wears, a step it reaches (Yura's reference, 2026-12-20).")]
        public Color SetLitColor;
        [Tooltip("An item card's set block: a set piece not worn, a step not reached; dimmer than the text.")]
        public Color SetDimColor;
        [Tooltip("What a skill or an item gives, by the kind of its lines (Yura, 2026-12-25 and 26); a description is in DescriptionColor, what a skill needs in TextColor.")]
        public LineColors LineColors;

        [Tooltip("Behind the selected part of a text field's text; translucent.")]
        public Color SelectionColor;

        [Header("Buttons")]
        [Tooltip("How far a text button's label goes down with the pressed button.")]
        public float PressedLabelDrop;

        [Header("Slots")]
        [Tooltip("An item slot's background by rarity, indexed by the rarity value divided by 10 (common first).")]
        public Color[] RarityColors = new Color[0];
        public SkillRoleColors SkillRoleColors;
        [Tooltip("An empty slot's background.")]
        public Color EmptySlotColor;
        [Tooltip("The dark part over a slot whose skill cools down; translucent.")]
        public Color CooldownColor;
        [Tooltip("Over a dead character's portrait; translucent.")]
        public Color DimColor;
        [Tooltip("Over a slot that can't be used (SlotLook.IsDimmed); translucent, lighter than DimColor, since its icon is drawn grey too.")]
        public Color DimmedSlotColor;
        [Tooltip("The icon and background of a slot that can't be used: drawn grey, so it reads apart from a cooldown's dark sweep; GreyIcon.shader.")]
        public Material DimmedIconMaterial = null!;
        [Tooltip("Seconds of one lap of the light running round a looped slot; all looped slots run in phase.")]
        [Min(0.1f)]
        public float LoopLapSeconds;

        [Header("Bottom bar")]
        [Tooltip("The skill bar slots shown at once: one page.")]
        [Min(1)]
        public int SlotsPerPage;
        [Tooltip("How long the reason of a refused action shows, in seconds.")]
        public float RejectionSeconds;
        [Tooltip("The distance from the bar to the line over it (that reason or the seconds left), and between the two.")]
        [FormerlySerializedAs("RejectionGap")]
        public float LineGap;
        [Tooltip("How long the seconds left of a skill that isn't ready show after a click on its slot, in seconds.")]
        public float CooldownMessageSeconds;
        public BottomBarView BottomBarPrefab = null!;
        public Tooltip TooltipPrefab = null!;

        [Header("Main menu")]
        public MenuView MenuPrefab = null!;
        [Tooltip("A new game's creation screen.")]
        public NewGameView NewGamePrefab = null!;
        [Tooltip("The main menu's and the creation screen's background.")]
        public Color MenuBackgroundColor;
        [Tooltip("A page or a question of the main menu takes no clicks for this many seconds after it appears, so that a double click doesn't press what the first click brought; nor do an NPC's Take and Claim when what it talks about changes.")]
        [Min(0f)]
        public float MenuClickDelaySeconds;

        [Header("Dragging and popups")]
        public DragIcon DragIconPrefab = null!;
        public ItemCard ItemCardPrefab = null!;
        public ConfirmDialog ConfirmDialogPrefab = null!;
        [Tooltip("Over the whole screen, under the confirmation dialog and the save message; translucent.")]
        public Color ModalShadeColor;
        [Tooltip("The save message: what a load or a save did with the save file (decision 68).")]
        public MessageDialog MessageDialogPrefab = null!;
        [Tooltip("The save message's warning rows shown at once, scrolled by whole rows (manifest message.warnings.rows); only these rows have views.")]
        [Min(1)]
        public int MessageWarningRows = 4;
        [Tooltip("A failed save's reason is cut at this many lines with an ellipsis, whole in its tooltip (manifest message.note.reasonRows).")]
        [Min(1)]
        public int MessageReasonRows = 3;

        [Header("Stats")]
        [Tooltip("The stats as the interface names and writes them, in the order it lists them; one that isn't here isn't shown.")]
        public StatLine[] StatLines = new StatLine[0];
        [Tooltip("The heal threshold's slider and the mana threshold's move by this many percent.")]
        [Min(1)]
        [FormerlySerializedAs("HealThresholdStep")]
        public int ThresholdStep = 1;
        [Tooltip("The search distance's slider moves by this many world units.")]
        [Min(0.01f)]
        public float SearchRadiusStep = 0.1f;

        [Header("Group panel")]
        [Tooltip("The panel's width.")]
        public float GroupPanelWidth;
        [Tooltip("The distance to the screen's edges and the bottom bar.")]
        public float GroupPanelMargin;
        [Tooltip("A member under manual control is attacked: how long its mark is bright, and how long dark, in seconds of real time; all marks blink together.")]
        [Min(0.1f)]
        public float AttackedBlinkSeconds;
        [Tooltip("The distance between two groups.")]
        public float GroupEntrySpacing;
        [Tooltip("The most effect icons beside a member; the others are counted after them.")]
        [Min(1)]
        public int MaxEffectIcons;
        [Tooltip("From one effect icon to the next.")]
        public float EffectIconPitch;
        /// <summary>The room right of the panel for a member's effects: the icons, and two more for the number of the others.</summary>
        public float GroupEffectsWidth => (MaxEffectIcons + 2) * EffectIconPitch;

        public GroupPanelView GroupPanelPrefab = null!;

        [Header("Top bar")]
        [Tooltip("The gold, the characters and the settings gear, at the top of the screen, under every window.")]
        public TopBarView TopBarPrefab = null!;

        [Header("Training")]
        [Tooltip("The quest plate in the top right corner, under every window, while the training lasts.")]
        public QuestPlateView QuestPlatePrefab = null!;
        [Tooltip("Where a free window first opens during the training, as FreeWindowFirstPlace: under the tallest quest plate.")]
        public Vector2 TrainingWindowFirstPlace;
        [Tooltip("One per training quest, in the chain's order: the controls the quest plate shows and the windows that come with it. A window no step names is there from the start.")]
        public TrainingStep[] TrainingSteps = null!;
        [Tooltip("The control the plate shows when the step is done, or none is taken: talking to who gives the next.")]
        public TrainingControl TalkControl = null!;
        [Tooltip("The control the plate shows when a step no NPC gave is done: the window it is claimed in.")]
        public TrainingControl ClaimControl = null!;
        [Tooltip("While the selected character is on autobattle, in place of the controls that need manual control; not where a step names this action itself.")]
        public TrainingControl AutobattleOffControl = null!;
        [Tooltip("In place of every control while nobody in the watched group lives: how to bring it back.")]
        public TrainingControl RejoinControl = null!;

        [Header("Statistics")]
        [Tooltip("The frame rate and the statistics in the top right corner, under every window.")]
        public StatisticsView StatisticsPrefab = null!;
        [Tooltip("The mean frame time is over this many seconds, and the numbers are written this often.")]
        [Min(0.1f)]
        public float StatisticsRefreshSeconds = 0.5f;
        [Tooltip("The worst frame is the slowest of this many last seconds.")]
        [Min(0.1f)]
        public float StatisticsWorstSeconds = 3f;
        [Tooltip("Behind the graph of the frame times; translucent.")]
        public Color StatisticsGroundColor = new Color(0.03529412f, 0.02745098f, 0.078431375f, 0.6f);

        [Header("Tooltip")]
        [Tooltip("A longer text wraps.")]
        public float TooltipTextWidth;
        [Tooltip("The item card's: a longer text wraps; every shipped item's kind line fits in one line (a test checks it).")]
        public float ItemCardTextWidth;
        [Tooltip("The distance to what it stands over.")]
        public float TooltipGap;
        [Tooltip("A tooltip at the pointer (a building's name in the village): its top left this far right of and below the pointer.")]
        public Vector2 PointerTipOffset;

        [Header("Village")]
        [Tooltip("What the interface calls each building with a window, as its tooltip names it.")]
        public BuildingName[] BuildingNames = new BuildingName[0];

        [Header("Windows")]
        [Tooltip("One prefab per window id.")]
        public WindowPrefab[] WindowPrefabs = new WindowPrefab[0];
        [Tooltip("A window may be pushed off the screen until only this width of its title, the close button aside, is left to take it back by.")]
        [Min(1)]
        public int WindowHandleWidth;
        [Tooltip("How far right of and below the newest character window another one opens.")]
        [Min(0)]
        public int WindowCascade;
        [Tooltip("How much higher than the chosen tab the others stand on the panel's edge, in art pixels (manifest window.tabs.overlap).")]
        [Min(0)]
        public int TabLift = 1;

        [Header("Stash window")]
        [Tooltip("The stash grid's slots in a row (manifest stash.columns); the window's prefab is laid out for it.")]
        [Min(1)]
        public int StashColumns = 9;
        [Tooltip("The stash grid's rows shown at once, scrolled by whole rows (manifest stash.rows); only these rows have slot views.")]
        [Min(1)]
        public int StashRows = 9;
        [Tooltip("Where the stash window first opens: its top left corner from the canvas's top left, right of the group panel and under the top bar (manifest stash.firstPlace).")]
        public Vector2 StashFirstPlace;

        [Header("Quests window")]
        [Tooltip("Where a free window (the quests window) first opens: its top right corner from the canvas's top right, under the top bar (manifest quests.firstPlace).")]
        public Vector2 FreeWindowFirstPlace;
        [Tooltip("The quests list's rows shown at once, scrolled by whole rows (manifest quests.list.rows); only these rows have views.")]
        [Min(1)]
        public int QuestRows = 11;

        [Header("Wiki window")]
        [Tooltip("A name that leads to an open entry (manifest wiki.link); under the pointer it has the chosen color.")]
        public Color LinkColor;
        [Tooltip("The enemies list's rows shown at once, scrolled by whole rows (manifest wiki.enemies.list.rows); only these rows have views.")]
        [Min(1)]
        public int WikiEnemyRows = 15;
        [Tooltip("The items list's rows shown at once, scrolled by whole rows (manifest wiki.items.list.rows); only these rows have views.")]
        [Min(1)]
        public int WikiItemRows = 11;

        [Header("Forge window")]
        [Tooltip("The forge's recipe list's rows shown at once, scrolled by whole rows (manifest forge.craft.list.rows); only these rows have views.")]
        [Min(1)]
        public int RecipeRows = 11;
        [Tooltip("A craft's count at most: the count field, its arrows and Max stop there (decision 41); the field takes as many digits.")]
        [Range(1, 999)]
        public int CraftCountMax = 999;
        [Tooltip("The Dismantle tab's grid's slots in a row (manifest forge.dismantle.grid.columns); the window's prefab is laid out for it.")]
        [Min(1)]
        public int DismantleGridColumns = 7;
        [Tooltip("The Dismantle tab's grid's rows shown at once, scrolled by whole rows (manifest forge.dismantle.grid.rows); only these rows have slot views.")]
        [Min(1)]
        public int DismantleGridRows = 7;
        [Tooltip("The Dismantle list's slots in a row (manifest forge.dismantle.list.columns).")]
        [Min(1)]
        public int DismantleListColumns = 4;
        [Tooltip("The Dismantle list's rows shown at once, scrolled by whole rows (manifest forge.dismantle.list.rows); only these rows have slot views.")]
        [Min(1)]
        public int DismantleListRows = 6;
        [Tooltip("The Dismantle list's lines at most, a stash slot each; scrolled (decision 42).")]
        [Range(1, 999)]
        public int DismantleListCapacity = 100;

        [Header("Tavern window")]
        [Tooltip("The tavern's class list's rows shown at once, scrolled by whole rows (manifest tavern.classes.list.rows); only these rows have views.")]
        [Min(1)]
        public int ClassRows = 3;
        [Tooltip("The tavern's Looks list's rows shown at once, scrolled by whole rows (manifest tavern.hub.list.rows); only these rows have views.")]
        [Min(1)]
        public int TavernRows = 5;

        [Header("Shop window")]
        [Tooltip("The shop's left grid's slots in a row (manifest shop.grid.columns); the window's prefab is laid out for it.")]
        [Min(1)]
        public int ShopGridColumns = 6;
        [Tooltip("The shop's left grid's rows shown at once, scrolled by whole rows (manifest shop.grid.rows); only these rows have slot views.")]
        [Min(1)]
        public int ShopGridRows = 7;
        [Tooltip("The shop list's slots in a row (manifest shop.list.columns).")]
        [Min(1)]
        public int ShopListColumns = 4;
        [Tooltip("The shop list's rows shown at once, scrolled by whole rows (manifest shop.list.rows); only these rows have slot views.")]
        [Min(1)]
        public int ShopListRows = 7;
        [Tooltip("A shop tab's list's lines at most, on Buy and Sell (Buyback holds BuybackCapacity); scrolled (decision 25).")]
        [Range(1, 999)]
        public int ShopListCapacity = 100;

        [Header("Groups window")]
        [Tooltip("A group's or a character's name in characters (the shop's Into field fits that many); the simulation may hold fewer of those that take several bytes.")]
        [Min(1)]
        [FormerlySerializedAs("GroupNameMaxLength")]
        public int NameMaxLength;

        /// <summary>A building's name; empty for one without (a test checks every kind has one).</summary>
        public string NameOf(BuildingKind building)
        {
            foreach (var entry in BuildingNames)
            {
                if (entry.Building == building)
                {
                    return entry.Name;
                }
            }

            return "";
        }

        /// <summary>A stat's name in <see cref="StatLines"/>; empty for a stat they leave out.</summary>
        public string NameOf(StatType stat)
        {
            foreach (var line in StatLines)
            {
                if (line.Stat == stat)
                {
                    return line.Name;
                }
            }

            return "";
        }

        /// <summary>An item slot's background by its rarity.</summary>
        public Color ColorOf(ItemRarity rarity)
        {
            return RarityColors[IndexOf(rarity)];
        }

        /// <summary>An item's name color by its rarity.</summary>
        public Color NameColorOf(ItemRarity rarity)
        {
            return RarityNameColors[IndexOf(rarity)];
        }

        /// <summary>A rarity's place in <see cref="RarityColors"/> and <see cref="RarityNameColors"/>: its value divided by 10.</summary>
        public int IndexOf(ItemRarity rarity)
        {
            return (int)rarity / 10;
        }
    }
}
