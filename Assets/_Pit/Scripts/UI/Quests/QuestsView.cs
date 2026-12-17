using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Quests
{
    /// <summary>
    /// The quests window's content, on its prefab (manifest quests, decisions 32 to 39): the tabs Taken, Available and
    /// Completed with "Taken N/M" right of them on every tab; the tab's list, virtualized (only UiConfig.QuestRows row views
    /// exist, scrolled by whole rows); the chosen quest's details on whole 12 px lines in a scroll of their own (its name and
    /// "Repeatable", the description wrapped, the objectives, one reward row each), with the window's line and the tab's
    /// buttons under them. It writes only what changed, tells <see cref="QuestsController"/> what the player did, and
    /// decides nothing.
    /// </summary>
    public sealed class QuestsView : MonoBehaviour, IViewReset
    {
        private const string Title = "Quests";
        private const string RepeatableText = "Repeatable";
        private const string BringHint = "Counted in the stash, plain stacks only (enhanced items don't count, locked ones do); taken from it when the quest is claimed.";
        private const string LevelHint = "Any hired character's level.";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Taken, Available and Completed, in QuestsTab's order; no navigation.")]
        public ChoiceButton[] Tabs = Array.Empty<ChoiceButton>();
        public TMP_Text[] TabLabels = Array.Empty<TMP_Text>();
        [Tooltip("'Taken N/M', right of the tabs on every tab.")]
        public TMP_Text Count = null!;
        [Tooltip("The list; it scrolls by whole rows (its step is the rows' pitch).")]
        public PixelScroll ListScroll = null!;
        [Tooltip("An inactive row in the list's content; the list makes its rows from it.")]
        public QuestRowView RowTemplate = null!;
        [Tooltip("From one row to the next, down.")]
        public float Pitch;
        [Tooltip("In the list while the tab has no quest: why.")]
        public TMP_Text Empty = null!;
        [Tooltip("The details' column; it scrolls by whole lines (its step is LineHeight).")]
        public PixelScroll DetailsScroll = null!;
        [Tooltip("A line of the details' column, in canvas units (manifest quests.details.scroll.step).")]
        public float LineHeight = 12f;
        [Tooltip("A text's rect starts this far above its line and ends this far below it, as a pixel text's (16 px over a 12 px line).")]
        public float TextLift = 2f;
        [Tooltip("Between the cut name and 'Repeatable' on line 0 (manifest quests.details.column's name).")]
        public float RepeatableGap = 8f;
        [Tooltip("Line 0: the quest's name, cut with an ellipsis before 'Repeatable'.")]
        public TMP_Text QuestName = null!;
        [Tooltip("Line 0, right aligned: only a repeatable quest.")]
        public TMP_Text Repeatable = null!;
        [Tooltip("From line 1, wrapped on the column's lines; no markup.")]
        public TMP_Text Description = null!;
        public TMP_Text ObjectivesHeader = null!;
        [Tooltip("An inactive objective line; the column makes its lines from it.")]
        public ObjectiveLineView LineTemplate = null!;
        public TMP_Text RewardHeader = null!;
        [Tooltip("An inactive reward row; the column makes its rows from it. Its height is whole lines (manifest quests.details.rewardRow).")]
        public RewardRowView RewardTemplate = null!;
        public Sprite RewardGold = null!;
        public Sprite RewardCharacters = null!;
        [Tooltip("The window's line, over the buttons: a refusal, or 'Claimed: <quest>.'.")]
        public TMP_Text Message = null!;
        public TextButton Claim = null!;
        [Tooltip("On the Claim button: why it is off.")]
        public HoverTip ClaimTip = null!;
        public TextButton Abandon = null!;
        public TextButton Take = null!;
        [Tooltip("On the Take button: why it is off.")]
        public HoverTip TakeTip = null!;

        // In QuestsTab's order.
        private readonly string[] _emptyTexts = { "No quests taken.", "No quests to take.", "No quests completed yet." };
        private readonly List<QuestRowView> _rows = new List<QuestRowView>();
        private readonly List<ObjectiveLineView> _lines = new List<ObjectiveLineView>();
        private readonly List<RewardRowView> _rewards = new List<RewardRowView>();
        private readonly StringBuilder _text = new StringBuilder(64);
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private QuestLines _questLines = null!;
        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private ItemTooltip _itemTooltip = null!;
        private float _repeatableWidth;
        private int _rewardLines;
        // What was drawn last; -1 and nulls for nothing since the view was made or forgotten.
        private int _taken = -1;
        private int _max = -1;
        private uint _listVersion;
        private int _listCount = -1;
        private int _firstRow = -1;
        private ContentId _listChosen;
        private uint _detailsVersion;
        private int _detailsQuest = -1;
        private QuestsTab _detailsTab;
        private bool? _isDetailsShown;
        private string _message = "";
        private bool _isMessageSuccess;
        private string _empty = "";
        private bool? _claimShown;
        private bool? _takeShown;
        private bool _isClaimUsable = true;
        private bool _isAbandonUsable = true;
        private bool _isTakeUsable = true;
        private string _claimWhyNot = "";
        private string _takeWhyNot = "";

        public QuestsTab Tab { get; private set; }

        /// <summary>The quest the details show; none while they are blank.</summary>
        public ContentId Chosen { get; private set; }

        /// <summary>The list's row views, made once; those past the tab's quests are hidden.</summary>
        public IReadOnlyList<QuestRowView> Rows => _rows;

        /// <summary>Every objective line made so far; those past the quest's objectives are hidden.</summary>
        public IReadOnlyList<ObjectiveLineView> Lines => _lines;

        /// <summary>Every reward row made so far; those past the quest's rewards are hidden.</summary>
        public IReadOnlyList<RewardRowView> Rewards => _rewards;

        public Action<QuestsTab>? TabClicked { get; set; }

        public Action<ContentId>? RowClicked { get; set; }

        public Action? ClaimClicked { get; set; }

        public Action? AbandonClicked { get; set; }

        public Action? TakeClicked { get; set; }

        /// <summary>A reward row's slot was left clicked: the row's index.</summary>
        public Action<int>? RewardClicked { get; set; }

        /// <summary>Once, when the view is made: the list's rows, the buttons, the texts' colors.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, QuestLines questLines, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _config = config;
            _assets = assets;
            _questLines = questLines;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
            RowTemplate.gameObject.SetActive(false);
            LineTemplate.gameObject.SetActive(false);
            RewardTemplate.gameObject.SetActive(false);
            for (int i = 0; i < config.QuestRows; i++)
            {
                var row = Instantiate(RowTemplate, RowTemplate.transform.parent, false);
                row.name = $"Row{i}";
                row.Attach(config, tooltip);
                row.Button.onClick.AddListener(() => RowClicked?.Invoke(row.Quest));
                row.gameObject.SetActive(false);
                _rows.Add(row);
            }

            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = (QuestsTab)i;
                Tabs[i].onClick.AddListener(() => TabClicked?.Invoke(tab));
            }

            Claim.Attach(config);
            Claim.onClick.AddListener(() => ClaimClicked?.Invoke());
            ClaimTip.Attach(tooltip, "", "");
            Abandon.Attach(config);
            Abandon.onClick.AddListener(() => AbandonClicked?.Invoke());
            Take.Attach(config);
            Take.onClick.AddListener(() => TakeClicked?.Invoke());
            TakeTip.Attach(tooltip, "", "");
            Count.color = config.HotkeyColor;
            Empty.color = config.DisabledTextColor;
            Message.color = config.WarningColor;
            QuestName.color = config.TitleColor;
            Repeatable.color = config.HotkeyColor;
            Repeatable.SetText(RepeatableText);
            _repeatableWidth = Mathf.Ceil(Repeatable.GetPreferredValues(RepeatableText).x);
            _rewardLines = Mathf.RoundToInt(((RectTransform)RewardTemplate.transform).rect.height / LineHeight);
            PlaceText(QuestName.rectTransform, 0, 1);
            PlaceText(Repeatable.rectTransform, 0, 1);
            // A glyph at the column's left or right edge may reach a unit past it: the mask lets it.
            DetailsScroll.viewport.GetComponent<RectMask2D>().padding = new Vector4(-TextLift, 0f, -TextLift, 0f);
            Description.color = config.TextColor;
            ObjectivesHeader.color = config.HotkeyColor;
            RewardHeader.color = config.HotkeyColor;
            Present(QuestsTab.Taken);
        }

        /// <summary>Nothing of the last opening: on Taken, nothing drawn, both scrolls at their top, every text written anew.</summary>
        public void Forget()
        {
            TabClicked = null;
            RowClicked = null;
            ClaimClicked = null;
            AbandonClicked = null;
            TakeClicked = null;
            RewardClicked = null;
            foreach (var row in _rows)
            {
                row.Forget();
                row.gameObject.SetActive(false);
            }

            foreach (var reward in _rewards)
            {
                reward.Slot.Forget();
            }

            _taken = -1;
            _max = -1;
            _listVersion = 0;
            _listCount = -1;
            _firstRow = -1;
            _listChosen = default;
            _detailsVersion = 0;
            _detailsQuest = -1;
            _isDetailsShown = null;
            Chosen = default;
            DrawMessage("", false);
            _empty = "";
            Empty.gameObject.SetActive(false);
            _claimShown = null;
            _takeShown = null;
            _isClaimUsable = true;
            _isAbandonUsable = true;
            _isTakeUsable = true;
            Claim.interactable = true;
            Abandon.interactable = true;
            Take.interactable = true;
            _claimWhyNot = "";
            _takeWhyNot = "";
            ClaimTip.Say("", "");
            TakeTip.Say("", "");
            DetailsScroll.Rewind();
            Present(QuestsTab.Taken);
        }

        /// <summary>Shows a tab, its list from the top, drawn at the next draw.</summary>
        public void ShowTab(QuestsTab tab)
        {
            if (tab != Tab)
            {
                Present(tab);
            }
        }

        /// <summary>"Taken N/M", in the warning color while the log is full.</summary>
        public void DrawCount(int taken, int max)
        {
            if (taken == _taken && max == _max)
            {
                return;
            }

            _taken = taken;
            _max = max;
            Count.SetText("Taken {0}/{1}", (float)taken, (float)max);
            Count.color = max > 0 && taken >= max ? _config.WarningColor : _config.HotkeyColor;
        }

        /// <summary>
        /// The tab's rows by whole rows from the list's scroll, never an empty row under the last; the chosen one chosen, a
        /// ready one in the ready color with its mark; the empty text while there is none. Drawn again only when the read's
        /// version, the scroll's first row or the chosen quest changed.
        /// </summary>
        public void DrawList(IReadOnlyList<QuestRow> rows, IReadOnlyList<QuestFacts> quests, ContentId chosen, uint version)
        {
            int count = rows.Count;
            var content = ListScroll.content;
            if (!Mathf.Approximately(content.sizeDelta.y, count * Pitch))
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, count * Pitch);
            }

            int lastFirst = Math.Max(count - _rows.Count, 0);
            int firstRow = Mathf.RoundToInt(content.anchoredPosition.y / Pitch);
            if (firstRow > lastFirst || firstRow < 0)
            {
                firstRow = Math.Clamp(firstRow, 0, lastFirst);
                ListScroll.StopMovement();
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, firstRow * Pitch);
            }

            DrawEmpty(count == 0 ? _emptyTexts[(int)Tab] : "");
            if (count == _listCount && version == _listVersion && firstRow == _firstRow && chosen == _listChosen)
            {
                return;
            }

            _listCount = count;
            _listVersion = version;
            _firstRow = firstRow;
            _listChosen = chosen;
            for (int i = 0; i < _rows.Count; i++)
            {
                int place = firstRow + i;
                var view = _rows[i];
                if (place >= count)
                {
                    if (view.gameObject.activeSelf)
                    {
                        view.gameObject.SetActive(false);
                    }

                    continue;
                }

                var rect = (RectTransform)view.transform;
                var position = new Vector2(rect.anchoredPosition.x, -place * Pitch);
                if (rect.anchoredPosition != position)
                {
                    rect.anchoredPosition = position;
                }

                if (!view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(true);
                }

                var row = rows[place];
                var id = quests[row.Quest].Id;
                view.Show(id, _assets.QuestName(id), row.State == QuestState.Ready, id == chosen);
            }
        }

        /// <summary>
        /// The chosen quest's column, laid out on whole lines from its top; blank (hidden) for none. A taken quest's
        /// objectives show their progress, a met one in the success color; the other tabs' show the need only. Another quest
        /// shows from its top. Laid out only when the quest or the tab changed; on a new read of the same one only the objective
        /// lines whose text or color changed are written.
        /// </summary>
        /// <param name="quest">The quest's index in the read's quests; -1 for none.</param>
        public void DrawDetails(IReadOnlyList<QuestFacts> quests, int quest, in QuestRow row, uint version)
        {
            bool isShown = quest >= 0;
            if (isShown != _isDetailsShown)
            {
                _isDetailsShown = isShown;
                DetailsScroll.gameObject.SetActive(isShown);
            }

            if (!isShown)
            {
                Chosen = default;
                _detailsQuest = -1;
                return;
            }

            bool isNew = quest != _detailsQuest || Tab != _detailsTab;
            if (!isNew && version == _detailsVersion)
            {
                return;
            }

            if (quest != _detailsQuest)
            {
                DetailsScroll.Rewind();
            }

            _detailsQuest = quest;
            _detailsVersion = version;
            _detailsTab = Tab;
            var facts = quests[quest];
            Chosen = facts.Id;
            if (!isNew)
            {
                // The same quest on the same tab: only its progress can have changed, so only the lines that did are written.
                DrawObjectives(facts, row);
                return;
            }

            float width = DetailsScroll.viewport.rect.width;
            QuestName.SetText(_assets.QuestName(facts.Id));
            Repeatable.gameObject.SetActive(facts.IsRepeatable);
            var name = QuestName.rectTransform;
            name.sizeDelta = new Vector2(facts.IsRepeatable ? width - _repeatableWidth - RepeatableGap : width, name.sizeDelta.y);
            int line = 1;
            string description = _assets.QuestDescription(facts.Id);
            Description.SetText(description);
            int lines = 0;
            if (description.Length > 0)
            {
                Description.ForceMeshUpdate();
                lines = Description.textInfo.lineCount;
            }

            Description.gameObject.SetActive(lines > 0);
            PlaceText(Description.rectTransform, line, lines);
            line += lines + 1;
            PlaceText(ObjectivesHeader.rectTransform, line, 1);
            line++;
            var objectives = facts.Objectives;
            for (int o = 0; o < objectives.Count; o++)
            {
                if (o == _lines.Count)
                {
                    MakeLine();
                }

                var view = _lines[o];
                view.gameObject.SetActive(true);
                PlaceText(view.Text.rectTransform, line, 1);
                line++;
            }

            DrawObjectives(facts, row);

            for (int o = objectives.Count; o < _lines.Count; o++)
            {
                _lines[o].gameObject.SetActive(false);
            }

            line++;
            PlaceText(RewardHeader.rectTransform, line, 1);
            line++;
            int rewards = _questLines.RewardCount(facts);
            for (int r = 0; r < rewards; r++)
            {
                if (r == _rewards.Count)
                {
                    MakeReward();
                }

                var view = _rewards[r];
                view.gameObject.SetActive(true);
                ShowReward(view, _questLines.RewardAt(facts, r));
                var rect = (RectTransform)view.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -line * LineHeight);
                line += _rewardLines;
            }

            for (int r = rewards; r < _rewards.Count; r++)
            {
                _rewards[r].gameObject.SetActive(false);
            }

            var content = DetailsScroll.content;
            float height = line * LineHeight;
            content.sizeDelta = new Vector2(content.sizeDelta.x, height);
            DetailsScroll.verticalScrollbar.gameObject.SetActive(height > DetailsScroll.viewport.rect.height);
        }

        /// <summary>The quest's objective lines, placed already: a taken quest's progress, a met one in the success color; the need only elsewhere.</summary>
        private void DrawObjectives(QuestFacts facts, in QuestRow row)
        {
            bool isTaken = Tab == QuestsTab.Taken;
            var objectives = facts.Objectives;
            for (int o = 0; o < objectives.Count; o++)
            {
                var objective = objectives[o];
                int progress = isTaken ? row.Progress[o] : 0;
                _questLines.AppendObjective(_text.Clear(), objective, progress, isTaken);
                var color = isTaken && progress >= objective.Count ? _config.SuccessColor : _config.TextColor;
                _lines[o].Show(_text, color, HintOf(objective.Kind));
            }
        }

        /// <summary>
        /// Claim and Abandon on Taken, Take on Available, none on Completed or while the tab has no quest; whether each can
        /// be clicked, the tooltips saying why not.
        /// </summary>
        public void DrawButtons(bool hasQuest, bool isClaimUsable, string claimWhyNot, bool isAbandonUsable, bool isTakeUsable, string takeWhyNot)
        {
            bool claimShown = hasQuest && Tab == QuestsTab.Taken;
            if (claimShown != _claimShown)
            {
                _claimShown = claimShown;
                Claim.gameObject.SetActive(claimShown);
                Abandon.gameObject.SetActive(claimShown);
            }

            bool takeShown = hasQuest && Tab == QuestsTab.Available;
            if (takeShown != _takeShown)
            {
                _takeShown = takeShown;
                Take.gameObject.SetActive(takeShown);
            }

            if (isClaimUsable != _isClaimUsable)
            {
                _isClaimUsable = isClaimUsable;
                Claim.interactable = isClaimUsable;
            }

            if (!ReferenceEquals(claimWhyNot, _claimWhyNot))
            {
                _claimWhyNot = claimWhyNot;
                ClaimTip.Say(claimWhyNot, "");
            }

            if (isAbandonUsable != _isAbandonUsable)
            {
                _isAbandonUsable = isAbandonUsable;
                Abandon.interactable = isAbandonUsable;
            }

            if (isTakeUsable != _isTakeUsable)
            {
                _isTakeUsable = isTakeUsable;
                Take.interactable = isTakeUsable;
            }

            if (!ReferenceEquals(takeWhyNot, _takeWhyNot))
            {
                _takeWhyNot = takeWhyNot;
                TakeTip.Say(takeWhyNot, "");
            }
        }

        /// <summary>The window's line: a refusal in the warning color, a claim in the success color; empty for none.</summary>
        public void DrawMessage(string message, bool isSuccess)
        {
            if (string.Equals(message, _message, StringComparison.Ordinal) && isSuccess == _isMessageSuccess)
            {
                return;
            }

            _message = message;
            _isMessageSuccess = isSuccess;
            Message.SetText(message);
            Message.color = isSuccess ? _config.SuccessColor : _config.WarningColor;
        }

        private void DrawEmpty(string text)
        {
            if (ReferenceEquals(text, _empty))
            {
                return;
            }

            _empty = text;
            Empty.gameObject.SetActive(text.Length > 0);
            Empty.SetText(text);
        }

        /// <summary>A text on a line of the column: its 16 px rect starts 2 px above the line, as a pixel text's does.</summary>
        private void PlaceText(RectTransform text, int line, int lines)
        {
            text.anchoredPosition = new Vector2(text.anchoredPosition.x, -line * LineHeight + TextLift);
            text.sizeDelta = new Vector2(text.sizeDelta.x, Math.Max(lines, 1) * LineHeight + 2f * TextLift);
        }

        private string HintOf(QuestObjectiveKind kind)
        {
            switch (kind)
            {
                case QuestObjectiveKind.BringItems:
                    return BringHint;
                case QuestObjectiveKind.ReachLevel:
                    return LevelHint;
                default:
                    return "";
            }
        }

        private void ShowReward(RewardRowView view, in QuestRewardRow reward)
        {
            bool isItem = reward.Kind == QuestRewardKind.Item;
            view.Slot.Show(isItem ? new SlotItem(reward.ItemId, 1, Entity.Null, 0, false) : default);
            view.Mark.gameObject.SetActive(!isItem);
            if (!isItem)
            {
                view.Mark.sprite = reward.Kind == QuestRewardKind.Gold ? RewardGold : RewardCharacters;
            }

            view.Name.SetText(_questLines.AppendRewardName(_text.Clear(), reward));
            view.Name.color = isItem && _assets.TryGetItem(reward.ItemId, out var item) ? _config.NameColorOf(item.Rarity) : _config.TextColor;
            view.Amount.SetText(_questLines.AppendRewardAmount(_text.Clear(), reward));
        }

        private void MakeLine()
        {
            var line = Instantiate(LineTemplate, LineTemplate.transform.parent, false);
            line.name = "Line";
            line.Attach(_tooltip);
            _lines.Add(line);
        }

        private void MakeReward()
        {
            var reward = Instantiate(RewardTemplate, RewardTemplate.transform.parent, false);
            reward.name = $"Reward{_rewards.Count}";
            int index = _rewards.Count;
            reward.Slot.AttachShown(_config, _looks, _tooltip, _itemTooltip, null);
            reward.Slot.Slot.Clicked = button =>
            {
                if (button == PointerEventData.InputButton.Left)
                {
                    RewardClicked?.Invoke(index);
                }
            };
            reward.Amount.color = _config.DigitColor;
            _rewards.Add(reward);
        }

        private void Present(QuestsTab tab)
        {
            Tab = tab;
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool isChosen = i == (int)tab;
                Tabs[i].Choose(isChosen);
                TabLabels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
                // The chosen tab joins the panel under it; the others stand on its edge, higher.
                var rect = (RectTransform)Tabs[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, isChosen ? 0f : _config.TabLift);
            }

            ListScroll.Rewind();
            _firstRow = -1;
            _listCount = -1;
            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered != null && (_tooltip.Hovered.IsChildOf(ListScroll.transform) || _tooltip.Hovered.IsChildOf(DetailsScroll.transform)))
            {
                _tooltip.Hide();
            }
        }
    }
}
