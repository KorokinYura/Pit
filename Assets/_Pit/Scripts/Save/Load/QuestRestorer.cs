using System;
using System.Collections.Generic;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Save.Load
{
    /// <summary>
    /// Restores the quest log: the taken quests with their progress and the completed ones. An old save has the training behind it. The log's limit drops
    /// no quest of the training.
    /// </summary>
    internal sealed class QuestRestorer
    {
        private readonly LoadContext _context;
        private readonly EntityCommandBuffer _commands;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly SimConfig _config;
        private readonly OwedSteps _owed;
        private readonly bool _isOld;

        /// <param name="isOld">The save is from before the training.</param>
        public QuestRestorer(LoadContext context, OwedSteps owed, bool isOld)
        {
            _owed = owed;
            _context = context;
            _commands = context.Commands;
            _content = context.Content;
            _config = context.Config;
            _isOld = isOld;
        }

        public void RestoreQuests(SaveGame save)
        {
            var questLog = _context.GetSingletonEntity<QuestLog>();
            var active = _commands.SetBuffer<ActiveQuest>(questLog);
            var taken = new HashSet<int>();
            foreach (var record in save.ActiveQuests)
            {
                int questIndex = record == null ? -1 : _content.Value.FindQuest(new ContentId(record.QuestId));
                if (questIndex < 0 || !taken.Add(record!.QuestId))
                {
                    _context.Warn($"A taken quest {record?.QuestId} is unknown or repeated; it is dropped.");
                    continue;
                }

                if (active.Length >= _config.MaxActiveQuests && !_content.Value.Quests[questIndex].IsTraining)
                {
                    _context.Warn($"Only {_config.MaxActiveQuests} quests can be taken at once; quest {record.QuestId} is dropped.");
                    continue;
                }

                var progress = default(int4);
                int objectives = Math.Min(_content.Value.Quests[questIndex].Objectives.Length, record.Progress.Count);
                for (int o = 0; o < objectives; o++)
                {
                    progress[o] = Math.Max(0, record.Progress[o]);
                }

                active.Add(new ActiveQuest { QuestId = new ContentId(record.QuestId), Progress = progress });
            }

            var completed = _commands.SetBuffer<CompletedQuest>(questLog);
            var done = new HashSet<int>();
            foreach (int questId in save.CompletedQuests)
            {
                if (_content.Value.FindQuest(new ContentId(questId)) < 0)
                {
                    _context.Warn($"A completed quest {questId} is unknown; it is dropped.");
                    continue;
                }

                if (done.Add(questId))
                {
                    completed.Add(new CompletedQuest { QuestId = new ContentId(questId) });
                }
            }

            RestoreTraining(active, completed, taken, done);
        }

        /// <summary>
        /// An old save gets every quest of the training as completed. A newer one that has none, neither taken nor completed, is
        /// from a build between the closed village and the training: it begins with the first, which nobody could give it. One behind which a step no NPC
        /// gives was built since gets that step.
        /// </summary>
        private void RestoreTraining(DynamicBuffer<ActiveQuest> active, DynamicBuffer<CompletedQuest> completed, HashSet<int> taken, HashSet<int> done)
        {
            ref var quests = ref _content.Value.Quests;
            bool hasAny = false;
            for (int q = 0; q < quests.Length; q++)
            {
                var id = quests[q].Id;
                if (!quests[q].IsTraining)
                {
                    continue;
                }

                hasAny |= taken.Contains(id.Value) || done.Contains(id.Value);
                if (_isOld && done.Add(id.Value))
                {
                    completed.Add(new CompletedQuest { QuestId = id });
                }
            }

            int root = _content.Value.FindTrainingRoot();
            if (!_isOld && !hasAny && root >= 0)
            {
                active.Add(new ActiveQuest { QuestId = quests[root].Id });
            }

            foreach (int q in _owed.Quests)
            {
                active.Add(new ActiveQuest { QuestId = quests[q].Id });
            }
        }
    }
}
