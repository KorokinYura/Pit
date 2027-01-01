using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Skills
{
    /// <summary>
    /// The skills window's content, on its prefab: three tabs, the known active and passive skills as grids by category
    /// and, as a list of rows, the skills to learn and the next level of each known skill below its maximum, by the
    /// character level they need. Every tab is drawn on a new snapshot; a tab switch only shows another.
    /// When the Learn list changes while the pointer is on one of its buttons, none of them works until the pointer is away
    /// from the click or the wheel turns: another skill may have come under it, and the next click was meant for what stood there.
    /// It tells <see cref="SkillsController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class SkillsView : MonoBehaviour, IViewReset, IPointerMoveHandler
    {
        private const string Kind = "Skills";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Active, Passive and Learn, in SkillTab's order; no navigation, so a click leaves none selected.")]
        public ChoiceButton[] Tabs = null!;
        [Tooltip("The tabs' names, in the same order.")]
        public TMP_Text[] TabLabels = null!;
        [Tooltip("The Active tab's body.")]
        public SkillGridView ActiveGrid = null!;
        [Tooltip("The Passive tab's body.")]
        public SkillGridView PassiveGrid = null!;
        [Tooltip("The Learn tab's list; it scrolls by whole rows.")]
        public PixelScroll LearnScroll = null!;
        [Tooltip("An inactive row; the Learn list makes its rows from it.")]
        public SkillRowView Template = null!;
        [Tooltip("In the Learn list when nothing is left to learn.")]
        public TMP_Text NothingToLearn = null!;

        private readonly SkillCategories _categories = new SkillCategories();
        private readonly List<SkillRowView> _rows = new List<SkillRowView>();
        private UiConfig _config = null!;
        private TabStrip _tabs = null!;
        private ContentAssetIndex _assets = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private SkillNeedsText _needsText = null!;
        private uint _version;
        private FixedString64Bytes _name;
        // The snapshot's rows that the Learn list shows, by index, in its order; its shown rows are as many.
        private readonly List<int> _listed = new List<int>();
        // The list changed under the pointer on a button, and the pointer hasn't gone away since.
        private bool _isGuarded;

        /// <summary>Every row of the Learn list made so far; those past what the list holds are hidden.</summary>
        public IReadOnlyList<SkillRowView> Rows => _rows;

        /// <summary>The tab shown.</summary>
        public SkillTab Tab { get; private set; }

        public Action<ContentId>? LearnClicked { get; set; }

        /// <summary>A known skill's Raise, on its next level's row.</summary>
        public Action<ContentId>? RaiseClicked { get; set; }

        /// <summary>A known active skill is dragged from its slot, to go on the bar.</summary>
        public Action<ContentId, SlotView>? DragStarted { get; set; }

        /// <summary>The drag's pointer moved to a screen point.</summary>
        public Action<Vector2>? DragMoved { get; set; }

        /// <summary>The drag ended over an object, or over none.</summary>
        public Action<GameObject?>? DragEnded { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, SkillTooltip skillTooltip, SkillNeedsText needsText)
        {
            _config = config;
            _tabs = new TabStrip(Tabs, TabLabels, config);
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            _needsText = needsText;
            Template.gameObject.SetActive(false);
            LearnScroll.Turned = () => _isGuarded = false;
            TitleTip.Attach(tooltip);
            NothingToLearn.color = config.DisabledTextColor;
            foreach (var grid in new[] { ActiveGrid, PassiveGrid })
            {
                grid.Attach(config, assets, looks, tooltip, skillTooltip, _categories);
                grid.DragStarted = (skill, slot) => DragStarted?.Invoke(skill, slot);
                grid.DragMoved = point => DragMoved?.Invoke(point);
                grid.DragEnded = over => DragEnded?.Invoke(over);
            }

            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = (SkillTab)i;
                TabLabels[i].SetText(tab.ToString());
                Tabs[i].onClick.AddListener(() => ShowTab(tab));
            }

            Present(SkillTab.Active);
        }

        /// <summary>Nothing of the last opening: on Active, no row or slot drawn, every list at its top.</summary>
        public void Forget()
        {
            _version = 0;
            _name = default;
            _listed.Clear();
            _isGuarded = false;
            LearnClicked = null;
            RaiseClicked = null;
            DragStarted = null;
            DragMoved = null;
            DragEnded = null;
            foreach (var row in _rows)
            {
                row.Forget();
                row.gameObject.SetActive(false);
            }

            ActiveGrid.Forget();
            PassiveGrid.Forget();
            LearnScroll.Rewind();
            Present(SkillTab.Active);
        }

        /// <summary>Draws what changed since the last draw.</summary>
        /// <param name="held">The skills that an order to learn or raise just went out for.</param>
        public void Draw(ObservableData<SkillsSnapshot> data, TickHold<ContentId> held)
        {
            var skills = data.Value;
            if (data.Version != _version)
            {
                _version = data.Version;
                DrawTitle(skills.Name);
                ActiveGrid.Show(skills.Rows, false, skills.User);
                PassiveGrid.Show(skills.Rows, true, skills.User);
                DrawRows(skills);
            }

            for (int i = 0; i < _listed.Count; i++)
            {
                _rows[i].Hold(_isGuarded || held.IsHeld(_rows[i].Drawn.Skill));
            }
        }

        /// <summary>
        /// A pointer gone the drag threshold away from its last press aims anew; a hand that double clicks shifts it less, and
        /// one that holds a press from before doesn't aim.
        /// </summary>
        public void OnPointerMove(PointerEventData pointer)
        {
            if (!_isGuarded)
            {
                return;
            }

            float reach = EventSystem.current.pixelDragThreshold;
            if (pointer.pointerPress == null && (pointer.position - pointer.pressPosition).sqrMagnitude >= reach * reach)
            {
                _isGuarded = false;
            }
        }

        /// <summary>Shows one tab's body; the others keep what they drew.</summary>
        public void ShowTab(SkillTab tab)
        {
            if (tab != Tab)
            {
                Present(tab);
            }
        }

        private void Present(SkillTab tab)
        {
            Tab = tab;
            _isGuarded &= tab == SkillTab.Learn;
            ShowBody(ActiveGrid, tab == SkillTab.Active);
            ShowBody(PassiveGrid, tab == SkillTab.Passive);
            ShowBody(LearnScroll, tab == SkillTab.Learn);
            _tabs.Choose((int)tab);
        }

        /// <summary>A hidden body takes the tooltip of what was hovered in it along.</summary>
        private void ShowBody(Component body, bool isShown)
        {
            body.gameObject.SetActive(isShown);
            // The tooltip may be gone before this, with the scene.
            if (!isShown && _tooltip != null && _tooltip.Hovered != null && _tooltip.Hovered.IsChildOf(body.transform))
            {
                _tooltip.Hide();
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

        /// <summary>The skills to learn and the known ones to raise, by the character level they need.</summary>
        private void DrawRows(SkillsSnapshot skills)
        {
            bool isOnButton = false;
            for (int i = 0; i < _rows.Count; i++)
            {
                isOnButton |= _rows[i].IsButtonHovered;
            }

            int shown = _listed.Count;
            _listed.Clear();
            ListByLevel(skills.Rows);
            bool isChanged = _listed.Count != shown;
            for (int i = 0; i < _listed.Count; i++)
            {
                if (i == _rows.Count)
                {
                    MakeRow();
                }

                var row = _rows[i];
                var listed = skills.Rows[_listed[i]];
                isChanged |= i < shown && (row.Drawn.Skill != listed.Skill || row.Drawn.IsRaisable != listed.IsRaisable);
                row.gameObject.SetActive(true);
                row.Show(listed, skills.IsDead, skills.User);
            }

            for (int i = _listed.Count; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }

            NothingToLearn.gameObject.SetActive(_listed.Count == 0);
            _isGuarded |= isOnButton && isChanged;
        }

        /// <summary>Puts each skill to learn or raise after the listed ones that need no higher level, so equal ones keep the class's order.</summary>
        private void ListByLevel(IReadOnlyList<SkillRow> rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (!rows[i].IsLearnable && !rows[i].IsRaisable)
                {
                    continue;
                }

                int place = _listed.Count;
                while (place > 0 && rows[_listed[place - 1]].Level > rows[i].Level)
                {
                    place--;
                }

                _listed.Insert(place, i);
            }
        }

        private void MakeRow()
        {
            var row = Instantiate(Template, Template.transform.parent, false);
            row.Attach(_config, _assets, _looks, _tooltip, _skillTooltip, _needsText);
            row.Learn.onClick.AddListener(() => Press(row.Drawn));
            _rows.Add(row);
        }

        private void Press(in SkillRow row)
        {
            var clicked = row.IsRaisable ? RaiseClicked : LearnClicked;
            clicked?.Invoke(row.Skill);
        }
    }
}
