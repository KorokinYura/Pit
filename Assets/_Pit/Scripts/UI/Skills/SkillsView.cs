using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using UnityEngine;

namespace Pit.UI.Skills
{
    /// <summary>
    /// The skills window's content, on its prefab: a list of skills, whose rows it makes on demand. It tells
    /// <see cref="SkillsController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class SkillsView : MonoBehaviour, IViewReset
    {
        private const string Kind = "Skills";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("The list; it scrolls by whole rows.")]
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive row; the list makes its rows from it.")]
        public SkillRowView Template = null!;

        private readonly List<SkillRowView> _rows = new List<SkillRowView>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private uint _version;
        private FixedString64Bytes _name;

        /// <summary>Every row made so far; those past the class's are hidden.</summary>
        public IReadOnlyList<SkillRowView> Rows => _rows;

        public Action<ContentId>? LearnClicked { get; set; }

        /// <summary>A skill that goes on the bar is dragged.</summary>
        public Action<SkillRowView>? DragStarted { get; set; }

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
        }

        /// <summary>Nothing of the last opening: no row drawn, the list at its top.</summary>
        public void Forget()
        {
            _version = 0;
            _name = default;
            LearnClicked = null;
            DragStarted = null;
            DragMoved = null;
            DragEnded = null;
            foreach (var row in _rows)
            {
                row.Forget();
                row.gameObject.SetActive(false);
            }

            Scroll.Rewind();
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
                DrawRows(skills);
            }

            for (int i = 0; i < skills.Rows.Count; i++)
            {
                _rows[i].Hold(held.IsHeld(skills.Rows[i].Skill));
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

        private void DrawRows(SkillsSnapshot skills)
        {
            for (int i = 0; i < skills.Rows.Count; i++)
            {
                if (i == _rows.Count)
                {
                    MakeRow();
                }

                _rows[i].gameObject.SetActive(true);
                _rows[i].Show(skills.Rows[i], skills.IsDead);
            }

            for (int i = skills.Rows.Count; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }
        }

        private void MakeRow()
        {
            var row = Instantiate(Template, Template.transform.parent, false);
            row.Attach(_config, _assets, _looks, _tooltip, _skillTooltip);
            row.Learn.onClick.AddListener(() => LearnClicked?.Invoke(row.Drawn.Skill));
            row.Slot.DragStarted = () => DragStarted?.Invoke(row);
            row.Slot.DragMoved = point => DragMoved?.Invoke(point);
            row.Slot.DragEnded = over => DragEnded?.Invoke(over);
            _rows.Add(row);
        }
    }
}
