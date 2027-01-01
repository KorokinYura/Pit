using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.DevTools
{
    /// <summary>
    /// The Debug window's content: the world's tools and the rejected commands on the left; on the right the selected
    /// character, its experience, every item of the content under the shop's filter tabs and search, and its bag. It tells
    /// <see cref="DebugController"/> what the player clicked and redraws what changed.
    /// </summary>
    public sealed class DebugView : MonoBehaviour, IViewReset
    {
        private const string TickWord = "Tick ";
        private const string SpeedSign = "x";
        private const string XpWord = "XP ";
        private const string HealthWord = "HP ";
        private const string ManaWord = "MP ";
        private const string OfSign = " / ";
        private const string DeadText = "HP: dead";

        public WindowView Frame = null!;
        public TMP_Text Status = null!;
        public TextButton QuickStart = null!;
        public HoverTip QuickStartTip = null!;
        [Tooltip("Completes the training and opens every location.")]
        public TextButton Training = null!;
        [Tooltip("One per DevToolsConfig.Speeds, in their order.")]
        public ChoiceButton[] Speeds = null!;
        [Tooltip("The speeds' words, in the buttons' order.")]
        public TMP_Text[] SpeedLabels = null!;
        public CountField Gold = null!;
        public TextButton AddGold = null!;
        public TextButton Kill = null!;
        public HoverTip KillTip = null!;
        public TextButton Heal = null!;
        public HoverTip HealTip = null!;
        [Tooltip("The rejected commands' rows, from the top; the first DevToolsConfig.RejectionCount are used.")]
        public MessageLine[] Rejections = null!;
        [Tooltip("Shown while no command was rejected yet.")]
        public TMP_Text NoRejections = null!;
        [Tooltip("The right column: the selected character's part.")]
        public RectTransform Character = null!;
        public TMP_Text CharacterName = null!;
        public FullNameTip NameTip = null!;
        [Tooltip("The class and the level, at the column's right edge.")]
        public TMP_Text ClassLevel = null!;
        public FullNameTip ClassLevelTip = null!;
        public TMP_Text Xp = null!;
        public TMP_Text Health = null!;
        [Tooltip("Under the health; empty for a dead character.")]
        public TMP_Text Mana = null!;
        [Tooltip("Shown in place of the five texts with nobody selected.")]
        public TMP_Text NoCharacter = null!;
        public CountField XpAmount = null!;
        public HoverTip XpTip = null!;
        public TextButton AddXp = null!;
        public HoverTip AddXpTip = null!;
        public TextButton NextLevel = null!;
        public HoverTip NextLevelTip = null!;
        [Tooltip("The filter's tabs, in ItemCategories.Row's order; no navigation.")]
        public ChoiceButton[] Filters = null!;
        [Tooltip("The tabs' glyphs, in the same order.")]
        public Image[] FilterGlyphs = null!;
        public HoverTip[] FilterTips = null!;
        [Tooltip("The categories' names, from the manifest's shop.filter.categories, in the same order.")]
        public string[] FilterNames = null!;
        [Tooltip("The chosen category's name, right of the tabs.")]
        public TMP_Text FilterLabel = null!;
        public SearchField Search = null!;
        [Tooltip("How many of an item one click gives.")]
        public CountField Count = null!;
        public PixelScroll ItemScroll = null!;
        [Tooltip("The items' slot, copied for each one shown at once.")]
        public ItemSlotView SlotTemplate = null!;
        [Tooltip("Columns of the items' grid, the manifest's debug.right.grid.")]
        public int ItemColumns;
        [Tooltip("The rows shown at once.")]
        public int ItemRows;
        [Tooltip("From slot to slot, in canvas units.")]
        public float SlotPitch;
        [Tooltip("Shown while no item is found.")]
        public TMP_Text NoItems = null!;
        public PixelScroll BagScroll = null!;
        [Tooltip("A bag's line, copied for each one shown at once.")]
        public MessageLine BagTemplate = null!;
        [Tooltip("The bag's lines shown at once, the manifest's debug.right.bag.")]
        public int BagRows;
        [Tooltip("From line to line, in canvas units.")]
        public float BagPitch;
        [Tooltip("Shown while the bag has no line.")]
        public TMP_Text NoBag = null!;

        private readonly StringBuilder _text = new StringBuilder(32);
        private readonly TipForward _itemTips = new TipForward();
        private FilterStrip _filters = null!;
        private DevToolsConfig _tools = null!;
        private UiConfig _config = null!;
        private SlotLooks _looks = null!;
        // As last drawn; null for not drawn since the view was made or forgot an opening.
        private uint? _tick;
        private int? _speed;
        private uint? _rejections;
        private string? _whyNoQuickStart;
        private string? _whyNoKill;
        private string? _whyNoHeal;
        private string? _whyNoXp;
        private RosterCharacter? _character;
        private bool? _hasCharacter;
        private bool? _areItemsUsable;
        // What stands in the empty bag; "" while it has lines.
        private string _emptyBag = "";

        /// <summary>The items' grid.</summary>
        public SlotGrid Items { get; private set; } = null!;

        /// <summary>The bag's lines.</summary>
        public RowList<MessageLine> Bag { get; private set; } = null!;

        public Action? QuickStartAsked { get; set; }

        public Action? TrainingAsked { get; set; }

        /// <summary>With the speed's index in <see cref="DevToolsConfig.Speeds"/>.</summary>
        public Action<int>? SpeedChosen { get; set; }

        /// <summary>With the gold typed in.</summary>
        public Action<int>? GoldAsked { get; set; }

        public Action? KillAsked { get; set; }

        public Action? HealAsked { get; set; }

        /// <summary>With the experience typed in.</summary>
        public Action<int>? XpAsked { get; set; }

        public Action? NextLevelAsked { get; set; }

        /// <summary>A filter tab was clicked: its category.</summary>
        public Action<ItemCategory>? FilterClicked
        {
            get => _filters.Clicked;
            set => _filters.Clicked = value;
        }

        /// <summary>An item was left-clicked.</summary>
        public Action<ContentId>? ItemAsked { get; set; }

        /// <summary>The items' own tooltip lines.</summary>
        public IItemTipLines? ItemTips
        {
            get => _itemTips.Target;
            set => _itemTips.Target = value;
        }

        /// <summary>Once, when the window is made.</summary>
        public void Attach(DevToolsConfig tools, UiConfig config, Tooltip tooltip, SlotLooks looks, ItemTooltip itemTooltip, ItemCategories categories)
        {
            if (tools.Speeds.Length > Speeds.Length || tools.RejectionCount > Rejections.Length)
            {
                throw new InvalidOperationException($"{tools.name}: the Debug window has {Speeds.Length} speed buttons and {Rejections.Length} rows of rejected commands, fewer than its Speeds or RejectionCount.");
            }

            _tools = tools;
            _config = config;
            _looks = looks;
            foreach (var button in new[] { QuickStart, Training, AddGold, Kill, Heal, AddXp, NextLevel })
            {
                button.Attach(config);
            }

            foreach (var tip in new[] { QuickStartTip, KillTip, HealTip, XpTip, AddXpTip, NextLevelTip })
            {
                tip.Attach(tooltip, "", "");
            }

            foreach (var row in Rejections)
            {
                row.Attach(tooltip);
                row.gameObject.SetActive(false);
            }

            for (int i = 0; i < Speeds.Length; i++)
            {
                int index = i;
                bool isUsed = i < tools.Speeds.Length;
                Speeds[i].gameObject.SetActive(isUsed);
                SpeedLabels[i].text = isUsed ? SpeedSign + tools.Speeds[i] : "";
                Speeds[i].onClick.AddListener(() => SpeedChosen?.Invoke(index));
            }

            Gold.Attach(config, tools.MaxGiveGold);
            QuickStart.onClick.AddListener(() => QuickStartAsked?.Invoke());
            Training.onClick.AddListener(() => TrainingAsked?.Invoke());
            AddGold.onClick.AddListener(() => GoldAsked?.Invoke(Gold.Value));
            Kill.onClick.AddListener(() => KillAsked?.Invoke());
            Heal.onClick.AddListener(() => HealAsked?.Invoke());
            NameTip.Attach(tooltip);
            ClassLevelTip.Attach(tooltip);
            XpAmount.Attach(config, tools.MaxGiveXp);
            AddXp.onClick.AddListener(() => XpAsked?.Invoke(XpAmount.Value));
            NextLevel.onClick.AddListener(() => NextLevelAsked?.Invoke());
            _filters = new FilterStrip(Filters, FilterGlyphs, FilterTips, FilterNames, FilterLabel, categories.Row, config, tooltip);
            Search.Attach(config);
            Count.Attach(config, tools.MaxGiveCount);
            Items = new SlotGrid(ItemScroll.content, SlotTemplate, SlotPitch, ItemScroll);
            Items.Attach(ItemColumns, ItemRows, (slot, view) =>
            {
                slot.Attach(config, looks, tooltip, itemTooltip, _itemTips, view);
                slot.Slot.Clicked = button => ClickItem(slot, button);
            });
            Bag = new RowList<MessageLine>(BagScroll, BagTemplate, BagPitch);
            Bag.Attach(BagRows, row => row.Attach(tooltip));
            HideCharacter();
        }

        public void DrawTick(uint tick)
        {
            if (tick != _tick)
            {
                _tick = tick;
                Status.SetText(default(NumberText).AppendGrouped(_text.Clear().Append(TickWord), tick));
            }
        }

        /// <param name="whyNot">Why it is off, as its tooltip says; "" for on.</param>
        public void DrawQuickStart(string whyNot)
        {
            DrawControl(QuickStart, QuickStartTip, whyNot, ref _whyNoQuickStart);
        }

        /// <param name="whyNot">Why it is off, as its tooltip says; "" for on.</param>
        public void DrawKill(string whyNot)
        {
            DrawControl(Kill, KillTip, whyNot, ref _whyNoKill);
        }

        /// <param name="whyNot">Why it is off, as its tooltip says; "" for on.</param>
        public void DrawHeal(string whyNot)
        {
            DrawControl(Heal, HealTip, whyNot, ref _whyNoHeal);
        }

        public void DrawSpeed(int chosen)
        {
            if (chosen == _speed)
            {
                return;
            }

            _speed = chosen;
            for (int i = 0; i < _tools.Speeds.Length; i++)
            {
                bool isChosen = _tools.Speeds[i] == chosen;
                Speeds[i].Choose(isChosen);
                SpeedLabels[i].color = isChosen ? _config.ChosenColor : _config.TextColor;
            }
        }

        /// <param name="lines">The newest first.</param>
        /// <param name="version">Changes when the lines do.</param>
        public void DrawRejections(IReadOnlyList<string> lines, uint version)
        {
            if (version == _rejections)
            {
                return;
            }

            _rejections = version;
            for (int i = 0; i < Rejections.Length; i++)
            {
                bool isUsed = i < lines.Count;
                Rejections[i].gameObject.SetActive(isUsed);
                if (isUsed)
                {
                    Rejections[i].Show(lines[i]);
                    Rejections[i].Text.color = i == 0 ? _config.TextColor : _config.HotkeyColor;
                }
            }

            NoRejections.gameObject.SetActive(lines.Count == 0);
        }

        /// <summary>The selected character: its name, class, level, experience, health and mana.</summary>
        public void DrawCharacter(in RosterCharacter character)
        {
            ShowCharacter(true);
            bool isNew = _character == null;
            var drawn = _character.GetValueOrDefault();
            _character = character;
            if (isNew || character.Name != drawn.Name)
            {
                CharacterName.SetText(character.Name.ToString());
                NameTip.Refresh();
            }

            if (isNew || character.Level != drawn.Level || character.ClassName != drawn.ClassName)
            {
                ClassLevel.SetText(character.DescribeClass());
                ClassLevelTip.Refresh();
            }

            if (isNew || character.Xp != drawn.Xp || character.XpToNext != drawn.XpToNext)
            {
                Write(Xp, XpWord, character.Xp, character.XpToNext);
            }

            if (isNew || character.Health != drawn.Health || character.MaxHealth != drawn.MaxHealth || character.IsDead != drawn.IsDead)
            {
                if (character.IsDead)
                {
                    Health.SetText(DeadText);
                }
                else
                {
                    Write(Health, HealthWord, character.Health, character.MaxHealth);
                }
            }

            if (isNew || character.Mana != drawn.Mana || character.MaxMana != drawn.MaxMana || character.IsDead != drawn.IsDead)
            {
                if (character.IsDead)
                {
                    Mana.SetText("");
                }
                else
                {
                    Write(Mana, ManaWord, character.Mana, character.MaxMana);
                }
            }
        }

        public void DrawNobody()
        {
            ShowCharacter(false);
        }

        /// <summary>The experience's field and buttons.</summary>
        /// <param name="whyNot">Why they are off, as their tooltips say; "" for on.</param>
        public void DrawXpControls(string whyNot)
        {
            if (whyNot == _whyNoXp)
            {
                return;
            }

            _whyNoXp = whyNot;
            XpAmount.SetUsable(whyNot.Length == 0);
            XpTip.Say(whyNot, "");
            SetControl(AddXp, AddXpTip, whyNot);
            SetControl(NextLevel, NextLevelTip, whyNot);
        }

        public void DrawFilter(ItemCategory chosen)
        {
            _filters.Draw(chosen);
        }

        /// <param name="version">Changes when the items do.</param>
        /// <param name="isUsable">Whether a click gives one; the slots are dimmed while not.</param>
        /// <param name="empty">What stands in the grid while there are none.</param>
        public void DrawItems(IReadOnlyList<ContentId> items, uint version, bool isUsable, string empty)
        {
            // Both versions only grow, so their sum changes when either did.
            if (!Items.Place(items.Count, version + _looks.Version) && isUsable == _areItemsUsable)
            {
                return;
            }

            _areItemsUsable = isUsable;
            for (int i = 0; i < Items.ViewCount; i++)
            {
                int place = Items.PlaceOf(i);
                if (place >= 0)
                {
                    Items.ViewAt(i).ShowAt(new SlotItem(items[place], 1, Entity.Null, 0, false), ItemPlace.Elsewhere, !isUsable);
                }
            }

            NoItems.gameObject.SetActive(items.Count == 0);
            if (items.Count == 0)
            {
                NoItems.SetText(empty);
            }
        }

        /// <summary>The items from their top, as a new category or search shows them.</summary>
        public void RewindItems()
        {
            Items.Rewind();
        }

        /// <summary>What the items' own tooltip lines say changed.</summary>
        public void RefreshItemTips()
        {
            for (int i = 0; i < Items.ViewCount; i++)
            {
                Items.ViewAt(i).RefreshTip();
            }
        }

        /// <param name="version">Changes when the lines do.</param>
        /// <param name="empty">What stands in the bag while it has no line.</param>
        public void DrawBag(IReadOnlyList<string> lines, uint version, string empty)
        {
            if (Bag.Place(lines.Count, version, default))
            {
                for (int i = 0; i < Bag.Rows.Count; i++)
                {
                    int place = Bag.PlaceOf(i);
                    if (place >= 0)
                    {
                        Bag.Rows[i].Show(lines[place]);
                    }
                }
            }

            string said = lines.Count == 0 ? empty : "";
            if (said != _emptyBag)
            {
                _emptyBag = said;
                NoBag.gameObject.SetActive(said.Length > 0);
                NoBag.SetText(said);
            }
        }

        /// <summary>The bag from its top, as another character's shows.</summary>
        public void RewindBag()
        {
            Bag.Rewind();
        }

        public void Forget()
        {
            QuickStartAsked = null;
            TrainingAsked = null;
            SpeedChosen = null;
            GoldAsked = null;
            KillAsked = null;
            HealAsked = null;
            XpAsked = null;
            NextLevelAsked = null;
            ItemAsked = null;
            ItemTips = null;
            _tick = null;
            _speed = null;
            _rejections = null;
            _whyNoQuickStart = null;
            _whyNoKill = null;
            _whyNoHeal = null;
            Gold.Forget();
            foreach (var row in Rejections)
            {
                row.Forget();
            }

            _whyNoXp = null;
            _areItemsUsable = null;
            XpAmount.Forget();
            _filters.Forget();
            Search.Forget();
            Count.Forget();
            Items.Forget();
            Bag.Forget();
            HideCharacter();
        }

        private void ClickItem(ItemSlotView slot, PointerEventData.InputButton button)
        {
            if (button == PointerEventData.InputButton.Left)
            {
                ItemAsked?.Invoke(slot.Item.Id);
            }
        }

        private void Write(TMP_Text text, string word, long value, long limit)
        {
            var number = default(NumberText);
            number.AppendGrouped(_text.Clear().Append(word), value);
            text.SetText(number.AppendGrouped(_text.Append(OfSign), limit));
        }

        /// <summary>The character's texts or, in their place, the line for nobody.</summary>
        private void ShowCharacter(bool hasCharacter)
        {
            if (hasCharacter != _hasCharacter)
            {
                _hasCharacter = hasCharacter;
                SetCharacterShown(hasCharacter);
                NoCharacter.gameObject.SetActive(!hasCharacter);
            }
        }

        /// <summary>Nothing of a character, nor of its absence: as before the first draw.</summary>
        private void HideCharacter()
        {
            _character = null;
            _hasCharacter = null;
            _emptyBag = "";
            SetCharacterShown(false);
            NoCharacter.gameObject.SetActive(false);
            NoItems.gameObject.SetActive(false);
            NoBag.gameObject.SetActive(false);
        }

        private void SetCharacterShown(bool isShown)
        {
            CharacterName.gameObject.SetActive(isShown);
            ClassLevel.gameObject.SetActive(isShown);
            Xp.gameObject.SetActive(isShown);
            Health.gameObject.SetActive(isShown);
            Mana.gameObject.SetActive(isShown);
        }

        private void DrawControl(TextButton button, HoverTip tip, string whyNot, ref string? drawn)
        {
            if (whyNot == drawn)
            {
                return;
            }

            drawn = whyNot;
            SetControl(button, tip, whyNot);
        }

        private void SetControl(TextButton button, HoverTip tip, string whyNot)
        {
            button.interactable = whyNot.Length == 0;
            tip.Say(whyNot, "");
        }
    }
}
