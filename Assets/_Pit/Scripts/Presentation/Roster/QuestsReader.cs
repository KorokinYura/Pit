using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// Reads the quest log for the quests window, the group panel's mark and the NPCs who give quests (<see cref="NpcQuests"/>): read-only, with no allocation once warm. The
    /// log is read again only when its taken or completed quests' chunk change version, the content blob,
    /// SimConfig.MaxActiveQuests or the highest character's level changed, so a steady frame costs a few version reads. The rows follow the catalog's
    /// order (ContentAssetIndex.QuestIds), those that wait for a level after the rest of Available; the blob gives the rules data; what may be taken is QuestTakeRule's answer, as
    /// TakeQuestSystem asks it.
    /// </summary>
    public sealed class QuestsReader
    {
        private readonly EntityManager _entityManager;
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _log;
        private readonly EntityQuery _content;
        private readonly EntityQuery _config;
        private readonly HighestLevelReader _highestLevel;
        // A quest's index in the snapshot's quests.
        private readonly Dictionary<ContentId, int> _indices = new Dictionary<ContentId, int>();
        // The quests that wait for a level, while the rows are filled.
        private readonly List<int> _waiting = new List<int>();
        // What the snapshot was read at.
        private Entity _readLog;
        private uint _readActive;
        private uint _readCompleted;
        private BlobAssetReference<ContentBlob> _readContent;
        private int _readMaxActive;
        private int _readLevel;
        // A read made while a version read was the world's current one may miss a later write in that same version.
        private bool _isSure;
        private bool _isChanged;

        public QuestsReader(World world, ContentAssetIndex assets)
        {
            _entityManager = world.EntityManager;
            _assets = assets;
            // Owned by the world and disposed with it.
            _log = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<QuestLog>(), ComponentType.ReadOnly<ActiveQuest>(), ComponentType.ReadOnly<CompletedQuest>());
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _config = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            _highestLevel = new HighestLevelReader(_entityManager);
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<QuestsSnapshot> Snapshot { get; } = new ObservableData<QuestsSnapshot>(new QuestsSnapshot());

        /// <summary>The quest log was read at least once: before that the snapshot is empty.</summary>
        public bool IsRead => _readContent.IsCreated;

        /// <summary>Reads the quest log if it may have changed since the last read; without the log, the content or the config, nothing.</summary>
        public void Read()
        {
            if (!_log.TryGetSingletonEntity<QuestLog>(out var log) || !_content.TryGetSingleton<ContentDatabase>(out var content) || !_config.TryGetSingleton<SimConfig>(out var config))
            {
                return;
            }

            // A job's write moves the version when the job has run.
            _entityManager.CompleteDependencyBeforeRO<ActiveQuest>();
            _entityManager.CompleteDependencyBeforeRO<CompletedQuest>();
            var chunk = _entityManager.GetChunk(log);
            var activeType = _entityManager.GetBufferTypeHandle<ActiveQuest>(true);
            var completedType = _entityManager.GetBufferTypeHandle<CompletedQuest>(true);
            uint active = chunk.GetChangeVersion(ref activeType);
            uint completed = chunk.GetChangeVersion(ref completedType);
            int level = _highestLevel.Read();
            bool isNewContent = content.Blob != _readContent;
            if (_isSure && log == _readLog && active == _readActive && completed == _readCompleted && !isNewContent && config.MaxActiveQuests == _readMaxActive && level == _readLevel)
            {
                return;
            }

            // A later write in the world's current version keeps that version: a read made at it is read again.
            uint now = _entityManager.GlobalSystemVersion;
            _isSure = active != now && completed != now;
            _readLog = log;
            _readActive = active;
            _readCompleted = completed;
            _readContent = content.Blob;
            _readMaxActive = config.MaxActiveQuests;
            _readLevel = level;
            _isChanged = false;
            if (isNewContent)
            {
                ReadQuests(ref content.Blob.Value);
            }

            Fill(log, ref content.Blob.Value, config, level);
            if (_isChanged)
            {
                Snapshot.Set(Snapshot.Value);
            }
        }

        /// <summary>The catalog's quests the blob has, in the catalog's order; only when the blob changed.</summary>
        private void ReadQuests(ref ContentBlob content)
        {
            var quests = Snapshot.Value.QuestList;
            quests.Clear();
            _indices.Clear();
            var objectives = new List<QuestObjective>();
            var rewards = new List<QuestReward>();
            foreach (var id in _assets.QuestIds)
            {
                int index = content.FindQuest(id);
                if (index < 0)
                {
                    continue;
                }

                ref var quest = ref content.Quests[index];
                objectives.Clear();
                for (int o = 0; o < quest.Objectives.Length; o++)
                {
                    ref var objective = ref quest.Objectives[o];
                    objectives.Add(new QuestObjective(objective.Kind, objective.EnemyId, objective.LocationId, objective.ItemId, objective.Count, objective.NpcId));
                }

                rewards.Clear();
                for (int r = 0; r < quest.RewardItems.Length; r++)
                {
                    rewards.Add(new QuestReward(quest.RewardItems[r].ItemId, quest.RewardItems[r].Count));
                }

                _indices.Add(id, quests.Count);
                quests.Add(new QuestFacts(id, quest.IsRepeatable, objectives, quest.RewardGold, rewards, quest.RewardActiveCharacterSlots, quest.GiverId, quest.IsTraining, quest.OpensLocations.ToArray(), quest.RewardFreeHires, quest.RequiredLevel, LocationOf(quest.GiverId, ref content), quest.RequiredQuestId));
            }

            _isChanged = true;
        }

        /// <summary>The location outside the village where this NPC stands; none for none.</summary>
        private ContentId LocationOf(ContentId npc, ref ContentBlob content)
        {
            for (int l = 0; l < content.Locations.Length && !npc.IsNone; l++)
            {
                ref var location = ref content.Locations[l];
                for (int n = 0; n < location.Npcs.Length && !location.IsHub; n++)
                {
                    if (location.Npcs[n].Id == npc)
                    {
                        return location.Id;
                    }
                }
            }

            return default;
        }

        private void Fill(Entity log, ref ContentBlob content, in SimConfig config, int highestLevel)
        {
            var snapshot = Snapshot.Value;
            var active = _entityManager.GetBuffer<ActiveQuest>(log, true);
            var completed = _entityManager.GetBuffer<CompletedQuest>(log, true);
            var rule = new QuestTakeRule(active, completed, config);
            int taken = 0;
            int available = 0;
            bool isAnyReady = false;
            _waiting.Clear();
            for (int q = 0; q < snapshot.QuestList.Count; q++)
            {
                var quest = snapshot.QuestList[q];
                int activeIndex = IndexOf(active, quest.Id);
                if (activeIndex >= 0)
                {
                    var progress = active[activeIndex].Progress;
                    bool isReady = IsMet(quest, progress);
                    isAnyReady |= isReady;
                    Put(snapshot.TakenRows, taken++, new QuestRow(q, isReady ? QuestState.Ready : QuestState.Taken, progress));
                }

                var answer = rule.Check(quest.Id, highestLevel, ref content);
                if (answer == QuestTake.Allowed || answer == QuestTake.LogFull)
                {
                    Put(snapshot.AvailableRows, available++, new QuestRow(q, answer == QuestTake.Allowed ? QuestState.Takeable : QuestState.LogFull, int4.zero));
                }
                else if (answer == QuestTake.NeedsLevel)
                {
                    _waiting.Add(q);
                }
            }

            foreach (int q in _waiting)
            {
                Put(snapshot.AvailableRows, available++, new QuestRow(q, QuestState.NeedsLevel, int4.zero));
            }

            // CompletedQuest records only a quest's first completion, in order: read backwards, the newest comes first.
            int done = 0;
            for (int i = completed.Length - 1; i >= 0; i--)
            {
                if (_indices.TryGetValue(completed[i].QuestId, out int q))
                {
                    Put(snapshot.CompletedRows, done++, new QuestRow(q, QuestState.Completed, int4.zero));
                }
            }

            EndAt(snapshot.TakenRows, taken);
            EndAt(snapshot.AvailableRows, available);
            EndAt(snapshot.CompletedRows, done);
            if (snapshot.TakenCount != active.Length || snapshot.MaxActive != config.MaxActiveQuests || snapshot.AnyReady != isAnyReady)
            {
                snapshot.TakenCount = active.Length;
                snapshot.MaxActive = config.MaxActiveQuests;
                snapshot.AnyReady = isAnyReady;
                _isChanged = true;
            }
        }

        /// <summary>Every objective met by the shown progress, as the window's Claim reads it.</summary>
        private bool IsMet(QuestFacts quest, int4 progress)
        {
            for (int o = 0; o < quest.Objectives.Count && o < ActiveQuest.MaxObjectives; o++)
            {
                if (progress[o] < quest.Objectives[o].Count)
                {
                    return false;
                }
            }

            return true;
        }

        private int IndexOf(DynamicBuffer<ActiveQuest> active, ContentId questId)
        {
            for (int i = 0; i < active.Length; i++)
            {
                if (active[i].QuestId == questId)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Put(List<QuestRow> rows, int index, QuestRow row)
        {
            if (index < rows.Count)
            {
                if (!rows[index].Equals(row))
                {
                    rows[index] = row;
                    _isChanged = true;
                }

                return;
            }

            rows.Add(row);
            _isChanged = true;
        }

        private void EndAt(List<QuestRow> rows, int count)
        {
            if (rows.Count > count)
            {
                rows.RemoveRange(count, rows.Count - count);
                _isChanged = true;
            }
        }
    }
}
