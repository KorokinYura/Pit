using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Skills;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// The bottom bar's prefab: it draws the snapshot's visible page and tells <see cref="BottomBarController"/> what the
    /// player did. It decides nothing and writes only what changed. A "place" is a slot's place on the visible page.
    /// </summary>
    public sealed class BottomBarView : MonoBehaviour
    {
        private const int HotkeyCount = 10;
        private const string InventoryName = "Inventory";
        private const string InventoryDescription = "Open or close the inventory window.";
        private const string SkillsName = "Skills";
        private const string SkillsDescription = "Open or close the skills window.";
        private const string StatsName = "Stats";
        private const string StatsDescription = "Open or close the stats window.";
        private const string AutoName = "Autobattle";
        private const string AutoDescription = "Switch between autobattle and manual control.";

        [Header("Character")]
        public TMP_Text Name = null!;
        public Image HealthFill = null!;
        public TMP_Text HealthText = null!;
        public Image ManaFill = null!;
        public TMP_Text ManaText = null!;
        [Tooltip("The experience gained on the level.")]
        public Image ExperienceFill = null!;
        public TMP_Text ExperienceText = null!;
        public PixelText ExperiencePixels = null!;
        public TMP_Text LevelText = null!;
        public PixelText LevelPixels = null!;

        [Header("Page")]
        [Tooltip("The first slot; the bar makes the rest of the page from it.")]
        public SlotView FirstSlot = null!;
        public Button PageUp = null!;
        public Button PageDown = null!;
        public HoverArea PageUpHover = null!;
        public HoverArea PageDownHover = null!;
        public TMP_Text PageNumber = null!;

        [Header("Side panels")]
        public Button InventoryButton = null!;
        public Button StatsButton = null!;
        public Button SkillsButton = null!;
        [Tooltip("The windows' buttons' panel; gone while none of them is there.")]
        public GameObject WindowPanel = null!;
        [Tooltip("The center panel's shadow on it.")]
        public GameObject WindowPanelShadow = null!;
        public AutoSwitch Switch = null!;
        public HoverTip InventoryTip = null!;
        public HoverTip StatsTip = null!;
        public HoverTip SkillsTip = null!;
        public HoverTip AutoTip = null!;

        [Header("Layout")]
        public LayoutLock Lock = null!;

        [Header("Over the bar")]
        public GameObject Rejection = null!;
        public TMP_Text RejectionText = null!;
        [Tooltip("The seconds left of a skill that isn't ready; over the reason while both show.")]
        public GameObject CooldownLine = null!;
        public TMP_Text CooldownText = null!;

        [Header("Running lights, one lap each")]
        public Sprite[] LoopFrames = new Sprite[0];
        public Sprite[] AutoFrames = new Sprite[0];

        [Header("A switched-on toggle's ring over its slot, steady")]
        public Sprite ToggleOn = null!;
        public Sprite ToggleAsleep = null!;

        private readonly List<SlotView> _slots = new List<SlotView>();
        // What each slot view shows.
        private BottomBarSlot[] _drawn = new BottomBarSlot[0];
        private UiConfig _config = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private ItemTooltip _itemTooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private UiDrag _drag = null!;
        private uint _version;
        private int _page = -1;
        private int _pageCount;
        private FixedString64Bytes _name;
        private int _health = -1;
        private int _maxHealth = -1;
        private int _mana = -1;
        private int _maxMana = -1;
        private int _level = -1;
        private long _xp = -1;
        private long _xpToNext = -1;
        private int _frame;
        private int _hovered = -1;
        private int? _aimed;
        private bool _isLockHovered;
        // What the skills' tooltips were told the character brings to them.
        private SkillUser _user;

        private RectTransform Bar => (RectTransform)transform;

        public IReadOnlyList<SlotView> Slots => _slots;

        /// <summary>A slot was left-clicked.</summary>
        public Action<int>? SlotUsed { get; set; }

        /// <summary>A slot was right-clicked.</summary>
        public Action<int>? SlotLooped { get; set; }

        /// <summary>A slot is dragged.</summary>
        public Action<int>? DragStarted { get; set; }

        /// <summary>Something dragged was let go over this slot.</summary>
        public Action<int>? Dropped { get; set; }

        /// <summary>A page arrow was clicked: -1 for the page before, 1 for the next.</summary>
        public Action<int>? PageTurned { get; set; }

        /// <summary>The pointer came over a page arrow; the step as in <see cref="PageTurned"/>.</summary>
        public Action<int>? ArrowHovered { get; set; }

        /// <summary>The layout's lock was clicked.</summary>
        public Action? LockToggled { get; set; }

        public Action? AutoToggled { get; set; }

        public Action<WindowId>? WindowAsked { get; set; }

        /// <summary>Makes the page's slots and wires everything; once, before the first draw.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, SkillTooltip skillTooltip, UiDrag drag)
        {
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _skillTooltip = skillTooltip;
            _drag = drag;
            Name.color = config.TextColor;
            HealthText.color = config.DigitColor;
            ManaText.color = config.DigitColor;
            ExperienceText.color = config.DigitColor;
            LevelText.color = config.DigitColor;
            // They lie on the bright gold.
            ExperiencePixels.Ring(config.TextShadowColor);
            LevelPixels.Ring(config.TextShadowColor);
            PageNumber.color = config.DigitColor;
            RejectionText.color = config.TextColor;
            CooldownText.color = config.TextColor;
            MakeSlots(config.SlotsPerPage);
            PageUp.onClick.AddListener(() => PageTurned?.Invoke(1));
            PageDown.onClick.AddListener(() => PageTurned?.Invoke(-1));
            PageUpHover.Entered = () => ArrowHovered?.Invoke(1);
            PageDownHover.Entered = () => ArrowHovered?.Invoke(-1);
            InventoryButton.onClick.AddListener(() => WindowAsked?.Invoke(WindowId.Inventory));
            StatsButton.onClick.AddListener(() => WindowAsked?.Invoke(WindowId.Stats));
            SkillsButton.onClick.AddListener(() => WindowAsked?.Invoke(WindowId.Skills));
            Lock.Padlock.Control.onClick.AddListener(() => LockToggled?.Invoke());
            Lock.Hovered = OnLockHovered;
            Switch.Toggled = () => AutoToggled?.Invoke();
            // Over the bar, as its slots' tooltips; the keys come with the input's start.
            InventoryTip.Attach(tooltip, InventoryName, InventoryDescription, TipSide.Over, Bar);
            SkillsTip.Attach(tooltip, SkillsName, SkillsDescription, TipSide.Over, Bar);
            StatsTip.Attach(tooltip, StatsName, StatsDescription, TipSide.Over, Bar);
            AutoTip.Attach(tooltip, AutoName, AutoDescription, TipSide.Over, Bar);
        }

        /// <summary>The window buttons' and the switch's tooltips name the keys that do what they do; "" for none.</summary>
        public void NameKeys(string inventory, string skills, string stats, string auto)
        {
            var title = default(KeyTitle);
            InventoryTip.Say(title.Of(InventoryName, inventory), InventoryDescription);
            SkillsTip.Say(title.Of(SkillsName, skills), SkillsDescription);
            StatsTip.Say(title.Of(StatsName, stats), StatsDescription);
            AutoTip.Say(title.Of(AutoName, auto), AutoDescription);
        }

        /// <summary>
        /// Puts the lines right over the windows' layer, so they aren't under the bar, which is under the windows; what shows
        /// over the windows makes itself the canvas's last and is over the lines too.
        /// </summary>
        public void PutLinesOver(Transform windows)
        {
            PutOver(windows, Rejection);
            PutOver(windows, CooldownLine);
        }

        /// <summary>Draws the snapshot's page when either changed since the last draw.</summary>
        public void Draw(ObservableData<BottomBarSnapshot> data, int page, int pageCount)
        {
            if (data.Version == _version && page == _page && pageCount == _pageCount)
            {
                return;
            }

            _version = data.Version;
            var snapshot = data.Value;
            DrawName(snapshot.Name);
            DrawHealth(snapshot);
            DrawMana(snapshot);
            DrawExperience(snapshot);
            DrawPage(page, pageCount);
            // First: a slot redrawn below shows its tooltip with it.
            DrawUser(snapshot.User);
            DrawSlots(snapshot.Slots, page);
            Switch.Show(!snapshot.IsEmpty, snapshot.IsAuto, AutoFrames[_frame]);
        }

        /// <summary>Hides the buttons of the windows the training has not come to, and their panel with the last; the others can be clicked while a character is shown.</summary>
        public void ShowWindowButtons(bool isUsable, bool inventory, bool stats, bool skills)
        {
            Show(InventoryButton, inventory, isUsable);
            Show(StatsButton, stats, isUsable);
            Show(SkillsButton, skills, isUsable);
            Show(WindowPanel, inventory || stats || skills);
            Show(WindowPanelShadow, inventory || stats || skills);
        }

        private void Show(Button button, bool isShown, bool isUsable)
        {
            Show(button.gameObject, isShown);
            button.interactable = isUsable;
        }

        private void Show(GameObject part, bool isShown)
        {
            if (part.activeSelf != isShown)
            {
                part.SetActive(isShown);
            }
        }

        /// <summary>Frames the slot at the place whose skill is being aimed, and no other; null for none on the page.</summary>
        public void ShowAimed(int? place)
        {
            if (place == _aimed)
            {
                return;
            }

            if (_aimed is { } old)
            {
                _slots[old].ShowAimed(false);
            }

            _aimed = place;
            if (place is { } aimed)
            {
                _slots[aimed].ShowAimed(true);
            }
        }

        /// <summary>Every frame: moves the running lights on, all in phase.</summary>
        public void Animate(float unscaledTime)
        {
            float lap = _config.LoopLapSeconds;
            int frame = Mathf.Min((int)(Mathf.Repeat(unscaledTime, lap) / lap * LoopFrames.Length), LoopFrames.Length - 1);
            if (frame == _frame)
            {
                return;
            }

            _frame = frame;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (HasRunningLight(_drawn[i]))
                {
                    _slots[i].ShowLight(LoopFrames[frame]);
                }
            }

            if (Switch.HasLight)
            {
                Switch.ShowLight(AutoFrames[frame]);
            }
        }

        public void ShowRejection(string reason)
        {
            RejectionText.SetText(reason);
            Rejection.SetActive(true);
            PlaceLines();
        }

        public void HideRejection()
        {
            if (Rejection.activeSelf)
            {
                Rejection.SetActive(false);
                PlaceLines();
            }
        }

        /// <summary>Shows a ready line over the bar: how long a slot still cools down, in its own words.</summary>
        public void ShowCooldown(string line)
        {
            CooldownText.SetText(line);
            CooldownLine.SetActive(true);
            PlaceLines();
        }

        public void HideCooldown()
        {
            CooldownLine.SetActive(false);
            PlaceLines();
        }

        /// <summary>Opens or closes the layout's lock: closed, no slot can be dragged.</summary>
        public void ShowLock(bool isClosed)
        {
            foreach (var slot in _slots)
            {
                slot.IsDraggable = !isClosed;
            }

            Lock.Show(isClosed);
            PlaceTooltip();
        }

        /// <summary>The slot of the skill bar shown at a place of a page.</summary>
        public int SlotIndex(int page, int place)
        {
            return page * _slots.Count + place;
        }

        private void MakeSlots(int count)
        {
            _drawn = new BottomBarSlot[count];
            for (int i = 0; i < count; i++)
            {
                var slot = i == 0 ? FirstSlot : Instantiate(FirstSlot, FirstSlot.transform.parent, false);
                int place = i;
                slot.Attach(_config);
                slot.Hotkey.SetText(i < HotkeyCount ? ((i + 1) % HotkeyCount).ToString() : "");
                slot.Clicked = button => OnClicked(place, button);
                slot.Hovered = isOver => OnHovered(place, isOver);
                slot.DragStarted = () => DragStarted?.Invoke(place);
                slot.DragMoved = _drag.MoveTo;
                slot.DragEnded = _drag.Release;
                slot.Dropped = () => Dropped?.Invoke(place);
                slot.Show(LookOf(default));
                slot.ShowLight(null);
                _slots.Add(slot);
            }
        }

        private void DrawName(in FixedString64Bytes name)
        {
            if (_name != name)
            {
                _name = name;
                Name.SetText(name.ToString());
            }
        }

        private void DrawHealth(BottomBarSnapshot snapshot)
        {
            int health = snapshot.Health;
            int maxHealth = snapshot.MaxHealth;
            if (health == _health && maxHealth == _maxHealth)
            {
                return;
            }

            _health = health;
            _maxHealth = maxHealth;
            DrawVital(HealthFill, HealthText, health, maxHealth, snapshot.IsEmpty);
        }

        private void DrawMana(BottomBarSnapshot snapshot)
        {
            int mana = snapshot.Mana;
            int maxMana = snapshot.MaxMana;
            if (mana == _mana && maxMana == _maxMana)
            {
                return;
            }

            _mana = mana;
            _maxMana = maxMana;
            DrawVital(ManaFill, ManaText, mana, maxMana, snapshot.IsEmpty);
        }

        /// <summary>A vital's bar and its numbers; with no character an empty bar without them.</summary>
        private void DrawVital(Image fill, TMP_Text text, int current, int max, bool isEmpty)
        {
            fill.fillAmount = max > 0 ? (float)current / max : 0f;
            if (isEmpty)
            {
                text.SetText("");
            }
            else
            {
                text.SetText("{0} / {1}", (float)current, (float)max);
            }
        }

        private void DrawExperience(BottomBarSnapshot snapshot)
        {
            if (snapshot.Level == _level && snapshot.Xp == _xp && snapshot.XpToNext == _xpToNext)
            {
                return;
            }

            _level = snapshot.Level;
            _xp = snapshot.Xp;
            _xpToNext = snapshot.XpToNext;
            ExperienceFill.fillAmount = _xpToNext > 0 ? (float)_xp / _xpToNext : 0f;
            bool isShown = _level > 0;
            LevelText.SetText(isShown ? $"Level {_level}" : "");
            ExperienceText.SetText(isShown ? $"{_xp}/{_xpToNext}" : "");
        }

        private void DrawPage(int page, int pageCount)
        {
            if (page != _page)
            {
                PageNumber.SetText("{0}", page + 1);
            }

            _page = page;
            _pageCount = pageCount;
            PageUp.interactable = page < pageCount - 1;
            PageDown.interactable = page > 0;
        }

        private void DrawSlots(List<BottomBarSlot> slots, int page)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                int index = SlotIndex(page, i);
                bool isSlot = index < slots.Count;
                _slots[i].Control.interactable = isSlot;
                var slot = isSlot ? slots[index] : default;
                if (slot.Equals(_drawn[i]))
                {
                    continue;
                }

                // Another skill or item, its skill raised, its mana short or enough again, or its toggle waiting for mana or no
                // more: the tooltip says something else.
                bool isOther = !slot.HoldsSameAs(_drawn[i])
                    || slot.SkillLevel != _drawn[i].SkillLevel
                    || slot.Availability != _drawn[i].Availability
                    || IsWaitingForMana(slot) != IsWaitingForMana(_drawn[i]);
                _drawn[i] = slot;
                _slots[i].Show(LookOf(slot));
                _slots[i].ShowLight(LightOf(slot));
                if (isOther && i == _hovered)
                {
                    ShowTooltip(i);
                }
            }
        }

        /// <summary>A toggle asleep with its requirements met; without them no mana wakes it, and their line says so.</summary>
        private bool IsWaitingForMana(in BottomBarSlot slot)
        {
            return slot.Toggle == ToggleState.Asleep && slot.Availability != SkillAvailability.Blocked;
        }

        /// <summary>A toggle is never looped: its light is its own ring, which stands still.</summary>
        private bool HasRunningLight(in BottomBarSlot slot)
        {
            return slot.IsLooped && !slot.IsEmpty && slot.Toggle == ToggleState.None;
        }

        /// <summary>Over the slot's frame: a switched-on toggle's ring, a looped slot's running light, or null for none.</summary>
        private Sprite? LightOf(in BottomBarSlot slot)
        {
            return slot.Toggle switch
            {
                ToggleState.On => ToggleOn,
                ToggleState.Asleep => ToggleAsleep,
                _ => HasRunningLight(slot) ? LoopFrames[_frame] : null,
            };
        }

        /// <summary>
        /// Another weapon or body armor turns a requirement line of the shown tooltip on or off, another shot range changes a
        /// shot's, an upgrade its skill's lines and name.
        /// </summary>
        private void DrawUser(in SkillUser user)
        {
            if (user.Equals(_user))
            {
                return;
            }

            _user = user;
            if (_hovered >= 0)
            {
                ShowTooltip(_hovered);
            }
        }

        private SlotLook LookOf(in BottomBarSlot slot)
        {
            if (slot.IsEmpty)
            {
                return _looks.Empty();
            }

            int count = slot.ItemId.IsNone ? SlotLook.NoCount : slot.Count;
            return _looks.LookOf(slot.SkillId, slot.ItemId, count, slot.CooldownLeft, !slot.CanBeUsed);
        }

        private void PutOver(Transform windows, GameObject line)
        {
            var rect = (RectTransform)line.transform;
            rect.SetParent(windows.parent, false);
            rect.SetSiblingIndex(windows.GetSiblingIndex() + 1);
            // The bar stands at the middle of the bottom edge.
            rect.anchorMin = Bar.anchorMin;
            rect.anchorMax = Bar.anchorMax;
        }

        /// <summary>Stacks the lines on show over the bar, the reason's first, and the tooltip over them.</summary>
        private void PlaceLines()
        {
            float top = PlaceLine(Rejection, Bar.rect.height);
            PlaceLine(CooldownLine, top);
            PlaceTooltip();
        }

        /// <summary>Centers a line on show the gap over a height above the bar; returns its top, or the height when it is hidden.</summary>
        private float PlaceLine(GameObject shown, float height)
        {
            if (!shown.activeSelf)
            {
                return height;
            }

            var line = (RectTransform)shown.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(line);
            // Its left and top lie on whole units, so the text in it does: half an odd width and a text's height are not whole.
            float top = Mathf.Ceil(height + _config.LineGap + line.rect.height);
            line.anchoredPosition = new Vector2(-Mathf.Floor(line.rect.width / 2f), top - line.rect.height);
            return top;
        }

        private void OnClicked(int place, PointerEventData.InputButton button)
        {
            if (button == PointerEventData.InputButton.Left)
            {
                SlotUsed?.Invoke(place);
            }
            else if (button == PointerEventData.InputButton.Right)
            {
                SlotLooped?.Invoke(place);
            }
        }

        private void OnHovered(int place, bool isOver)
        {
            if (isOver)
            {
                _hovered = place;
                ShowTooltip(place);
            }
            else if (_hovered == place)
            {
                _hovered = -1;
                _tooltip.Hide();
            }
        }

        private void OnLockHovered(bool isOver)
        {
            _isLockHovered = isOver;
            if (isOver)
            {
                ShowLockTooltip();
            }
            else
            {
                _tooltip.Hide();
            }
        }

        /// <summary>
        /// What the tooltip on show lies over or says changed: a line over the bar came or went, and it moves up or down; or
        /// the lock was toggled.
        /// </summary>
        private void PlaceTooltip()
        {
            if (_hovered >= 0)
            {
                ShowTooltip(_hovered);
            }
            else if (_isLockHovered)
            {
                ShowLockTooltip();
            }
        }

        private void ShowLockTooltip()
        {
            _tooltip.Show(Lock.Rect, TooltipBase(), Lock.Name, Lock.Description);
        }

        /// <summary>What a tooltip stands over: the upper line on show, else the bar.</summary>
        private RectTransform TooltipBase()
        {
            if (CooldownLine.activeSelf)
            {
                return (RectTransform)CooldownLine.transform;
            }

            return Rejection.activeSelf ? (RectTransform)Rejection.transform : Bar;
        }

        private void ShowTooltip(int place)
        {
            var slot = _drawn[place];
            if (slot.IsEmpty)
            {
                _tooltip.ShowNothing(_slots[place].Rect);
            }
            else if (slot.ItemId.IsNone)
            {
                _skillTooltip.Show(_slots[place].Rect, TooltipBase(), slot.SkillId, slot.SkillLevel, _user, slot.Availability == SkillAvailability.LacksMana, IsWaitingForMana(slot));
            }
            else
            {
                _itemTooltip.Show(_slots[place].Rect, TooltipBase(), new ShownItem(slot.ItemId));
            }
        }
    }
}
