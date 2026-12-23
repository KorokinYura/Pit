using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Skills
{
    /// <summary>
    /// One tab of known skills: per category with a known skill a header one unit tall, then its skills' slots in rows,
    /// so the list scrolls by whole units; a skill of more than one level shows its level in the slot's corner. Headers and
    /// slots are made on demand and reused; each writes only what changed. A slot's tooltip tells the skill at its level,
    /// with its next level's values and needs. It tells the window what the player did; it decides nothing.
    /// </summary>
    public sealed class SkillGridView : MonoBehaviour
    {
        [Tooltip("The tab's list; it scrolls by whole units (Step = Pitch).")]
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive header, one unit tall: the category's name and its line.")]
        public RectTransform HeaderTemplate = null!;
        [Tooltip("The header's name, in the template; its copies' names are colored with it.")]
        public TMP_Text HeaderName = null!;
        [Tooltip("An inactive slot; the grid makes its slots from it.")]
        public SlotView SlotTemplate = null!;
        [Tooltip("Between two slots' starts and between two units' tops, in art pixels; a header is one unit tall.")]
        public float Pitch;
        [Tooltip("Slots in a row.")]
        public int Columns;

        private readonly List<ContentId> _skills = new List<ContentId>();
        // The shown skills' rows, in the order of _skills: their levels and next levels' needs, for the tooltips.
        private readonly List<SkillRow> _shown = new List<SkillRow>();
        private readonly List<SlotView> _slots = new List<SlotView>();
        // What each slot shows; None: nothing drawn yet.
        private readonly List<ContentId> _drawnSkills = new List<ContentId>();
        // Whether each slot was drawn dimmed.
        private readonly List<bool> _drawnDims = new List<bool>();
        // The level each slot shows in its corner; 0 for none.
        private readonly List<int> _drawnLevels = new List<int>();
        // Where each slot stands, its column and unit; null: not placed yet.
        private readonly List<Vector2Int?> _slotPlaces = new List<Vector2Int?>();
        // Whether each slot was made draggable; null: not yet.
        private readonly List<bool?> _slotDrags = new List<bool?>();
        // The unit each header stands on; null: not placed yet.
        private readonly List<int?> _headerUnits = new List<int?>();
        private readonly List<TMP_Text> _headers = new List<TMP_Text>();
        // What each header shows; null: nothing drawn yet.
        private readonly List<SkillCategory?> _drawnHeaders = new List<SkillCategory?>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private SkillCategories _categories = null!;
        private SkillNeedsText _needsText = null!;
        private bool _isPassive;
        // What the skills' tooltips are told the character brings to them.
        private SkillUser _user;
        // The slot under the pointer; -1 for none.
        private int _hovered = -1;

        /// <summary>The shown skills, in their order on the grid.</summary>
        public IReadOnlyList<ContentId> Skills => _skills;

        /// <summary>Every slot made so far, in the order of <see cref="Skills"/>; those past it are hidden.</summary>
        public IReadOnlyList<SlotView> Slots => _slots;

        /// <summary>Every header's name made so far, in the categories' order; those past the shown categories are hidden.</summary>
        public IReadOnlyList<TMP_Text> Headers => _headers;

        /// <summary>A slot's drag started, with its skill.</summary>
        public Action<ContentId, SlotView>? DragStarted { get; set; }

        public Action<Vector2>? DragMoved { get; set; }

        public Action<GameObject?>? DragEnded { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, SkillTooltip skillTooltip, SkillCategories categories, SkillNeedsText needsText)
        {
            _config = config;
            _needsText = needsText;
            _categories = categories;
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            // Its copies take the color with them.
            HeaderName.color = config.TitleColor;
            HeaderTemplate.gameObject.SetActive(false);
            SlotTemplate.gameObject.SetActive(false);
        }

        /// <summary>For a pooled window's next opening: nothing drawn, the list at its top.</summary>
        public void Forget()
        {
            _skills.Clear();
            _shown.Clear();
            _user = default;
            _hovered = -1;
            for (int i = 0; i < _slots.Count; i++)
            {
                _drawnSkills[i] = default;
                _drawnDims[i] = false;
                _drawnLevels[i] = 0;
                _slotPlaces[i] = null;
                _slotDrags[i] = null;
                _slots[i].Forget();
                _slots[i].gameObject.SetActive(false);
            }

            for (int i = 0; i < _headers.Count; i++)
            {
                _drawnHeaders[i] = null;
                _headerUnits[i] = null;
                _headers[i].transform.parent.gameObject.SetActive(false);
            }

            Scroll.Rewind();
        }

        /// <param name="rows">The window's snapshot rows; the known ones of the tab's kind are shown, one that can't be used now dimmed.</param>
        /// <param name="isPassive">The tab's kind: its categories in order; a skill of none of them goes under Other, last.</param>
        /// <param name="user">What the character brings to its skills, for the tooltips.</param>
        public void Show(IReadOnlyList<SkillRow> rows, bool isPassive, in SkillUser user)
        {
            _isPassive = isPassive;
            var order = _categories.Of(isPassive);
            // The hovered slot's row before: its tooltip is shown again when it changed.
            var hovered = _hovered >= 0 && _hovered < _shown.Count ? _shown[_hovered] : default;
            _skills.Clear();
            _shown.Clear();
            int unit = 0;
            int headers = 0;
            // The tab's categories, then Other.
            for (int group = 0; group <= order.Count; group++)
            {
                int column = 0;
                bool hasHeader = false;
                for (int i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    if (!row.IsKnown || row.IsPassive != isPassive || GroupOf(row.Skill, order) != group)
                    {
                        continue;
                    }

                    if (!hasHeader)
                    {
                        hasHeader = true;
                        ShowHeader(headers++, group < order.Count ? order[group] : SkillCategory.None, unit++);
                    }

                    ShowSlot(_skills.Count, row, column, unit);
                    _skills.Add(row.Skill);
                    _shown.Add(row);
                    column++;
                    if (column == Columns)
                    {
                        column = 0;
                        unit++;
                    }
                }

                if (column > 0)
                {
                    unit++;
                }
            }

            HideFrom(headers, _skills.Count);
            Scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, unit * Pitch);
            bool isUserChanged = !user.Equals(_user);
            _user = user;
            // Another weapon or body armor turns a requirement line on or off, another shot range changes a shot's, an upgrade its skill's lines and name; another level, need or too little mana changes the rest.
            if (_hovered >= 0 && _hovered < _shown.Count && (isUserChanged || !hovered.Equals(_shown[_hovered])))
            {
                ShowTooltip(_hovered);
            }
        }

        /// <summary>Its category's place in the order; past it (Other) for a skill of none of them.</summary>
        private int GroupOf(ContentId skill, IReadOnlyList<SkillCategory> order)
        {
            var category = _assets.SkillCategoryOf(skill);
            for (int i = 0; i < order.Count; i++)
            {
                if (order[i] == category)
                {
                    return i;
                }
            }

            return order.Count;
        }

        private void ShowHeader(int index, SkillCategory category, int unit)
        {
            if (index == _headers.Count)
            {
                MakeHeader();
            }

            var header = _headers[index];
            var rect = (RectTransform)header.transform.parent;
            Activate(rect.gameObject);
            if (_headerUnits[index] != unit)
            {
                _headerUnits[index] = unit;
                rect.anchoredPosition = new Vector2(0f, -unit * Pitch);
            }

            if (_drawnHeaders[index] != category)
            {
                _drawnHeaders[index] = category;
                header.SetText(_categories.NameOf(category));
            }
        }

        private void ShowSlot(int index, in SkillRow row, int column, int unit)
        {
            if (index == _slots.Count)
            {
                MakeSlot();
            }

            var slot = _slots[index];
            Activate(slot.gameObject);
            var place = new Vector2Int(column, unit);
            if (_slotPlaces[index] != place)
            {
                _slotPlaces[index] = place;
                slot.Rect.anchoredPosition = new Vector2(column * Pitch, -unit * Pitch);
            }

            if (_slotDrags[index] != !_isPassive)
            {
                _slotDrags[index] = !_isPassive;
                slot.IsDraggable = !_isPassive;
            }

            bool isDimmed = !row.CanBeUsed;
            int level = row.MaxLevel > 1 ? row.SkillLevel : 0;
            if (_drawnSkills[index] != row.Skill || _drawnDims[index] != isDimmed || _drawnLevels[index] != level)
            {
                _drawnSkills[index] = row.Skill;
                _drawnDims[index] = isDimmed;
                _drawnLevels[index] = level;
                slot.Show(_looks.LookOf(row.Skill, default, isDimmed: isDimmed, skillLevel: level));
            }
        }

        /// <summary>The skill at its level, its next level's values and what raising it takes.</summary>
        private void ShowTooltip(int index)
        {
            var row = _shown[index];
            var slot = _slots[index];
            _skillTooltip.ShowKnown(slot.Rect, slot.Rect, row.Skill, row.SkillLevel, _user, row.Availability, _needsText.Of(row));
        }

        private void HideFrom(int headers, int slots)
        {
            for (int i = headers; i < _headers.Count; i++)
            {
                Deactivate(_headers[i].transform.parent.gameObject);
            }

            for (int i = slots; i < _slots.Count; i++)
            {
                Deactivate(_slots[i].gameObject);
            }
        }

        private void Activate(GameObject shown)
        {
            if (!shown.activeSelf)
            {
                shown.SetActive(true);
            }
        }

        private void Deactivate(GameObject hidden)
        {
            if (hidden.activeSelf)
            {
                hidden.SetActive(false);
            }
        }

        private void MakeHeader()
        {
            var header = Instantiate(HeaderTemplate, HeaderTemplate.parent, false);
            _headers.Add(header.GetComponentInChildren<TMP_Text>(true));
            _drawnHeaders.Add(null);
            _headerUnits.Add(null);
        }

        private void MakeSlot()
        {
            var slot = Instantiate(SlotTemplate, SlotTemplate.transform.parent, false);
            slot.Attach(_config);
            int index = _slots.Count;
            slot.Hovered = isOver => Hover(slot, index, isOver);
            slot.DragStarted = () => DragStarted?.Invoke(_skills[index], slot);
            slot.DragMoved = point => DragMoved?.Invoke(point);
            slot.DragEnded = over => DragEnded?.Invoke(over);
            _slots.Add(slot);
            _drawnSkills.Add(default);
            _drawnDims.Add(false);
            _drawnLevels.Add(0);
            _slotPlaces.Add(null);
            _slotDrags.Add(null);
        }

        private void Hover(SlotView slot, int index, bool isOver)
        {
            if (isOver)
            {
                _hovered = index;
            }
            else if (_hovered == index)
            {
                _hovered = -1;
            }

            if (isOver && index < _skills.Count)
            {
                ShowTooltip(index);
            }
            else if (_tooltip.Hovered == slot.Rect)
            {
                _tooltip.Hide();
            }
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            _hovered = -1;
            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered != null && _tooltip.Hovered.IsChildOf(transform))
            {
                _tooltip.Hide();
            }
        }
    }
}
