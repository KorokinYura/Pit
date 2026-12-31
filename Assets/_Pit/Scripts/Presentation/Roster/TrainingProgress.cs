using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// Where the player is in the training, from the quest log's read (<see cref="QuestsReader"/>): its quest at hand and
    /// whether any is left. Content without a training has it finished.
    /// </summary>
    public sealed class TrainingProgress
    {
        private readonly QuestsReader _quests;

        public TrainingProgress(QuestsReader quests)
        {
            _quests = quests;
        }

        /// <summary>Changes with everything it says.</summary>
        public uint Version => _quests.Snapshot.Version;

        /// <summary>Every quest of the training was claimed; false until the quest log was read (a game's first frames).</summary>
        public bool IsFinished
        {
            get
            {
                if (!_quests.IsRead)
                {
                    return false;
                }

                var read = _quests.Snapshot.Value;
                for (int i = 0; i < read.Quests.Count; i++)
                {
                    if (read.Quests[i].IsTraining && !Contains(read.Completed, i))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Reads the quest log if it changed; for whoever asks where no interface does (Quick start).</summary>
        public void Read()
        {
            _quests.Read();
        }

        /// <summary>The training's taken quest, else the one that can be taken next (none of them waits for a level); false after the training.</summary>
        public bool TryFindCurrent(out QuestFacts quest, out QuestRow row)
        {
            var read = _quests.Snapshot.Value;
            return TryFindIn(read.Taken, read, out quest, out row) || TryFindIn(read.Available, read, out quest, out row);
        }

        /// <summary>What a quest asks and gives, whatever its state; false for one the content doesn't have.</summary>
        public bool TryFindFacts(ContentId quest, out QuestFacts facts)
        {
            var quests = _quests.Snapshot.Value.Quests;
            for (int i = 0; i < quests.Count; i++)
            {
                if (quests[i].Id == quest)
                {
                    facts = quests[i];
                    return true;
                }
            }

            facts = null!;
            return false;
        }

        /// <summary>Whether the quest is taken or was claimed.</summary>
        public bool HasBegun(ContentId quest)
        {
            var read = _quests.Snapshot.Value;
            for (int i = 0; i < read.Quests.Count; i++)
            {
                if (read.Quests[i].Id == quest)
                {
                    return Contains(read.Taken, i) || Contains(read.Completed, i);
                }
            }

            return false;
        }

        private bool TryFindIn(IReadOnlyList<QuestRow> rows, QuestsSnapshot read, out QuestFacts quest, out QuestRow found)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                quest = read.Quests[rows[i].Quest];
                if (quest.IsTraining)
                {
                    found = rows[i];
                    return true;
                }
            }

            quest = null!;
            found = default;
            return false;
        }

        private bool Contains(IReadOnlyList<QuestRow> rows, int quest)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Quest == quest)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
