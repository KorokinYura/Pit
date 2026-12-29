using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Input;
using Pit.UI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// The save message (decision 68), over the windows: a centered box on whole units, not movable, with no close button,
    /// titled "Saved game". The main text, a note under it in the warning color (a failed save's reason cut at
    /// <see cref="UiConfig.MessageReasonRows"/> lines, whole in its tooltip), a repaired save's warnings in a scrolled list
    /// of <see cref="UiConfig.MessageWarningRows"/> rows, each cut line whole in its tooltip; the box's height follows them.
    /// Open folder and OK; after a failed save on the way out the same way without saving, and Stay. OK (or Stay) answers
    /// <c>Enter</c>, read here while open, and <c>Esc</c> (<see cref="TryClose"/>); a click outside does nothing. While
    /// it is open nothing else takes the pointer or a key (<see cref="Controls.OpenModal"/>).
    /// </summary>
    public sealed class MessageDialog : MonoBehaviour
    {
        [Tooltip("Over the whole screen, under the box: it keeps the pointer from everything else.")]
        public Image Shade = null!;
        public RectTransform Box = null!;
        public TMP_Text Title = null!;
        [Tooltip("The box's content rect, from its top left; the parts hang from its top left.")]
        public RectTransform Content = null!;
        [Tooltip("Behind the texts and the warnings; as tall as they are.")]
        public RectTransform Panel = null!;
        public TMP_Text Text = null!;
        [Tooltip("Under the text, in the warning color; cut with an ellipsis.")]
        public TMP_Text Note = null!;
        public HoverTip NoteTip = null!;
        public RectTransform WarningsHeader = null!;
        public TMP_Text WarningsLabel = null!;
        [Tooltip("The warnings' rows; it scrolls by whole rows (its step is LinePitch).")]
        public PixelScroll Warnings = null!;
        public MessageLine LineTemplate = null!;
        [Tooltip("Open folder, or the way out without saving.")]
        public TextButton ActionButton = null!;
        public HoverTip ActionTip = null!;
        [Tooltip("OK, or Stay: it closes the message.")]
        public TextButton CloseButton = null!;

        [Header("Layout in canvas units (manifest message)")]
        [Tooltip("A text line's height (message.text.lineH).")]
        public float LineHeight = 12f;
        [Tooltip("How far a text's rect starts above its line, and ends under its last.")]
        public float TextLift = 2f;
        [Tooltip("The main text's first line from the panel's top (message.text.y).")]
        public float TextTop = 6f;
        [Tooltip("From the main text's last line to the note (message.note.gap).")]
        public float NoteGap = 12f;
        [Tooltip("From the texts to the warnings' header (message.warnings.gap).")]
        public float WarningsGap = 8f;
        [Tooltip("From one warning row to the next (message.warnings.row.pitch).")]
        public float LinePitch = 14f;
        [Tooltip("Under the last part, inside the panel.")]
        public float PanelPadding = 6f;
        [Tooltip("From the panel to the buttons (message.buttons.gapAbove).")]
        public float ButtonsGap = 10f;
        [Tooltip("Between the two buttons (message.buttons.gap).")]
        public float ButtonGap = 6f;
        [Tooltip("A button is its label this much wider (message.buttons.pad), and at least ButtonMinWidth.")]
        public float ButtonPadding = 16f;
        public float ButtonMinWidth = 60f;
        [Tooltip("The content rect's top and bottom in the box (window.content).")]
        public float ContentTop = 25f;
        public float ContentBottom = 7f;

        private Controls _controls = null!;
        private Tooltip _tooltip = null!;
        private IFolderOpener _folders = null!;
        private IGameExit _exit = null!;
        private SaveMessageText _words = null!;
        private RowList<MessageLine> _lines = null!;
        private int _reasonRows;
        private uint _version;
        private SaveNotice? _notice;

        public bool IsOpen => _notice != null;

        /// <summary>The notice shown; null while closed.</summary>
        public SaveNotice? Shown => _notice;

        /// <summary>The warnings' rows: only those shown at once exist.</summary>
        public IReadOnlyList<MessageLine> Lines => _lines.Rows;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config, Controls controls, Tooltip tooltip, IFolderOpener folders, IGameExit exit, SaveMessageText words)
        {
            _controls = controls;
            _tooltip = tooltip;
            _folders = folders;
            _exit = exit;
            _words = words;
            _reasonRows = config.MessageReasonRows;
            Shade.color = config.ModalShadeColor;
            Title.color = config.TitleColor;
            Text.color = config.TextColor;
            Note.color = config.WarningColor;
            WarningsLabel.color = config.HotkeyColor;
            LineTemplate.Text.color = config.TextColor;
            NoteTip.Attach(tooltip, "", "");
            ActionTip.Attach(tooltip, "", "");
            ActionButton.Attach(config);
            CloseButton.Attach(config);
            ActionButton.onClick.AddListener(Act);
            CloseButton.onClick.AddListener(Close);
            _lines = new RowList<MessageLine>(Warnings, LineTemplate, LinePitch);
            _lines.Attach(config.MessageWarningRows, line => line.Attach(tooltip));
            gameObject.SetActive(false);
        }

        /// <summary>Shows a notice in place of what it showed, over everything, in the middle of the screen.</summary>
        public void Show(SaveNotice notice)
        {
            bool wasOpen = IsOpen;
            _notice = notice;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            float y = TextTop;
            y += Place(Text, y, LinesOf(Text, _words.TextOf(notice)));
            string note = _words.NoteOf(notice);
            Note.gameObject.SetActive(note.Length > 0);
            NoteTip.Say("", "");
            if (note.Length > 0)
            {
                y += NoteGap;
                int lines = LinesOf(Note, note);
                y += Place(Note, y, Math.Min(lines, _reasonRows));
                // Cut: the whole note in its tooltip.
                NoteTip.Say(lines > _reasonRows ? note : "", "");
            }

            y = PlaceWarnings(notice.Warnings, y);
            Panel.sizeDelta = new Vector2(Panel.sizeDelta.x, y + PanelPadding);
            PlaceButtons(notice, y + PanelPadding + ButtonsGap);
            Center();
            _tooltip.Hide();
            if (!wasOpen)
            {
                _controls.OpenModal();
            }
        }

        /// <summary>Answers OK (Stay after a failed save on the way out), as Esc does; false when nothing is shown.</summary>
        public bool TryClose()
        {
            if (!IsOpen)
            {
                return false;
            }

            Close();
            return true;
        }

        /// <summary>Every frame: Enter answers OK, the scrolled warnings are drawn, and the box stays in the middle of a screen that changes.</summary>
        public void Sync()
        {
            if (!IsOpen)
            {
                return;
            }

            if (_controls.Actions != null && _controls.Actions.Ui.Submit.WasPerformedThisFrame())
            {
                Close();
                return;
            }

            var warnings = _notice!.Warnings;
            if (warnings.Count > 0 && _lines.Place(warnings.Count, _version, default))
            {
                DrawLines(warnings);
            }

            Center();
        }

        private void Act()
        {
            if (_notice == null)
            {
                return;
            }

            if (_notice.Exit == SaveNoticeExit.Quit)
            {
                Close();
                _exit.QuitWithoutSaving();
                return;
            }

            if (_notice.Exit == SaveNoticeExit.Menu)
            {
                Close();
                _exit.LeaveWithoutSaving();
                return;
            }

            if (_notice.Folder.Length > 0)
            {
                _folders.Open(_notice.Folder);
            }
        }

        private void Close()
        {
            if (_notice == null)
            {
                return;
            }

            _notice = null;
            _lines.Forget();
            gameObject.SetActive(false);
            _controls.CloseModal();
        }

        /// <summary>The header and the rows, under the texts; returns the bottom of what is shown.</summary>
        private float PlaceWarnings(IReadOnlyList<string> warnings, float y)
        {
            bool hasWarnings = warnings.Count > 0;
            WarningsHeader.gameObject.SetActive(hasWarnings);
            Warnings.gameObject.SetActive(hasWarnings);
            _version++;
            _lines.Forget();
            if (!hasWarnings)
            {
                Warnings.verticalScrollbar.gameObject.SetActive(false);
                return y;
            }

            y += WarningsGap;
            WarningsHeader.anchoredPosition = new Vector2(WarningsHeader.anchoredPosition.x, -y);
            WarningsLabel.SetText("Warnings ({0})", warnings.Count);
            y += WarningsHeader.rect.height;
            int rows = Math.Min(warnings.Count, _lines.Rows.Count);
            var list = (RectTransform)Warnings.transform;
            list.anchoredPosition = new Vector2(list.anchoredPosition.x, -y);
            list.sizeDelta = new Vector2(list.sizeDelta.x, rows * LinePitch);
            var bar = Warnings.verticalScrollbar;
            bool isScrolled = warnings.Count > _lines.Rows.Count;
            bar.gameObject.SetActive(isScrolled);
            Warnings.vertical = isScrolled;
            var barRect = (RectTransform)bar.transform;
            barRect.anchoredPosition = new Vector2(barRect.anchoredPosition.x, -y);
            barRect.sizeDelta = new Vector2(barRect.sizeDelta.x, rows * LinePitch);
            _lines.Place(warnings.Count, _version, default);
            DrawLines(warnings);
            return y + rows * LinePitch;
        }

        private void DrawLines(IReadOnlyList<string> warnings)
        {
            for (int i = 0; i < _lines.Rows.Count; i++)
            {
                int place = _lines.PlaceOf(i);
                if (place >= 0)
                {
                    _lines.Rows[i].Show(warnings[place]);
                }
            }
        }

        /// <summary>The buttons at the content's bottom right, each as wide as its label and the padding.</summary>
        private void PlaceButtons(SaveNotice notice, float top)
        {
            string action = _words.ActionLabelOf(notice);
            string close = _words.CloseLabelOf(notice);
            ActionButton.Label.SetText(action);
            CloseButton.Label.SetText(close);
            ActionButton.interactable = notice.Exit != SaveNoticeExit.None || notice.Folder.Length > 0;
            ActionTip.Say(_words.ActionTipOf(notice), "");
            float right = Content.rect.width;
            right -= PlaceButton(CloseButton, close, right, top) + ButtonGap;
            PlaceButton(ActionButton, action, right, top);
            var button = (RectTransform)CloseButton.transform;
            Box.sizeDelta = new Vector2(Box.sizeDelta.x, ContentTop + top + button.rect.height + ContentBottom);
        }

        /// <returns>The button's width.</returns>
        private float PlaceButton(TextButton button, string label, float right, float top)
        {
            float width = Mathf.Max(ButtonMinWidth, Mathf.Ceil(button.Label.GetPreferredValues(label).x) + ButtonPadding);
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            rect.anchoredPosition = new Vector2(right - width, -top);
            return width;
        }

        /// <summary>A wrapped text, already set and measured (<see cref="LinesOf"/>), on its line, <paramref name="lines"/> tall (cut with its ellipsis past them); returns its height.</summary>
        private float Place(TMP_Text text, float line, int lines)
        {
            var rect = text.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -line + TextLift);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, lines * LineHeight + 2f * TextLift);
            return lines * LineHeight;
        }

        /// <summary>Sets the value; returns how many lines it wraps to at the text's width, uncut.</summary>
        private int LinesOf(TMP_Text text, string value)
        {
            var overflow = text.overflowMode;
            text.overflowMode = TextOverflowModes.Overflow;
            text.SetText(value);
            text.ForceMeshUpdate(true);
            int lines = text.textInfo.lineCount;
            text.overflowMode = overflow;
            return Math.Max(lines, 1);
        }

        /// <summary>In the middle of the canvas, on whole units.</summary>
        private void Center()
        {
            var middle = (((RectTransform)transform.parent).rect.size - Box.rect.size) / 2f;
            var place = new Vector2(Mathf.Floor(middle.x), Mathf.Floor(middle.y));
            // Called every open frame: a screen that didn't change writes nothing.
            if (Box.anchoredPosition != place)
            {
                Box.anchoredPosition = place;
            }
        }
    }
}
