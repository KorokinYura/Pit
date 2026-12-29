using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.Tests.Support;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Pit.Tests.UI
{
    /// <summary>Decision 68: the save message, its words for each kind, its keys, its warnings and its place on the smallest screen.</summary>
    public sealed class MessageDialogTests
    {
        private const string Folder = "E:/Games/Pit saves";

        private GroupPanelStage _stage = null!;

        private MessageDialog Message => _stage.Parts.Message;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Shows_TitleTextNoteWarnings_OkEnterEscClose_KeysAndPointerTaken_OutsideClickNothing()
        {
            using var input = new EditModeInput();
            _stage.Controls.Start();
            var config = _stage.Ui.Config;
            var notice = new SaveNotice(SaveNoticeKind.SetAsideBackupLoaded, Folder, new[] { "save.json.broken", "save.json.before-repair" }, new[] { "Item 'x' is unknown; it is skipped.", "Character 'a' lost a skill." });

            Message.Show(notice);
            Assert.That(Message.IsOpen && Message.gameObject.activeSelf, Is.True);
            Assert.That(Message.Title.text, Is.EqualTo("Saved game"));
            Assert.That(Message.Text.text, Is.EqualTo("The save could not be read. It was renamed to save.json.broken, and its backup was loaded instead. The backup as it was before its repairs is kept as save.json.before-repair."));
            Assert.That(Message.Note.text, Is.EqualTo("Progress since the backup was written is lost."));
            Assert.That((Message.Text.color, Message.Note.color), Is.EqualTo((config.TextColor, config.WarningColor)));
            Assert.That(Message.WarningsLabel.text, Is.EqualTo("Warnings (2)"));
            Assert.That(Message.Lines.Where(line => line.gameObject.activeSelf).Select(line => line.Text.text), Is.EqualTo(notice.Warnings));
            Assert.That((Message.ActionButton.Label.text, Message.CloseButton.Label.text), Is.EqualTo(("Open folder", "OK")));
            Assert.That(Message.Warnings.verticalScrollbar.gameObject.activeSelf, Is.False, "two rows need no scroll bar");
            foreach (var text in Message.GetComponentsInChildren<TMP_Text>())
            {
                Assert.That(text.richText, Is.False, $"{text.name}: a file name or a reason is never read as markup");
            }

            // Over everything, keys and pointer taken; a click outside does nothing.
            Assert.That(_stage.Controls.IsModal, Is.True);
            Assert.That(Message.transform.GetSiblingIndex(), Is.EqualTo(Message.transform.parent.childCount - 1));
            Assert.That(Message.Shade.rectTransform.rect.size, Is.EqualTo(((RectTransform)_stage.Ui.Canvas.transform).rect.size));
            Assert.That(Message.Shade.raycastTarget && Message.Box.GetComponent<Graphic>().raycastTarget, Is.True);
            Assert.That(Message.Shade.color, Is.EqualTo(config.ModalShadeColor));
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(Message.Shade.gameObject), Is.Null, "nothing answers a click outside");
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(Message.Box.gameObject), Is.Null);
            input.Press(Key.Space);
            Assert.That(_stage.Controls.IsPressed(_stage.Controls.Actions!.World.ToggleAuto), Is.False, "the game's keys wait");
            input.Release();
            _stage.Click(Message.Shade);
            Assert.That(Message.IsOpen, Is.True, "outside");

            Message.CloseButton.onClick.Invoke();
            Assert.That(Message.IsOpen || Message.gameObject.activeSelf || _stage.Controls.IsModal, Is.False, "OK");

            Message.Show(notice);
            input.Press(Key.Enter);
            Message.Sync();
            input.Release();
            Assert.That(Message.IsOpen, Is.False, "Enter");
            Message.Show(notice);
            input.Press(Key.NumpadEnter);
            Message.Sync();
            input.Release();
            Assert.That(Message.IsOpen, Is.False, "the keypad's Enter");

            Message.Show(notice);
            Assert.That(Message.TryClose(), Is.True, "Esc");
            Assert.That(Message.TryClose(), Is.False);
            Assert.That(_stage.Controls.IsModal, Is.False);
        }

        /// <summary>Esc goes to the message before everything else (decision 68), then on in the usual order.</summary>
        [Test]
        public void Esc_MessageFirst_ThenTheQuestion()
        {
            using var stage = new GroupsWindowStage();
            using var input = new EditModeInput();
            using var bar = new BottomBarStage();
            var loop = stage.CreateLoop(bar);
            var parts = stage.Panel.Parts;
            stage.Panel.Controls.Start();
            stage.Open();
            parts.Confirm.Ask(stage.View, "Title", "Question?", () => Assert.Fail("not asked"));
            parts.Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, Folder));

            input.Press(Key.Escape);
            loop.LateTick();
            input.Release();
            Assert.That((parts.Message.IsOpen, parts.Confirm.IsOpen), Is.EqualTo((false, true)), "the message first");
            stage.Panel.Controls.Tick();
            input.Press(Key.Escape);
            loop.LateTick();
            Assert.That(parts.Confirm.IsOpen, Is.False, "then the question");
        }

        [Test]
        public void ManyWarnings_Scroll_CutLinesWholeInTooltip()
        {
            string longest = "Character '" + new string('m', 30) + "' has an item that no longer exists in the game; it is left out of the bag.";
            var warnings = Enumerable.Range(0, 10).Select(i => i == 5 ? longest : $"Warning {i}.").ToArray();
            int rows = _stage.Ui.Config.MessageWarningRows;
            Message.Show(new SaveNotice(SaveNoticeKind.Repaired, Folder, new[] { "save.json.before-repair" }, warnings));
            Canvas.ForceUpdateCanvases();

            Assert.That(Message.WarningsLabel.text, Is.EqualTo("Warnings (10)"));
            Assert.That(Message.Lines.Count, Is.EqualTo(rows), "only the rows shown at once exist");
            Assert.That(Shown(), Is.EqualTo(warnings.Take(rows)));
            Assert.That(Message.Warnings.verticalScrollbar.gameObject.activeSelf, Is.True, "more warnings than rows");
            Assert.That(((RectTransform)Message.Warnings.transform).rect.height, Is.EqualTo(rows * Message.LinePitch));

            Message.Warnings.content.anchoredPosition = new Vector2(0f, 3 * Message.LinePitch);
            Message.Sync();
            Assert.That(Shown(), Is.EqualTo(warnings.Skip(3).Take(rows)), "scrolled by three rows");

            var cut = Message.Lines.Single(line => line.gameObject.activeSelf && line.Text.text == longest);
            cut.Text.ForceMeshUpdate();
            Assert.That(cut.Text.preferredWidth, Is.GreaterThan(cut.Text.rectTransform.rect.width), "precondition: the line is cut");
            Assert.That(cut.Text.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            _stage.Hover(cut.Tip);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(longest), "the whole line");
            _stage.Leave(cut.Tip);
            var whole = Message.Lines.First(line => line.gameObject.activeSelf && line.Text.text != longest);
            _stage.Hover(whole.Tip);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.False, "a line that fits has no tooltip");
        }

        /// <summary>Review Focus 5 of M5c: every kind, with the widest texts, fits the smallest canvas, and its parts stay in the box.</summary>
        [Test]
        public void Message_LongReason_FitsAtSmallestCanvas()
        {
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(960f, 540f);
            string reason = string.Join(" ", Enumerable.Repeat("The process cannot access the file 'C:/Users/somebody/AppData/LocalLow/Pit/save.json.tmp' because it is being used by another process.", 3));
            string[] files = { "save.json.broken.12", "save.json.broken.13", "save.json.before-repair.12" };
            var warnings = Enumerable.Range(0, 12).Select(i => $"Character '{new string('m', 24)}' has an unknown item {i}; it is skipped.").ToArray();
            int reasonRows = _stage.Ui.Config.MessageReasonRows;
            var notices = new[]
            {
                new SaveNotice(SaveNoticeKind.SetAsideBackupLoaded, Folder, new[] { files[0], files[2] }, warnings),
                new SaveNotice(SaveNoticeKind.SetAsideNewGame, Folder, new[] { files[0], files[1] }),
                new SaveNotice(SaveNoticeKind.Repaired, Folder, new[] { files[2] }, warnings),
                new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: reason),
                new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: reason, exit: SaveNoticeExit.Quit),
                new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: reason, exit: SaveNoticeExit.Menu),
                new SaveNotice(SaveNoticeKind.NotSaving, Folder, warnings: warnings),
            };
            Assert.That(notices.Select(notice => notice.Kind).Distinct(), Is.EquivalentTo(Enum.GetValues(typeof(SaveNoticeKind))), "every kind");

            foreach (var notice in notices)
            {
                string where = $"{notice.Kind}{(notice.Exit != SaveNoticeExit.None ? $" ({notice.Exit})" : "")}";
                Message.Show(notice);
                Canvas.ForceUpdateCanvases();
                var screen = Bounds(canvas);
                var box = Bounds(Message.Box);
                Assert.That(screen.Contains(box.min) && screen.Contains(box.max), Is.True, $"{where}: on the screen");
                var panel = Bounds(Message.Panel);
                foreach (var text in new[] { Message.Text, Message.Note, Message.WarningsLabel }.Where(text => text.gameObject.activeInHierarchy))
                {
                    text.ForceMeshUpdate();
                    // A wrapped text's preferred width is its unwrapped one: each drawn line is measured instead.
                    for (int line = 0; line < text.textInfo.lineCount; line++)
                    {
                        Assert.That(text.textInfo.lineInfo[line].width, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.01f), $"{where}: {text.name} line {line}");
                    }

                    Assert.That(Inside(Bounds(text.rectTransform), panel), Is.True, $"{where}: {text.name} in the panel");
                }

                Message.Text.ForceMeshUpdate();
                Assert.That(Message.Text.isTextOverflowing, Is.False, $"{where}: the whole text");
                Assert.That(Message.Text.preferredHeight, Is.LessThanOrEqualTo(Message.Text.rectTransform.rect.height + 0.01f), $"{where}: the text's rect as tall as its lines");
                if (notice.Kind == SaveNoticeKind.WriteFailed)
                {
                    Message.Note.ForceMeshUpdate();
                    Assert.That(Message.Note.textInfo.lineCount, Is.LessThanOrEqualTo(reasonRows), $"{where}: the reason cut at its rows");
                    Assert.That(Message.Note.text, Is.EqualTo("Reason: " + reason));
                    _stage.Hover(Message.NoteTip);
                    Assert.That(_stage.Tooltip.Name.text, Is.EqualTo("Reason: " + reason), $"{where}: the whole reason in the tooltip");
                    _stage.Leave(Message.NoteTip);
                }

                if (notice.Warnings.Count > 0)
                {
                    Assert.That(Inside(Bounds((RectTransform)Message.Warnings.transform), panel), Is.True, $"{where}: the warnings in the panel");
                }

                var close = Bounds((RectTransform)Message.CloseButton.transform);
                var action = Bounds((RectTransform)Message.ActionButton.transform);
                Assert.That(Inside(close, box) && Inside(action, box), Is.True, $"{where}: the buttons in the box");
                Assert.That(action.xMax, Is.LessThanOrEqualTo(close.xMin + 0.01f), $"{where}: side by side");
                Assert.That(close.yMax, Is.LessThanOrEqualTo(panel.yMin + 0.01f), $"{where}: under the panel");
                foreach (var button in new[] { Message.ActionButton, Message.CloseButton })
                {
                    button.Label.ForceMeshUpdate();
                    Assert.That(button.Label.preferredWidth, Is.LessThanOrEqualTo(button.Label.rectTransform.rect.width + 0.01f), $"{where}: {button.Label.text}");
                }

                Assert.That(Message.Box.anchoredPosition, Is.EqualTo(new Vector2(Mathf.Round(Message.Box.anchoredPosition.x), Mathf.Round(Message.Box.anchoredPosition.y))), $"{where}: on whole units");
                Assert.That(Message.TryClose(), Is.True);
            }
        }

        /// <summary>The config's rows are the manifest's.</summary>
        [Test]
        public void MessageRows_MatchManifest()
        {
            var block = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["message"]!;
            var config = _stage.Ui.Config;

            Assert.That(config.MessageWarningRows, Is.EqualTo((int)block["warnings"]!["rows"]!));
            Assert.That(config.MessageReasonRows, Is.EqualTo((int)block["note"]!["reasonRows"]!));
            Assert.That(Message.LinePitch, Is.EqualTo((float)block["warnings"]!["row"]!["pitch"]!));
            Assert.That(Message.LineHeight, Is.EqualTo((float)block["text"]!["lineH"]!));
            Assert.That(Message.Box.rect.width, Is.EqualTo((float)block["w"]!));
            Assert.That(Message.NoteGap, Is.EqualTo((float)block["note"]!["gap"]!));
            Assert.That(Message.WarningsGap, Is.EqualTo((float)block["warnings"]!["gap"]!));
            var buttons = block["buttons"]!;
            Assert.That(Message.ButtonsGap, Is.EqualTo((float)buttons["gapAbove"]!));
            Assert.That(Message.ButtonGap, Is.EqualTo((float)buttons["gap"]!));
            Assert.That(Message.ButtonPadding, Is.EqualTo((float)buttons["pad"]!));
            Assert.That(Message.ButtonMinWidth, Is.EqualTo((float)buttons["minW"]!));
        }

        [Test]
        public void OpenFolder_EscapedUri_OffWithoutFolder()
        {
            Assert.That(new UnityFolderOpener().UrlOf("C:/Users/Юра/My Saves"), Is.EqualTo("file:///C:/Users/%D0%AE%D1%80%D0%B0/My%20Saves"));

            Message.Show(new SaveNotice(SaveNoticeKind.Repaired, Folder, new[] { "save.json.before-repair" }, new[] { "repaired" }));
            Assert.That(Message.ActionButton.interactable, Is.True);
            Message.ActionButton.onClick.Invoke();
            Assert.That(_stage.Parts.Folders.Opened, Is.EqualTo(new[] { Folder }));
            Assert.That(Message.IsOpen, Is.True, "Open folder leaves the message open");

            Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, ""));
            Assert.That(Message.ActionButton.interactable, Is.False, "no folder");
            Message.ActionButton.onClick.Invoke();
            Assert.That(_stage.Parts.Folders.Opened, Has.Count.EqualTo(1));

            Message.Show(new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: "disk full", exit: SaveNoticeExit.Quit));
            Assert.That((Message.ActionButton.Label.text, Message.CloseButton.Label.text), Is.EqualTo(("Quit without saving", "Stay")));
            Assert.That(Message.Text.text, Is.EqualTo("The game could not be saved, so it is still open. The last save is still on disk."));
            Message.CloseButton.onClick.Invoke();
            Assert.That((Message.IsOpen, _stage.Parts.Exit.QuitsWithoutSaving), Is.EqualTo((false, 0)), "Stay");
            Message.Show(new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: "disk full", exit: SaveNoticeExit.Quit));
            Message.ActionButton.onClick.Invoke();
            Assert.That((Message.IsOpen, _stage.Parts.Exit.QuitsWithoutSaving), Is.EqualTo((false, 1)), "Quit without saving");

            Message.Show(new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: "disk full", exit: SaveNoticeExit.Menu));
            Assert.That((Message.ActionButton.Label.text, Message.CloseButton.Label.text), Is.EqualTo(("Leave without saving", "Stay")));
            Message.ActionButton.onClick.Invoke();
            Assert.That((Message.IsOpen, _stage.Parts.Exit.LeavesWithoutSaving, _stage.Parts.Exit.QuitsWithoutSaving), Is.EqualTo((false, 1, 1)), "Leave without saving");
        }

        [Test]
        public void TwoModals_CountKeepsModalUntilBothClose()
        {
            var confirm = _stage.Parts.Confirm;
            confirm.Ask(_stage.View, "Title", "Question?", () => { });
            Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, Folder));
            Message.Show(new SaveNotice(SaveNoticeKind.Repaired, Folder, new[] { "save.json.before-repair" }, new[] { "repaired" }));

            confirm.TryCancel();
            Assert.That(_stage.Controls.IsModal, Is.True, "the message is still open");
            Message.TryClose();
            Assert.That(_stage.Controls.IsModal, Is.False, "both closed, the second show counted once");
            confirm.TryCancel();
            Message.TryClose();
            Assert.That(_stage.Controls.IsModal, Is.False, "closing what is closed takes nothing off");
        }

        /// <summary>The words of a failed autosave follow the autosave setting.</summary>
        [Test]
        public void WriteFailed_SaysWhenItTriesAgain()
        {
            var notice = new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: "disk full");
            Message.Show(notice);
            Assert.That(Message.Text.text, Is.EqualTo("The game could not be saved. The last save is still on disk. The game tries again at the next autosave. This message won't show again until a game is loaded again."));
            Assert.That(Message.Note.text, Is.EqualTo("Reason: disk full"));
            Message.TryClose();

            _stage.Parts.Settings.AutosaveMinutes = 0;
            Message.Show(notice);
            Assert.That(Message.Text.text, Does.Contain("The game tries again when you leave it."));
        }

        [Test]
        public void WriteFailed_GameNeverSaved_SpeaksOfNoLastSave([Values] SaveNoticeExit exit)
        {
            Message.Show(new SaveNotice(SaveNoticeKind.WriteFailed, Folder, reason: "disk full", exit: exit, hasSave: false));

            Assert.That(Message.Text.text, Does.Contain("This game has no save yet.").And.Not.Contain("still on disk"));
        }

        /// <summary>A save read and repaired whose copy as it was could not be kept is not called unreadable; its warnings are listed.</summary>
        [Test]
        public void NotSaving_CopyFailed_SaysTheSaveWasRead()
        {
            Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, Folder));
            Assert.That(Message.Text.text, Is.EqualTo("The save could not be read and is left as it is. This game will not be saved."));
            Message.TryClose();

            var warnings = new[] { "Item 'x' is unknown; it is skipped." };
            Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, Folder, warnings: warnings));
            Assert.That(Message.Text.text, Is.EqualTo("Parts of the save no longer fit the game, and a copy of it as it was could not be kept, so it is left as it is. This game will not be saved."));
            Assert.That(Shown(), Is.EqualTo(warnings));
            Message.TryClose();

            Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, Folder, new[] { "save.json.broken" }, warnings));
            Assert.That(Message.Text.text, Is.EqualTo("The save could not be read. It was renamed to save.json.broken, and its backup was loaded instead. Parts of the backup no longer fit the game, and a copy of it as it was could not be kept, so it is left as it is. This game will not be saved."));
        }

        /// <summary>The box is centered every frame: an unchanged screen leaves it in place, a box out of the middle is put back.</summary>
        [Test]
        public void Sync_SameScreen_KeepsTheBoxInTheMiddle()
        {
            Message.Show(new SaveNotice(SaveNoticeKind.NotSaving, Folder));
            Message.Sync();
            var place = Message.Box.anchoredPosition;

            Message.Sync();
            Message.Sync();

            Assert.That(Message.Box.anchoredPosition, Is.EqualTo(place));

            Message.Box.anchoredPosition = place + Vector2.right;
            Message.Box.hasChanged = false;
            Message.Sync();
            Assert.That((Message.Box.anchoredPosition, Message.Box.hasChanged), Is.EqualTo((place, true)), "a box out of the middle is put back");
        }

        private string[] Shown()
        {
            return Message.Lines.Where(line => line.gameObject.activeSelf).OrderBy(line => -((RectTransform)line.transform).anchoredPosition.y).Select(line => line.Text.text).ToArray();
        }

        private bool Inside(Rect part, Rect whole)
        {
            return part.xMin >= whole.xMin - 0.01f && part.xMax <= whole.xMax + 0.01f && part.yMin >= whole.yMin - 0.01f && part.yMax <= whole.yMax + 0.01f;
        }

        private Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            var min = canvas.InverseTransformPoint(corners[0]);
            var max = canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
