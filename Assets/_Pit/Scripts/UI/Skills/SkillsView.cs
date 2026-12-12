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

namespace Pit.UI.Skills
{
    /// <summary>
    /// The skills window's content, on its prefab: three tabs, the known active and passive skills as grids by category
    /// and the skills to learn as a list of rows. Every tab is drawn on a new snapshot; a tab switch only shows another.
    /// It tells <see cref="SkillsController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class SkillsView : MonoBehaviour, IViewReset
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

        // The categories of each grid, in the order of their headers.
        private readonly SkillCategory[] _activeOrder = { SkillCategory.Physical, SkillCategory.Magic, SkillCategory.Buff, SkillCategory.Debuff, SkillCategory.Toggle };
        private readonly SkillCategory[] _passiveOrder = { SkillCategory.Class, SkillCategory.Weapon, SkillCategory.Items };
        private readonly List<SkillRowView> _rows = new List<SkillRowView>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private uint _version;
        private FixedString64Bytes _name;
        // The Learn list's shown rows.
        private int _rowCount;

        /// <summary>Every row of the Learn list made so far; those past the skills to learn are hidden.</summary>
        public IReadOnlyList<SkillRowView> Rows => _rows;

        /// <summary>The tab shown.</summary>
        public SkillTab Tab { get; private set; }

        public Action<ContentId>? LearnClicked { get; set; }

        /// <summary>A known active skill is dragged from its slot, to go on the bar.</summary>
        public Action<ContentId, SlotView>? DragStarted { get; set; }

        /// <summary>The drag's pointer moved to a screen point.</summary>
        public Action<Vector2>? DragMoved { get; set; }

        /// <summary>The drag ended over an object, or over none.</summary>
        public Action<GameObject?>? DragEnded { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, SkillTooltip skillTooltip)
        {
            _config = config;
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            Template.gameObject.SetActive(false);
            TitleTip.Attach(tooltip);
            NothingToLearn.color = config.DisabledTextColor;
            foreach (var grid in new[] { ActiveGrid, PassiveGrid })
            {
                grid.Attach(config, assets, looks, tooltip, skillTooltip);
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
            _rowCount = 0;
            LearnClicked = null;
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
        /// <param name="held">The skills that an order to learn just went out for.</param>
        public void Draw(ObservableData<SkillsSnapshot> data, TickHold<ContentId> held)
        {
            var skills = data.Value;
            if (data.Version != _version)
            {
                _version = data.Version;
                DrawTitle(skills.Name);
                ActiveGrid.Show(skills.Rows, false, _activeOrder);
                PassiveGrid.Show(skills.Rows, true, _passiveOrder);
                DrawRows(skills);
            }

            for (int i = 0; i < _rowCount; i++)
            {
                _rows[i].Hold(held.IsHeld(_rows[i].Drawn.Skill));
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
            ShowBody(ActiveGrid, tab == SkillTab.Active);
            ShowBody(PassiveGrid, tab == SkillTab.Passive);
            ShowBody(LearnScroll, tab == SkillTab.Learn);
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool isChosen = i == (int)tab;
                Tabs[i].Choose(isChosen);
                TabLabels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
                // The chosen tab joins the list under it; the others stand on its edge, a pixel higher.
                var rect = (RectTransform)Tabs[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, isChosen ? 0f : 1f);
            }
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

        /// <summary>The class's skills not known yet, in its order.</summary>
        private void DrawRows(SkillsSnapshot skills)
        {
            _rowCount = 0;
            for (int i = 0; i < skills.Rows.Count; i++)
            {
                if (!skills.Rows[i].IsLearnable)
                {
                    continue;
                }

                if (_rowCount == _rows.Count)
                {
                    MakeRow();
                }

                var row = _rows[_rowCount++];
                row.gameObject.SetActive(true);
                row.Show(skills.Rows[i], skills.IsDead);
            }

            for (int i = _rowCount; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }

            NothingToLearn.gameObject.SetActive(_rowCount == 0);
        }

        private void MakeRow()
        {
            var row = Instantiate(Template, Template.transform.parent, false);
            row.Attach(_config, _assets, _looks, _tooltip, _skillTooltip);
            row.Learn.onClick.AddListener(() => LearnClicked?.Invoke(row.Drawn.Skill));
            _rows.Add(row);
        }
    }
}
