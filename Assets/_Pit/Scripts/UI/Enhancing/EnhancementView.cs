using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Enhancing
{
    /// <summary>
    /// The enhancement window's content, on its prefab: the places of the item and of the scroll, what an attempt would
    /// do, the bag's scrolls, the result line and the Enhance button. It makes the bonuses' rows and the scrolls' slots
    /// on demand. It tells <see cref="EnhancementController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class EnhancementView : MonoBehaviour, IViewReset
    {
        private const string Kind = "Enhance";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("The item's place.")]
        public ItemSlotView ItemSlot = null!;
        [Tooltip("The scroll's place.")]
        public ItemSlotView ScrollSlot = null!;
        [Tooltip("What the empty item place shows.")]
        public Sprite ItemSilhouette = null!;
        [Tooltip("What the empty scroll place shows.")]
        public Sprite ScrollSilhouette = null!;

        [Header("What an attempt does")]
        [Tooltip("In place of the lines while there is no item.")]
        public TMP_Text Hint = null!;
        [Tooltip("The lines, shown with an item.")]
        public GameObject Lines = null!;
        public TMP_Text ItemName = null!;
        [Tooltip("The chance's line; hidden for an item that can't be enhanced further.")]
        public GameObject ChanceRow = null!;
        public TMP_Text Chance = null!;
        [Tooltip("An inactive row; the list makes its rows from it.")]
        public BonusRowView BonusTemplate = null!;
        [Tooltip("The bonuses there is room for; with more the window grows.")]
        [Min(1)]
        public int BonusRoom = 1;
        public TMP_Text Level = null!;
        public TMP_Text Failure = null!;

        [Header("The scrolls")]
        [Tooltip("They scroll sideways by whole slots.")]
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive one; the list makes its own from it.")]
        public ScrollChoiceView ScrollTemplate = null!;

        [Header("The result")]
        public Image ResultIcon = null!;
        public TMP_Text Result = null!;
        public Sprite EnhancedIcon = null!;
        public Sprite BrokenIcon = null!;
        public Sprite KeptIcon = null!;
        public TextButton EnhanceButton = null!;

        private readonly List<BonusRowView> _bonuses = new List<BonusRowView>();
        private readonly List<ScrollChoiceView> _scrolls = new List<ScrollChoiceView>();
        private readonly StringBuilder _number = new StringBuilder();
        private readonly EnhancementWords _words = new EnhancementWords();
        private UiConfig _config = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private ItemTooltip _itemTooltip = null!;
        private ItemText _text = null!;
        private float _height;
        private uint _version;
        private FixedString64Bytes _name;
        private EnhancementLine _line;
        // What the item's lines show, so only what changed is written; -1 before the first draw.
        private ContentId _nameId;
        private int _nameLevel = -1;
        private int _chance = -1;
        private int _level = -1;
        private int _maxLevel = -1;
        private string? _failure;

        /// <summary>Every bonus's row made so far; those past the item's are hidden.</summary>
        public IReadOnlyList<BonusRowView> Bonuses => _bonuses;

        /// <summary>Every scroll's slot made so far; those past the offered are hidden.</summary>
        public IReadOnlyList<ScrollChoiceView> Scrolls => _scrolls;

        /// <summary>An offered scroll was clicked: the bag's slot it is in.</summary>
        public Action<int>? ScrollPicked { get; set; }

        public Action? EnhanceClicked { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText text)
        {
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _text = text;
            _height = Frame.Rect.sizeDelta.y;
            ItemSlot.AttachShown(config, looks, tooltip, itemTooltip, ItemSilhouette);
            ScrollSlot.AttachShown(config, looks, tooltip, itemTooltip, ScrollSilhouette);
            BonusTemplate.gameObject.SetActive(false);
            ScrollTemplate.gameObject.SetActive(false);
            Hint.color = config.DisabledTextColor;
            TitleTip.Attach(tooltip);
            EnhanceButton.Attach(config);
            EnhanceButton.onClick.AddListener(() => EnhanceClicked?.Invoke());
            DrawLine(default);
        }

        /// <summary>Nothing of the last opening: empty places, no bonuses or scrolls, an empty result line, the list at its start.</summary>
        public void Forget()
        {
            _version = 0;
            _name = default;
            _nameId = default;
            _nameLevel = -1;
            _chance = -1;
            _level = -1;
            _maxLevel = -1;
            _failure = null;
            ScrollPicked = null;
            EnhanceClicked = null;
            ItemSlot.Forget();
            ScrollSlot.Forget();
            foreach (var bonus in _bonuses)
            {
                bonus.Forget();
                SetActive(bonus.gameObject, false);
            }

            foreach (var scroll in _scrolls)
            {
                scroll.Forget();
                SetActive(scroll.gameObject, false);
            }

            SetActive(Hint.gameObject, true);
            SetActive(Lines, false);
            Scroll.Rewind();
            DrawLine(default);
        }

        /// <summary>Draws what changed since the last draw.</summary>
        /// <param name="isHeld">An attempt is under way.</param>
        public void Draw(ObservableData<EnhancementSnapshot> data, in EnhancementLine line, bool isHeld)
        {
            var shown = data.Value;
            if (data.Version != _version)
            {
                _version = data.Version;
                DrawTitle(shown.Name);
                // Its text counts the window's character's set pieces, not the selected character's.
                ItemSlot.Show(shown.Item, default, shown.Sets);
                ScrollSlot.Show(shown.Scroll.Item);
                DrawItem(shown);
                DrawBonuses(shown);
                DrawScrolls(shown);
            }

            if (!line.Equals(_line))
            {
                DrawLine(line);
            }

            bool canEnhance = shown.CanEnhance && !isHeld;
            if (EnhanceButton.interactable != canEnhance)
            {
                EnhanceButton.interactable = canEnhance;
            }
        }

        private void DrawTitle(in FixedString64Bytes name)
        {
            if (name != _name)
            {
                _name = name;
                Frame.SetTitle($"{Kind}: {name}");
                TitleTip.Refresh();
            }
        }

        private void DrawItem(EnhancementSnapshot shown)
        {
            SetActive(Hint.gameObject, !shown.HasItem);
            SetActive(Lines, shown.HasItem);
            if (!shown.HasItem)
            {
                return;
            }

            if (shown.Item.Id != _nameId || shown.Item.Level != _nameLevel)
            {
                _nameId = shown.Item.Id;
                _nameLevel = shown.Item.Level;
                ItemName.SetText(_text.NameOf(ItemSlot.Item));
                ItemName.color = _text.ColorOf(ItemSlot.Item);
            }

            SetActive(ChanceRow, shown.HasNext);
            if (shown.ChancePermille != _chance)
            {
                _chance = shown.ChancePermille;
                Chance.SetText(default(NumberText).AppendPermilleAsPercent(_number.Clear(), _chance));
            }

            if (shown.Item.Level != _level || shown.MaxLevel != _maxLevel)
            {
                _level = shown.Item.Level;
                _maxLevel = shown.MaxLevel;
                var number = default(NumberText);
                number.AppendWhole(_number.Clear().Append("Enhancement "), _level);
                Level.SetText(number.AppendWhole(_number.Append('/'), _maxLevel));
            }

            // The words are constants: a reference is their value.
            string failure = WordsForFailure(shown);
            if (!ReferenceEquals(failure, _failure))
            {
                _failure = failure;
                Failure.SetText(failure);
            }

            SetColor(Failure, shown.IsRisky ? _config.WarningColor : _config.TextColor);
        }

        private void SetActive(GameObject part, bool isActive)
        {
            if (part.activeSelf != isActive)
            {
                part.SetActive(isActive);
            }
        }

        private void SetColor(TMP_Text text, Color color)
        {
            if (text.color != color)
            {
                text.color = color;
            }
        }

        /// <summary>What a failure does, once there is an attempt to fail.</summary>
        private string WordsForFailure(EnhancementSnapshot shown)
        {
            if (!shown.CanEnhance)
            {
                return "";
            }

            if (!shown.CanFail)
            {
                return "It can't fail.";
            }

            return shown.IsRisky ? _words.Risk(shown.IsStashItem) : "If it fails, the item stays.";
        }

        private void DrawBonuses(EnhancementSnapshot shown)
        {
            int count = shown.Bonuses.Count;
            for (int i = 0; i < count; i++)
            {
                if (i == _bonuses.Count)
                {
                    MakeBonus();
                }

                SetActive(_bonuses[i].gameObject, true);
                _bonuses[i].Show(shown.Bonuses[i], shown.HasNext, _config, _text.PerInterval);
            }

            for (int i = count; i < _bonuses.Count; i++)
            {
                SetActive(_bonuses[i].gameObject, false);
            }

            float rowHeight = ((RectTransform)BonusTemplate.transform).rect.height;
            SetHeight(_height + Mathf.Max(0, count - BonusRoom) * rowHeight);
        }

        private void MakeBonus()
        {
            var template = BonusTemplate.transform;
            var row = Instantiate(BonusTemplate, template.parent, false);
            _bonuses.Add(row);
            // In order, before the lines under them.
            row.transform.SetSiblingIndex(template.GetSiblingIndex() + _bonuses.Count);
        }

        /// <summary>The title stays where it is.</summary>
        private void SetHeight(float height)
        {
            var frame = Frame.Rect;
            float change = height - frame.sizeDelta.y;
            if (change != 0f)
            {
                frame.sizeDelta += new Vector2(0f, change);
                frame.anchoredPosition -= new Vector2(0f, change * (1f - frame.pivot.y));
            }
        }

        private void DrawScrolls(EnhancementSnapshot shown)
        {
            int count = shown.Scrolls.Count;
            for (int i = 0; i < count; i++)
            {
                if (i == _scrolls.Count)
                {
                    MakeScroll();
                }

                var scroll = shown.Scrolls[i];
                SetActive(_scrolls[i].gameObject, true);
                _scrolls[i].Show(scroll, shown.HasScroll && scroll.Slot == shown.Scroll.Slot);
            }

            for (int i = count; i < _scrolls.Count; i++)
            {
                SetActive(_scrolls[i].gameObject, false);
            }
        }

        private void MakeScroll()
        {
            var scroll = Instantiate(ScrollTemplate, ScrollTemplate.transform.parent, false);
            scroll.Slot.AttachShown(_config, _looks, _tooltip, _itemTooltip, null);
            scroll.Slot.Slot.Clicked = button => OnScrollClicked(scroll, button);
            _scrolls.Add(scroll);
        }

        private void OnScrollClicked(ScrollChoiceView scroll, PointerEventData.InputButton button)
        {
            if (button == PointerEventData.InputButton.Left)
            {
                ScrollPicked?.Invoke(scroll.BagSlot);
            }
        }

        private void DrawLine(in EnhancementLine line)
        {
            _line = line;
            var icon = line.Kind switch
            {
                EnhancementLineKind.Enhanced => EnhancedIcon,
                EnhancementLineKind.Broken => BrokenIcon,
                EnhancementLineKind.Kept => KeptIcon,
                _ => null,
            };
            if (ResultIcon.enabled != (icon != null))
            {
                ResultIcon.enabled = icon != null;
            }

            if (ResultIcon.sprite != icon)
            {
                ResultIcon.sprite = icon;
            }

            Result.SetText(line.Kind switch
            {
                EnhancementLineKind.Enhanced => $"Enhanced to +{line.Level}.",
                EnhancementLineKind.Broken => _words.Broken(line.BagCrystals, line.StashCrystals),
                EnhancementLineKind.Kept => "Failed; the item stays.",
                _ => line.Reason ?? "",
            });
            SetColor(Result, line.Kind switch
            {
                EnhancementLineKind.Enhanced => _config.SuccessColor,
                EnhancementLineKind.Kept => _config.TextColor,
                _ => _config.WarningColor,
            });
        }
    }
}
