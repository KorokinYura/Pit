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
    /// <summary>Restores the quest log: the taken quests with their progress and the completed ones.</summary>
    internal sealed class QuestRestorer
    {
        private readonly LoadContext _context;
        private readonly EntityCommandBuffer _commands;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly SimConfig _config;

        public QuestRestorer(LoadContext context)
        {
            _context = context;
            _commands = context.Commands;
            _content = context.Content;
            _config = context.Config;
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

                if (active.Length >= _config.MaxActiveQuests)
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
        }
    }
}
