using System;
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

namespace Pit.UI.Quests
{
    /// <summary>
    /// The quests window (decisions 32 to 39), a free one: it opens anywhere, by the quest board (on Available), its key
    /// or the group panel's button (on Taken while a quest is taken, else Available), and stays beside the stash, the shop
    /// or another global window, in the hub view or out of it. Each tab keeps the quest chosen on it, the first row when
    /// that quest left it. Take, Claim and Abandon (asked first) send the chosen quest's id, the quest's buttons held until
    /// a tick has run (a double click sends one); the window decides from the read once the hold lets go: a take still
    /// not taken or a claim still taken says the newest of its own system's words among the tick's rejections, or a
    /// generic line when they were lost (a frame that ran several ticks), and a claimed quest says "Claimed". With nothing said,
    /// the line has the level the chosen quest waits for. Claim is on
    /// while every objective is met by the shown progress; the simulation checks again. A quest an NPC gives can only be
    /// abandoned here, one of the training not even that.
    /// </summary>
    public sealed class QuestsController : IWindow, IOpensOnTab
    {
        private const string NotMet = "Not every objective is met.";
        private const string NotTaken = "The quest was not taken.";
        private const string NotClaimed = "The quest was not claimed.";
        private const string AbandonTitle = "Abandon";

        private readonly QuestsView _view;
        private readonly QuestsReader _reader;
        private readonly IQuestCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        private readonly ConfirmDialog _confirm;
        private readonly ItemCard _card;
        private readonly TickHold<ContentId> _hold;
        private readonly WindowLine _line;
        private readonly OwnReasons _own = new OwnReasons(QuestRefusals.Unknown, QuestRefusals.Taken, QuestRefusals.Completed, QuestRefusals.Retired, QuestRefusals.NeedsQuest,
            QuestRefusals.NeedsLevel, QuestRefusals.LogFull, QuestRefusals.NotTaken, QuestRefusals.Training, QuestRefusals.NotFinished, QuestRefusals.StashFull, QuestRefusals.BagFull, QuestRefusals.FarFromGiver);
        // The orders whose tick has not been decided yet.
        private readonly List<(ContentId Quest, bool IsClaim)> _waiting = new List<(ContentId Quest, bool IsClaim)>();
        // In QuestsTab's order: the quest chosen on each tab; none for the first row.
        private readonly ContentId[] _chosen = new ContentId[Enum.GetValues(typeof(QuestsTab)).Length];
        private readonly List<CardSlot> _rewardSlots = new List<CardSlot>();
        // The words for the level last asked for, kept: the view compares them by reference.
        private int _neededLevel;
        private string _needsLevel = "";
        private bool _isClosed;

        public QuestsController(QuestsView view, QuestsReader reader, TickClock clock, IQuestCommandSender sender, Rejections rejections, ContentAssetIndex assets, UiConfig config, ConfirmDialog confirm, ItemCard card)
        {
            _view = view;
            _reader = reader;
            _sender = sender;
            _rejections = rejections;
            _assets = assets;
            _confirm = confirm;
            _card = card;
            _hold = new TickHold<ContentId>(clock);
            _line = new WindowLine(config);
            view.TabClicked = ShowTab;
            view.RowClicked = Choose;
            view.TakeClicked = TakeChosen;
            view.ClaimClicked = ClaimChosen;
            view.AbandonClicked = AskAbandon;
            view.RewardClicked = ToggleCard;
            view.ShowTab(reader.Snapshot.Value.TakenCount > 0 ? QuestsTab.Taken : QuestsTab.Available);
            Frame();
        }

        public WindowId Id => WindowId.Quests;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        public void Refresh(float now)
        {
            _line.Advance(now);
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

        /// <summary>The quest board opens it on Available (decision 32), also when it was open on another tab.</summary>
        public void ShowOpeningTab()
        {
            ShowTab(QuestsTab.Available);
        }

        /// <summary>Shows a tab, as its own tab's click does.</summary>
        public void ShowTab(QuestsTab tab)
        {
            if (_isClosed)
            {
                return;
            }

            _view.ShowTab(tab);
            Frame();
        }

        /// <summary>One frame: the waiting orders decided, the window's line, then everything drawn that changed.</summary>
        private void Frame()
        {
            var read = _reader.Snapshot.Value;
            Decide(read);
            var rows = RowsOf(read, _view.Tab);
            int chosen = IndexOfChosen(read, rows);
            var row = chosen >= 0 ? rows[chosen] : default;
            var id = chosen >= 0 ? read.Quests[row.Quest].Id : default;
            _chosen[(int)_view.Tab] = id;
            uint version = _reader.Snapshot.Version;
            _view.DrawCount(read.TakenCount, read.MaxActive);
            _view.DrawList(rows, read.Quests, id, version);
            _view.DrawDetails(read.Quests, chosen >= 0 ? row.Quest : -1, row, version);
            DrawButtons(chosen >= 0, id, row.State);
            DrawLine(id, row.State);
        }

        /// <summary>What was said last, while it lasts; else the level the chosen quest waits for: an NPC's quest has no Take to say it.</summary>
        private void DrawLine(ContentId id, QuestState state)
        {
            if (_line.Text.Length == 0 && state == QuestState.NeedsLevel)
            {
                _view.DrawMessage(WhyNotTaken(id, state), false);
                return;
            }

            _view.DrawMessage(_line.Text, _line.IsSuccess);
        }

        private void DrawButtons(bool hasQuest, ContentId id, QuestState state)
        {
            bool isHeld = hasQuest && _hold.IsHeld(id);
            bool isReady = state == QuestState.Ready;
            _view.DrawButtons(
                hasQuest,
                hasQuest && IsOfNpc(id),
                hasQuest && IsTraining(id),
                isReady && !isHeld,
                isHeld || isReady ? "" : NotMet,
                !isHeld,
                state == QuestState.Takeable && !isHeld,
                isHeld ? "" : WhyNotTaken(id, state));
        }

        /// <summary>Why the chosen quest can't be taken now; empty when nothing stands in its way.</summary>
        private string WhyNotTaken(ContentId id, QuestState state)
        {
            switch (state)
            {
                case QuestState.LogFull:
                    return QuestRefusals.LogFull;
                case QuestState.NeedsLevel:
                    return NeedsLevel(FactsOf(id)!.RequiredLevel);
                default:
                    return "";
            }
        }

        private string NeedsLevel(int level)
        {
            if (level != _neededLevel)
            {
                _neededLevel = level;
                _needsLevel = $"Needs level {level}";
            }

            return _needsLevel;
        }

        /// <summary>Each order whose tick has run: what the read says of it now, and the tick's own words for a refusal.</summary>
        private void Decide(QuestsSnapshot read)
        {
            for (int i = _waiting.Count - 1; i >= 0; i--)
            {
                var (quest, isClaim) = _waiting[i];
                if (_hold.IsHeld(quest))
                {
                    continue;
                }

                _waiting.RemoveAt(i);
                bool isTaken = IndexOf(read.Taken, read, quest) >= 0;
                if (isClaim && !isTaken)
                {
                    _line.Say($"Claimed: {_assets.QuestName(quest)}.", true);
                }
                else if (isClaim == isTaken)
                {
                    // A take still not taken, a claim still taken.
                    _line.Say(_own.NewestIn(_rejections.Reasons) ?? (isClaim ? NotClaimed : NotTaken), false);
                }
            }
        }

        private void Choose(ContentId quest)
        {
            if (_isClosed || quest.IsNone)
            {
                return;
            }

            _chosen[(int)_view.Tab] = quest;
            Frame();
        }

        private void TakeChosen()
        {
            Send(QuestsTab.Available, QuestState.Takeable, false);
        }

        private void ClaimChosen()
        {
            Send(QuestsTab.Taken, QuestState.Ready, true);
        }

        /// <summary>The shown tab's chosen quest, in the state its button needs and not held, sent and held.</summary>
        private void Send(QuestsTab tab, QuestState needed, bool isClaim)
        {
            if (_isClosed || _view.Tab != tab || !TryFindChosen(out var quest, out var state) || state != needed || IsOfNpc(quest) || _hold.IsHeld(quest))
            {
                return;
            }

            if (isClaim)
            {
                _sender.TurnIn(quest);
            }
            else
            {
                _sender.Take(quest);
            }

            _hold.Hold(quest);
            _waiting.Add((quest, isClaim));
            DrawButtons(true, quest, state);
        }

        /// <summary>Asks first; Yes sends only while the quest is still taken and not held.</summary>
        private void AskAbandon()
        {
            if (_isClosed || _view.Tab != QuestsTab.Taken || !TryFindChosen(out var quest, out _) || IsTraining(quest) || _hold.IsHeld(quest))
            {
                return;
            }

            _confirm.Ask(_view, AbandonTitle, $"Abandon {_assets.QuestName(quest)}? Its progress is lost.", () =>
            {
                var read = _reader.Snapshot.Value;
                if (_isClosed || _hold.IsHeld(quest) || IndexOf(read.Taken, read, quest) < 0)
                {
                    return;
                }

                _sender.Abandon(quest);
                _hold.Hold(quest);
                Frame();
            });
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

        /// <summary>The shown tab's chosen quest as drawn last, and its state there.</summary>
        private bool TryFindChosen(out ContentId quest, out QuestState state)
        {
            quest = _view.Chosen;
            state = QuestState.None;
            if (quest.IsNone)
            {
                return false;
            }

            var read = _reader.Snapshot.Value;
            var rows = RowsOf(read, _view.Tab);
            int index = IndexOf(rows, read, quest);
            if (index < 0)
            {
                return false;
            }

            state = rows[index].State;
            return true;
        }

        /// <summary>Whether an NPC gives it: it is taken and claimed only there.</summary>
        private bool IsOfNpc(ContentId quest)
        {
            return FactsOf(quest) is { } facts && !facts.Giver.IsNone;
        }

        /// <summary>Whether it is a step of the training, which can't be abandoned.</summary>
        private bool IsTraining(ContentId quest)
        {
            return FactsOf(quest) is { IsTraining: true };
        }

        private QuestFacts? FactsOf(ContentId quest)
        {
            var quests = _reader.Snapshot.Value.Quests;
            for (int i = 0; i < quests.Count; i++)
            {
                if (quests[i].Id == quest)
                {
                    return quests[i];
                }
            }

            return null;
        }

        /// <summary>The tab's chosen quest's row; the first row when it left the tab or none was chosen; -1 for an empty tab.</summary>
        private int IndexOfChosen(QuestsSnapshot read, IReadOnlyList<QuestRow> rows)
        {
            if (rows.Count == 0)
            {
                return -1;
            }

            var chosen = _chosen[(int)_view.Tab];
            int index = chosen.IsNone ? -1 : IndexOf(rows, read, chosen);
            return Math.Max(index, 0);
        }

        private IReadOnlyList<QuestRow> RowsOf(QuestsSnapshot read, QuestsTab tab)
        {
            switch (tab)
            {
                case QuestsTab.Taken:
                    return read.Taken;
                case QuestsTab.Available:
                    return read.Available;
                default:
                    return read.Completed;
            }
        }

        private int IndexOf(IReadOnlyList<QuestRow> rows, QuestsSnapshot read, ContentId quest)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (read.Quests[rows[i].Quest].Id == quest)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
