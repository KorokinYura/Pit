using System;
using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// What an NPC has to say about the quests it gives, from the quests' read (<see cref="QuestsReader"/>, as of its last
    /// read). One that waits for a level (QuestState.NeedsLevel) it keeps to itself. Allocates nothing.
    /// </summary>
    public sealed class NpcQuests
    {
        private readonly QuestsReader _quests;
        private readonly ContentAssetIndex _assets;

        public NpcQuests(QuestsReader quests, ContentAssetIndex assets)
        {
            _quests = quests;
            _assets = assets;
        }

        /// <summary>Whether a quest of its is taken or can be: only then is it worth a walk. One without a word yet counts: it may be met on arrival.</summary>
        public bool HasAny(ContentId npc)
        {
            var read = _quests.Snapshot.Value;
            return TryFindIn(read.Taken, npc, QuestState.Ready, false, out _)
                || TryFindIn(read.Taken, npc, QuestState.Taken, false, out _)
                || TryFindIn(read.Available, npc, QuestState.None, false, out _);
        }

        /// <summary>
        /// The quest it talks about now: one ready to claim, then one it offers, then a taken one; of several the first in the
        /// catalog's order, those it has no words for left out.
        /// </summary>
        public bool TryFind(ContentId npc, out QuestRow row)
        {
            var read = _quests.Snapshot.Value;
            return TryFindIn(read.Taken, npc, QuestState.Ready, true, out row)
                || TryFindIn(read.Available, npc, QuestState.None, true, out row)
                || TryFindIn(read.Taken, npc, QuestState.Taken, true, out row);
        }

        /// <summary>The quest's row while it is taken or can be; false for one it no longer talks about.</summary>
        public bool TryFindQuest(ContentId quest, out QuestRow row)
        {
            var read = _quests.Snapshot.Value;
            return TryFindRow(read.Taken, quest, out row) || TryFindRow(read.Available, quest, out row);
        }

        public QuestFacts FactsOf(in QuestRow row)
        {
            return _quests.Snapshot.Value.Quests[row.Quest];
        }

        /// <summary>What it says about the quest in this state, one after another; a taken quest without lines of its own has the offer's.</summary>
        public IReadOnlyList<string> LinesOf(in QuestRow row)
        {
            if (!_assets.TryGetQuest(FactsOf(row).Id, out var quest))
            {
                return Array.Empty<string>();
            }

            switch (row.State)
            {
                case QuestState.Ready:
                    return quest.DoneLines;
                case QuestState.Taken:
                    return quest.MetLines.Count > 0 ? quest.MetLines : quest.OfferLines;
                default:
                    return quest.OfferLines;
            }
        }

        private bool TryFindRow(IReadOnlyList<QuestRow> rows, ContentId quest, out QuestRow found)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (FactsOf(rows[i]).Id == quest && rows[i].State != QuestState.NeedsLevel)
                {
                    found = rows[i];
                    return true;
                }
            }

            found = default;
            return false;
        }

        /// <param name="state">None for any but NeedsLevel.</param>
        private bool TryFindIn(IReadOnlyList<QuestRow> rows, ContentId npc, QuestState state, bool needsLines, out QuestRow found)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                bool isWanted = !npc.IsNone && FactsOf(row).Giver == npc && (state == QuestState.None ? row.State != QuestState.NeedsLevel : row.State == state);
                if (isWanted && (!needsLines || LinesOf(row).Count > 0))
                {
                    found = row;
                    return true;
                }
            }

            found = default;
            return false;
        }
    }
}
