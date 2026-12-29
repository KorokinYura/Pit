using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Pit.UI.Quests;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Npc
{
    /// <summary>
    /// An NPC's window on its prefab (manifest npc): its name in the title; a scrolled column of whole 12 px lines with the
    /// quest's name, one line of what it says and, under the last one, the reward; then the window's message and the buttons. It
    /// writes only what changed, tells <see cref="NpcController"/> what the player did, and decides nothing.
    /// </summary>
    public sealed class NpcView : MonoBehaviour, IViewReset
    {
        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("The column; it scrolls by whole lines (its step is LineHeight).")]
        public PixelScroll Scroll = null!;
        [Tooltip("A line of the column, in canvas units (manifest npc.panel.scroll.step).")]
        public float LineHeight;
        [Tooltip("A text's rect starts this far above its line and ends this far below it, as a pixel text's (16 px over a 12 px line).")]
        public float TextLift;
        [Tooltip("Line 0: the quest's name, cut with an ellipsis.")]
        public TMP_Text QuestName = null!;
        [Tooltip("From line 1, wrapped on the column's lines; no markup.")]
        public TMP_Text Words = null!;
        public TMP_Text RewardHeader = null!;
        [Tooltip("An inactive reward row; the column makes its rows from it. Its height is whole lines.")]
        public RewardRowView RewardTemplate = null!;
        public Sprite RewardGold = null!;
        public Sprite RewardCharacters = null!;
        [Tooltip("Over the buttons: a refusal, or 'Claimed: <quest>.'.")]
        public TMP_Text Message = null!;
        [Tooltip("Left of Take and Claim, so a double click on it takes nothing.")]
        public TextButton Next = null!;
        public TextButton Take = null!;
        [Tooltip("On the Take button: why it is off.")]
        public HoverTip TakeTip = null!;
        public TextButton Claim = null!;

        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private RewardRows _rewards = null!;
        private QuestLines _questLines = null!;
        // What was drawn last; nulls for nothing since the view was made or forgotten.
        private string? _name;
        private QuestFacts? _quest;
        private string? _words;
        private bool _hasReward;
        private (bool Next, bool Take, bool Claim, bool IsUsable)? _buttons;
        private string _takeWhyNot = "";
        private string _message = "";
        private bool _isMessageSuccess;

        /// <summary>Every reward row made so far; those past the quest's rewards are hidden.</summary>
        public IReadOnlyList<RewardRowView> Rewards => _rewards.Views;

        public Action? NextClicked { get; set; }

        public Action? TakeClicked { get; set; }

        public Action? ClaimClicked { get; set; }

        /// <summary>A reward row's slot was left clicked: the row's index.</summary>
        public Action<int>? RewardClicked { get; set; }

        /// <summary>Once, when the view is made: the buttons and the texts' colors.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, QuestLines questLines, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _config = config;
            _assets = assets;
            _questLines = questLines;
            _rewards = new RewardRows(RewardTemplate, RewardHeader, TextLift, LineHeight, RewardGold, RewardCharacters, config, assets, questLines, looks, tooltip, itemTooltip, reward => RewardClicked?.Invoke(reward));
            TitleTip.Attach(tooltip);
            Next.Attach(config);
            Next.onClick.AddListener(() => NextClicked?.Invoke());
            Take.Attach(config);
            Take.onClick.AddListener(() => TakeClicked?.Invoke());
            TakeTip.Attach(tooltip, "", "");
            Claim.Attach(config);
            Claim.onClick.AddListener(() => ClaimClicked?.Invoke());
            QuestName.color = config.TitleColor;
            Words.color = config.TextColor;
            RewardHeader.color = config.HotkeyColor;
            Message.color = config.WarningColor;
            // A glyph at the column's left or right edge may reach a unit past it: the mask lets it.
            Scroll.viewport.GetComponent<RectMask2D>().padding = new Vector4(-TextLift, 0f, -TextLift, 0f);
            PlaceText(QuestName.rectTransform, 0, 1);
            Clear();
        }

        /// <summary>Nothing of the last talk: nothing drawn, every text written anew.</summary>
        public void Forget()
        {
            NextClicked = null;
            TakeClicked = null;
            ClaimClicked = null;
            RewardClicked = null;
            _rewards.Forget();
            DrawMessage("", false);
            Clear();
        }

        public void DrawName(string name)
        {
            if (!string.Equals(name, _name, StringComparison.Ordinal))
            {
                _name = name;
                Frame.SetTitle(name);
            }
        }

        /// <summary>The quest's name and this line of what the NPC says about it, from the column's top; the reward under it, one line between.</summary>
        public void DrawWords(QuestFacts quest, string words, bool hasReward)
        {
            // The facts are kept from read to read; the words are the content's own.
            if (ReferenceEquals(quest, _quest) && ReferenceEquals(words, _words) && hasReward == _hasReward)
            {
                return;
            }

            _quest = quest;
            _words = words;
            _hasReward = hasReward;
            Scroll.Rewind();
            QuestName.SetText(_assets.QuestName(quest.Id));
            Words.SetText(words);
            Words.ForceMeshUpdate();
            int lines = Words.textInfo.lineCount;
            PlaceText(Words.rectTransform, 1, lines);
            int line = 1 + lines;
            bool isShown = hasReward && _questLines.HasReward(quest);
            RewardHeader.gameObject.SetActive(isShown);
            if (isShown)
            {
                line++;
                PlaceText(RewardHeader.rectTransform, line, 1);
                line = _rewards.Show(quest, line + 1);
            }
            else
            {
                _rewards.Hide();
            }

            var content = Scroll.content;
            content.sizeDelta = new Vector2(content.sizeDelta.x, line * LineHeight);
        }

        /// <summary>Which buttons there are, and whether Take or Claim can be clicked, Take's tooltip saying why not.</summary>
        public void DrawButtons(bool hasNext, bool hasTake, bool hasClaim, bool isUsable, string takeWhyNot)
        {
            var buttons = (hasNext, hasTake, hasClaim, isUsable);
            if (_buttons != buttons)
            {
                _buttons = buttons;
                Next.gameObject.SetActive(hasNext);
                Take.gameObject.SetActive(hasTake);
                Claim.gameObject.SetActive(hasClaim);
                Take.interactable = isUsable;
                Claim.interactable = isUsable;
            }

            if (!ReferenceEquals(takeWhyNot, _takeWhyNot))
            {
                _takeWhyNot = takeWhyNot;
                TakeTip.Say(takeWhyNot, "");
            }
        }

        /// <summary>A refusal in the warning color, a claim in the success color; empty for none.</summary>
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

        private void Clear()
        {
            _name = null;
            _quest = null;
            _words = null;
            _hasReward = false;
            QuestName.SetText("");
            Words.SetText("");
            RewardHeader.gameObject.SetActive(false);
            _rewards.Hide();
            DrawButtons(false, false, false, false, "");
            _buttons = null;
        }

        /// <summary>A text on a line of the column: its 16 px rect starts 2 px above the line, as a pixel text's does.</summary>
        private void PlaceText(RectTransform text, int line, int lines)
        {
            text.anchoredPosition = new Vector2(text.anchoredPosition.x, -line * LineHeight + TextLift);
            text.sizeDelta = new Vector2(text.sizeDelta.x, Mathf.Max(lines, 1) * LineHeight + 2f * TextLift);
        }
    }
}
