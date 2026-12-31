using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Npc
{
    /// <summary>
    /// What an NPC says about the quest at hand (<see cref="NpcQuests"/>), one line after another, then Take or Claim for the
    /// character that came up to it. When the quest at hand changes, by the player's order or by itself, it goes on to the next one to
    /// claim or to take, and closes when there is none, but stays with "Claimed" after the last claim; a new talk begins anew. A refused order changes nothing it says: the
    /// refusal stands on a line of its own. Take and Claim take no click for a moment after what it talks about changed,
    /// also from the offer to the claim of one quest (<see cref="UiConfig.MenuClickDelaySeconds"/>), or a double click would order the
    /// next thing unread. It closes when the talk can't go on (<see cref="NpcTalk.IsGoingOn"/>).
    /// </summary>
    public sealed class NpcController : IWindow
    {
        private const string NotTaken = "The quest was not taken.";
        private const string NotClaimed = "The quest was not claimed.";

        private readonly NpcView _view;
        private readonly NpcTalk _talk;
        private readonly NpcQuests _quests;
        private readonly IQuestCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        private readonly ItemCard _card;
        private readonly IWindowOpener _windows;
        private readonly TickClock _clock;
        private readonly TickHold<ContentId> _hold;
        private readonly float _clickDelay;
        private readonly WindowLine _message;
        private readonly OwnReasons _own = new OwnReasons(QuestRefusals.Unknown, QuestRefusals.Taken, QuestRefusals.Completed, QuestRefusals.Retired, QuestRefusals.NeedsQuest,
            QuestRefusals.NeedsLevel, QuestRefusals.LogFull, QuestRefusals.NotTaken, QuestRefusals.NotFinished, QuestRefusals.StashFull, QuestRefusals.BagFull, QuestRefusals.FarFromGiver);
        private readonly List<CardSlot> _rewardSlots = new List<CardSlot>();
        // The talk shown; null before the first.
        private uint? _number;
        private ContentId _quest;
        private QuestState _state;
        private int _line;
        private bool _isLastLine;
        // An order for the quest is out, its tick not decided yet.
        private bool _isWaiting;
        // The last quest is claimed: its last words and "Claimed" stay until something new.
        private bool _isOver;
        private uint _askedAt;
        private bool _isClosed;
        // The last refresh's time, and until when Take and Claim take no click.
        private float _now;
        private float _heldUntil;

        public NpcController(NpcView view, NpcTalk talk, NpcQuests quests, TickClock clock, IQuestCommandSender sender, Rejections rejections, ContentAssetIndex assets, UiConfig config, ItemCard card, IWindowOpener windows)
        {
            _view = view;
            _talk = talk;
            _quests = quests;
            _sender = sender;
            _rejections = rejections;
            _assets = assets;
            _card = card;
            _windows = windows;
            _clock = clock;
            _hold = new TickHold<ContentId>(clock);
            _message = new WindowLine(config);
            _clickDelay = config.MenuClickDelaySeconds;
            view.NextClicked = ShowNext;
            view.TakeClicked = Take;
            view.ClaimClicked = Claim;
            view.RewardClicked = ToggleCard;
            Frame();
        }

        public WindowId Id => WindowId.Npc;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        public void Refresh(float now)
        {
            _now = now;
            _message.Advance(now);
            Frame();
        }

        public void Close()
        {
            _isClosed = true;
            // Its view is pooled for another opening: a card on its rewards goes now, unless the scene took both.
            if (_view != null && _card != null)
            {
                _card.TryCloseIn(_view.transform);
            }
        }

        private void Frame()
        {
            bool isNewTalk = _number != _talk.Number;
            // Only a tick moves, kills or stops watching anybody.
            if (isNewTalk || _clock.Tick != _askedAt)
            {
                _askedAt = _clock.Tick;
                if (!_talk.IsGoingOn())
                {
                    _windows.Close(this);
                    return;
                }
            }

            QuestRow row = default;
            bool isSame = !isNewTalk && !_isOver && _quests.TryFindQuest(_quest, out row) && IsSameMatter(row.State);
            bool isClaimed = !isNewTalk && Decide(isSame);
            _isWaiting &= !isNewTalk;

            if (!isSame)
            {
                // A quest only taken is nothing new in the middle of a talk.
                if (!_quests.TryFind(_talk.NpcId, out row) || (!isNewTalk && row.State == QuestState.Taken))
                {
                    End(isNewTalk, isClaimed);
                    return;
                }

                var quest = _quests.FactsOf(row).Id;
                // Not the first thing the window says: no click has landed on its buttons yet.
                if (_number != null && (quest != _quest || !IsSameMatter(row.State)))
                {
                    _heldUntil = _now + _clickDelay;
                }

                _isOver = false;
                _number = _talk.Number;
                _quest = quest;
                _line = 0;
            }

            _state = row.State;
            Draw(row);
        }

        /// <summary>Nothing more to say: it closes, unless a claim ended it, which stays for the player to read.</summary>
        private void End(bool isNewTalk, bool isClaimed)
        {
            if (isClaimed)
            {
                _isOver = true;
                _state = QuestState.None;
                _view.DrawButtons(false, false, false, false, "");
                // Drawn once and not again, so it outlasts the line's own time.
                _view.DrawMessage(_message.Text, true);
            }
            else if (isNewTalk || !_isOver)
            {
                _windows.Close(this);
            }
        }

        /// <summary>Whether the quest is still at what is being said: a full log and one with room are the same offer.</summary>
        private bool IsSameMatter(QuestState state)
        {
            return state == _state || (IsOffer(state) && IsOffer(_state));
        }

        private bool IsOffer(QuestState state)
        {
            return state == QuestState.Takeable || state == QuestState.LogFull;
        }

        /// <summary>An order whose tick has run: a claimed quest is said so, a refusal in its system's words. Whether a quest was claimed.</summary>
        private bool Decide(bool isSame)
        {
            if (!_isWaiting || _hold.IsHeld(_quest))
            {
                return false;
            }

            _isWaiting = false;
            bool isClaim = _state == QuestState.Ready;
            if (isSame)
            {
                _message.Say(_own.NewestIn(_rejections.Reasons) ?? (isClaim ? NotClaimed : NotTaken), false);
            }
            else if (isClaim)
            {
                _message.Say($"Claimed: {_assets.QuestName(_quest)}.", true);
            }

            return isClaim && !isSame;
        }

        private void Draw(in QuestRow row)
        {
            var lines = _quests.LinesOf(row);
            _isLastLine = _line >= lines.Count - 1;
            bool isClaim = _state == QuestState.Ready;
            bool isOffer = IsOffer(_state);
            bool isHeld = _hold.IsHeld(_quest);
            bool isTaken = _state == QuestState.Taken;
            bool isLogFull = _state == QuestState.LogFull;
            _view.DrawName(_assets.NpcName(_talk.NpcId));
            _view.DrawWords(_quests.FactsOf(row), lines[_line], _isLastLine && (isClaim || isOffer), isTaken || (_isLastLine && isOffer), isTaken, row.Progress);
            _view.DrawButtons(!_isLastLine, _isLastLine && isOffer, _isLastLine && isClaim, !isHeld && !isLogFull, !isHeld && isLogFull ? QuestRefusals.LogFull : "");
            _view.DrawMessage(_message.Text, _message.IsSuccess);
        }

        private void ShowNext()
        {
            if (_isClosed || _isLastLine)
            {
                return;
            }

            _line++;
            Frame();
        }

        private void Take()
        {
            if (TryOrder(QuestState.Takeable))
            {
                _sender.Take(_quest, _talk.Character);
            }
        }

        private void Claim()
        {
            if (TryOrder(QuestState.Ready))
            {
                _sender.TurnIn(_quest, _talk.Character);
            }
        }

        /// <summary>Whether an order may go out for the quest in this state; it is held then, so a double click sends one, and none for what has just come.</summary>
        private bool TryOrder(QuestState needed)
        {
            if (_isClosed || !_isLastLine || _state != needed || _now < _heldUntil || _hold.IsHeld(_quest))
            {
                return false;
            }

            _hold.Hold(_quest);
            _isWaiting = true;
            _view.DrawButtons(false, needed == QuestState.Takeable, needed == QuestState.Ready, false, "");
            return true;
        }

        private void ToggleCard(int reward)
        {
            if (_isClosed)
            {
                return;
            }

            while (_rewardSlots.Count < _view.Rewards.Count)
            {
                _rewardSlots.Add(new CardSlot(_view.Rewards[_rewardSlots.Count].Slot, _card, () => _isClosed));
            }

            _rewardSlots[reward].ToggleCard();
        }
    }
}
