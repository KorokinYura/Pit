using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Skills
{
    /// <summary>
    /// One tab of known skills: per category with a known skill a header one unit tall, then its skills' slots in rows,
    /// so the list scrolls by whole units. Headers and slots are made on demand and reused; each writes only what changed.
    /// It tells the window what the player did; it decides nothing.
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
        private readonly List<SlotView> _slots = new List<SlotView>();
        // What each slot shows; None: nothing drawn yet.
        private readonly List<ContentId> _drawnSkills = new List<ContentId>();
        private readonly List<TMP_Text> _headers = new List<TMP_Text>();
        // What each header shows; null: nothing drawn yet.
        private readonly List<SkillCategory?> _drawnHeaders = new List<SkillCategory?>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private bool _isPassive;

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
        public void Attach(UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, SkillTooltip skillTooltip)
        {
            _config = config;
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
            for (int i = 0; i < _slots.Count; i++)
            {
                _drawnSkills[i] = default;
                _slots[i].Forget();
                _slots[i].gameObject.SetActive(false);
            }

            for (int i = 0; i < _headers.Count; i++)
            {
                _drawnHeaders[i] = null;
                _headers[i].transform.parent.gameObject.SetActive(false);
            }

            Scroll.Rewind();
        }

        /// <param name="rows">The window's snapshot rows; the known ones of the tab's kind are shown.</param>
        /// <param name="order">The tab's categories in order; a skill of none of them goes under Other, last.</param>
        public void Show(IReadOnlyList<SkillRow> rows, bool isPassive, IReadOnlyList<SkillCategory> order)
        {
            _isPassive = isPassive;
            _skills.Clear();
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

                    ShowSlot(_skills.Count, row.Skill, column, unit);
                    _skills.Add(row.Skill);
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
            rect.gameObject.SetActive(true);
            rect.anchoredPosition = new Vector2(0f, -unit * Pitch);
            if (_drawnHeaders[index] != category)
            {
                _drawnHeaders[index] = category;
                header.SetText(NameOf(category));
            }
        }

        private void ShowSlot(int index, ContentId skill, int column, int unit)
        {
            if (index == _slots.Count)
            {
                MakeSlot();
            }

            var slot = _slots[index];
            slot.gameObject.SetActive(true);
            slot.Rect.anchoredPosition = new Vector2(column * Pitch, -unit * Pitch);
            slot.IsDraggable = !_isPassive;
            if (_drawnSkills[index] != skill)
            {
                _drawnSkills[index] = skill;
                slot.Show(_looks.LookOf(skill, default));
            }
        }

        private void HideFrom(int headers, int slots)
        {
            for (int i = headers; i < _headers.Count; i++)
            {
                _headers[i].transform.parent.gameObject.SetActive(false);
            }

            for (int i = slots; i < _slots.Count; i++)
            {
                _slots[i].gameObject.SetActive(false);
            }
        }

        private void MakeHeader()
        {
            var header = Instantiate(HeaderTemplate, HeaderTemplate.parent, false);
            _headers.Add(header.GetComponentInChildren<TMP_Text>(true));
            _drawnHeaders.Add(null);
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
        }

        private void Hover(SlotView slot, int index, bool isOver)
        {
            if (isOver && index < _skills.Count)
            {
                _skillTooltip.Show(slot.Rect, slot.Rect, _skills[index]);
            }
            else if (_tooltip.Hovered == slot.Rect)
            {
                _tooltip.Hide();
            }
        }

        private string NameOf(SkillCategory category)
        {
            return category switch
            {
                SkillCategory.Physical => "Physical",
                SkillCategory.Magic => "Magic",
                SkillCategory.Buff => "Buffs",
                SkillCategory.Debuff => "Debuffs",
                SkillCategory.Toggle => "Toggles",
                SkillCategory.Class => "Class",
                SkillCategory.Weapon => "Weapon",
                SkillCategory.Items => "Items",
                _ => "Other",
            };
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered != null && _tooltip.Hovered.IsChildOf(transform))
            {
                _tooltip.Hide();
            }
        }
    }
}
