using System;
using System.Collections.Generic;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Settings
{
    /// <summary>
    /// The settings window's content, on its prefab (manifest settings, decisions 60 to 62): the categories as rows on the
    /// left, the chosen one's row lit with a pointer toward the panel; on the right the panel with the category's title and
    /// its sections, each a header row and its lines, scrolled by whole lines when taller than the panel; Reset to defaults
    /// and the ways out of the game under them. Every category's rows are made once, when the view is made; a category switch only
    /// shows and hides them. It writes only what changed, tells <see cref="SettingsEdits"/> and <see cref="SettingsController"/> what the player did, and
    /// decides nothing.
    /// </summary>
    public sealed class SettingsView : MonoBehaviour, IViewReset
    {
        private const string WindowTitle = "Settings";
        private const string SaveAndQuitText = "Save and quit";
        private const string QuitText = "Quit";
        private const string SaveAndLeaveText = "Save and leave to menu";
        private const string LeaveText = "Leave to menu";

        public WindowView Frame = null!;
        [Tooltip("An inactive category row (its label a child); the column makes one per category from it, CategoryPitch apart.")]
        public ChoiceButton CategoryTemplate = null!;
        [Tooltip("From one category row to the next, down.")]
        public float CategoryPitch;
        [Tooltip("On the chosen category's row, toward the panel; placed for the first row.")]
        public Image Pointer = null!;
        [Tooltip("The chosen category's name, at the panel's top.")]
        public TMP_Text Title = null!;
        [Tooltip("The sections' area; it scrolls by whole lines (its step is LinePitch). Its scroll bar shows only while a category is taller.")]
        public PixelScroll Lines = null!;
        [Tooltip("An inactive section header row (its label a child), in the lines' content.")]
        public RectTransform HeaderTemplate = null!;
        [Tooltip("From a section header's top to its first line's.")]
        public float SectionFirst;
        [Tooltip("From a section's last line's bottom to the next section's header.")]
        public float SectionGap;
        [Tooltip("From one line to the next, down.")]
        public float LinePitch;
        [Tooltip("Inactive line templates, one per kind, in the lines' content.")]
        public SettingsLineView SwitchTemplate = null!;
        public SettingsLineView ChoiceTemplate = null!;
        public SettingsLineView StepperTemplate = null!;
        public SettingsLineView NoteTemplate = null!;
        [Tooltip("A choice's button, and its width when a label needs more (manifest settings.line.choice w, wideW).")]
        public float ChoiceWidth;
        public float ChoiceWideWidth;
        [Tooltip("Between two choice buttons, and between a line's label and its controls.")]
        public float ChoiceGap;
        [Tooltip("Off while the open category already has its defaults.")]
        public TextButton Reset = null!;
        [Tooltip("'Save and quit', or 'Quit' while nothing would be saved.")]
        public TextButton Quit = null!;
        [Tooltip("'Save and leave to menu', or 'Leave to menu' while nothing would be saved.")]
        public TextButton Leave = null!;

        private readonly List<ChoiceButton> _categories = new List<ChoiceButton>();
        private readonly List<TMP_Text> _categoryLabels = new List<TMP_Text>();
        // Per category: its rows (headers and lines), its lines, its content's height.
        private readonly List<List<RectTransform>> _rows = new List<List<RectTransform>>();
        private readonly List<List<SettingsLineView>> _lines = new List<List<SettingsLineView>>();
        private readonly List<float> _heights = new List<float>();
        private IReadOnlyList<SettingsCategory> _shownCategories = Array.Empty<SettingsCategory>();
        private UiConfig _config = null!;
        private Vector2 _pointerPlace;
        // What was drawn last; null for nothing since the view was made or forgotten.
        private bool? _isResetUsable;
        private bool? _canSave;

        /// <summary>The category whose lines show; -1 before the first <see cref="Show"/>.</summary>
        public int Shown { get; private set; } = -1;

        /// <summary>The categories' rows, made once.</summary>
        public IReadOnlyList<ChoiceButton> Categories => _categories;

        public Action<int>? CategoryClicked { get; set; }

        /// <summary>A line's control was clicked: the line and the value it asks for.</summary>
        public Action<SettingsLine, int>? LineChanged { get; set; }

        public Action? ResetClicked { get; set; }

        public Action? QuitClicked { get; set; }

        public Action? LeaveClicked { get; set; }

        /// <summary>A category's line rows, made once, in order.</summary>
        public IReadOnlyList<SettingsLineView> LinesOf(int category)
        {
            return _lines[category];
        }

        /// <summary>Once, when the view is made: a row per category and every category's header and line rows, hidden, and the buttons.</summary>
        public void Attach(UiConfig config, Tooltip tooltip, IReadOnlyList<SettingsCategory> categories)
        {
            _config = config;
            _shownCategories = categories;
            Frame.SetTitle(WindowTitle);
            Title.color = config.TitleColor;
            _pointerPlace = Pointer.rectTransform.anchoredPosition;
            Lines.Step = LinePitch;
            foreach (var template in new Component[] { CategoryTemplate, HeaderTemplate, SwitchTemplate, ChoiceTemplate, StepperTemplate, NoteTemplate })
            {
                template.gameObject.SetActive(false);
            }

            for (int i = 0; i < categories.Count; i++)
            {
                AddCategory(categories[i], i, config, tooltip);
            }

            Reset.Attach(config);
            Reset.onClick.AddListener(() => ResetClicked?.Invoke());
            Quit.Attach(config);
            Quit.onClick.AddListener(() => QuitClicked?.Invoke());
            Leave.Attach(config);
            Leave.onClick.AddListener(() => LeaveClicked?.Invoke());
        }

        /// <summary>
        /// Shows a category: its row chosen with the pointer, its title, only its rows, the panel back at its top (the scroll
        /// rect shows its bar while the category is taller than the panel). The one shown already changes nothing.
        /// </summary>
        public void Show(int category)
        {
            if (category == Shown)
            {
                return;
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                bool isShown = i == category;
                foreach (var row in _rows[i])
                {
                    row.gameObject.SetActive(isShown);
                }

                _categories[i].Choose(isShown);
                _categoryLabels[i].color = isShown ? _config.ChosenColor : _config.TextColor;
            }

            Shown = category;
            Title.SetText(_shownCategories[category].Name);
            Pointer.rectTransform.anchoredPosition = _pointerPlace + new Vector2(0f, -category * CategoryPitch);
            var content = Lines.content;
            content.sizeDelta = new Vector2(content.sizeDelta.x, _heights[category]);
            Lines.Rewind();
        }

        /// <summary>Every frame: Reset to defaults usable or off, written only when it changed.</summary>
        public void DrawReset(bool isUsable)
        {
            if (isUsable != _isResetUsable)
            {
                _isResetUsable = isUsable;
                Reset.interactable = isUsable;
            }
        }

        /// <summary>Every frame: the ways out, which don't speak of saving while the session can't save, written only when it changed.</summary>
        public void DrawExits(bool canSave)
        {
            if (canSave != _canSave)
            {
                _canSave = canSave;
                Quit.Label.SetText(canSave ? SaveAndQuitText : QuitText);
                Leave.Label.SetText(canSave ? SaveAndLeaveText : LeaveText);
            }
        }

        /// <summary>Once, for the main menu: there is no game to leave.</summary>
        public void HideExits()
        {
            Quit.gameObject.SetActive(false);
            Leave.gameObject.SetActive(false);
        }

        /// <summary>Nothing of the last opening: no category shown, every value drawn anew, no listener.</summary>
        public void Forget()
        {
            CategoryClicked = null;
            LineChanged = null;
            ResetClicked = null;
            QuitClicked = null;
            LeaveClicked = null;
            Shown = -1;
            _isResetUsable = null;
            _canSave = null;
            foreach (var lines in _lines)
            {
                foreach (var line in lines)
                {
                    line.Forget();
                }
            }
        }

        private void AddCategory(SettingsCategory category, int index, UiConfig config, Tooltip tooltip)
        {
            var button = Instantiate(CategoryTemplate, CategoryTemplate.transform.parent, false);
            button.name = category.Name;
            var place = (RectTransform)button.transform;
            place.anchoredPosition += new Vector2(0f, -index * CategoryPitch);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.SetText(category.Name);
            button.onClick.AddListener(() => CategoryClicked?.Invoke(index));
            button.gameObject.SetActive(true);
            _categories.Add(button);
            _categoryLabels.Add(label);
            // The pointer stays over the rows.
            Pointer.transform.SetAsLastSibling();

            var rows = new List<RectTransform>();
            var lines = new List<SettingsLineView>();
            float y = 0f;
            foreach (var section in category.Sections)
            {
                var header = Instantiate(HeaderTemplate, HeaderTemplate.parent, false);
                header.name = section.Title;
                header.anchoredPosition = new Vector2(HeaderTemplate.anchoredPosition.x, -y);
                var title = header.GetComponentInChildren<TMP_Text>(true);
                title.SetText(section.Title);
                title.color = config.HotkeyColor;
                rows.Add(header);
                float lineY = y + SectionFirst;
                foreach (var line in section.Lines)
                {
                    var view = Instantiate(TemplateOf(line.Kind), SwitchTemplate.transform.parent, false);
                    view.name = line.Label;
                    var rect = (RectTransform)view.transform;
                    rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -lineY);
                    view.Bind(line, config, tooltip, ChoiceWidth, ChoiceWideWidth, ChoiceGap, (changed, value) => LineChanged?.Invoke(changed, value));
                    rows.Add(rect);
                    lines.Add(view);
                    lineY += LinePitch;
                }

                // The last line's bottom, then the gap.
                float bottom = section.Lines.Count > 0 ? lineY - LinePitch + ((RectTransform)SwitchTemplate.transform).rect.height : y + header.rect.height;
                y = bottom + SectionGap;
            }

            _rows.Add(rows);
            _lines.Add(lines);
            _heights.Add(Mathf.Max(0f, y - SectionGap));
        }

        private SettingsLineView TemplateOf(SettingsLineKind kind)
        {
            switch (kind)
            {
                case SettingsLineKind.Switch:
                    return SwitchTemplate;
                case SettingsLineKind.Choice:
                    return ChoiceTemplate;
                case SettingsLineKind.Stepper:
                    return StepperTemplate;
                default:
                    return NoteTemplate;
            }
        }
    }
}
