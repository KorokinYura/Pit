using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Takes quests into the quest log with the progress of EarlierKills, nearly always zero, when QuestTakeRule allows it (the
    /// interface asks the same rule): from anywhere, or beside the NPC that gives the quest (QuestGivers). A refusal says
    /// QuestRefusals' words. Requests are applied in the order of OrderedQuestRequest.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(BuybackItemSystem))]
    public partial struct TakeQuestSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _npcs;
        private EntityQuery _characters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<TakeQuestRequest>().Build();
            _npcs = SystemAPI.QueryBuilder().WithAll<Npc, LocalTransform, LocationId>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<QuestLog>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<LocationRegistry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; quest progress and snapshots may read the quest log.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            // Asked through read-only lookups; the log is indexed read-write only for a quest taken, so a refused take
            // moves no change version.
            var config = SystemAPI.GetSingleton<SimConfig>();
            var rule = new QuestTakeRule(SystemAPI.GetBufferLookup<ActiveQuest>(true)[log], SystemAPI.GetBufferLookup<CompletedQuest>(true)[log], config);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var givers = new QuestGivers(new TalkRule(config), living, _npcs, SystemAPI.GetComponentLookup<Npc>(true), SystemAPI.GetComponentLookup<LocalTransform>(true), SystemAPI.GetComponentLookup<BodyRadius>(true));
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var earlier = new EarlierKills(registry, SystemAPI.GetComponentLookup<Location>(true), SystemAPI.GetBufferLookup<SpawnSlotState>(true), SystemAPI.GetSingleton<SimClock>().Tick);
            var logs = SystemAPI.GetBufferLookup<ActiveQuest>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<TakeQuestRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedQuestRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new OrderedQuestRequest(requests[i].QuestId, requests[i].Character, persistentIds);
            }

            ordered.Sort();
            var characters = _characters.ToComponentDataArray<Character>(Allocator.Temp);
            int highestLevel = new HighestLevel(characters).Value;
            for (int i = 0; i < ordered.Length; i++)
            {
                var questId = ordered[i].QuestId;
                int index = content.Value.FindQuest(questId);
                var answer = rule.Check(questId, highestLevel, ref content.Value);
                if (answer == QuestTake.Allowed && givers.IsFarFromGiver(ordered[i].Character, ref content.Value.Quests[index]))
                {
                    answer = QuestTake.FarFromGiver;
                }

                if (answer != QuestTake.Allowed)
                {
                    rejections.Reject(ReasonOf(answer));
                    continue;
                }

                logs[log].Add(new ActiveQuest { QuestId = questId, Progress = earlier.Count(ref content.Value.Quests[index], ref content.Value) });
            }

            requests.Dispose();
            ordered.Dispose();
            characters.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>A refusal's words; Allowed is never asked, so it has none.</summary>
        private FixedString128Bytes ReasonOf(QuestTake answer)
        {
            FixedString128Bytes reason = default;
            switch (answer)
            {
                case QuestTake.Unknown:
                    reason = QuestRefusals.Unknown;
                    break;
                case QuestTake.Taken:
                    reason = QuestRefusals.Taken;
                    break;
                case QuestTake.Completed:
                    reason = QuestRefusals.Completed;
                    break;
                case QuestTake.Retired:
                    reason = QuestRefusals.Retired;
                    break;
                case QuestTake.NeedsQuest:
                    reason = QuestRefusals.NeedsQuest;
                    break;
                case QuestTake.NeedsLevel:
                    reason = QuestRefusals.NeedsLevel;
                    break;
                case QuestTake.LogFull:
                    reason = QuestRefusals.LogFull;
                    break;
                case QuestTake.FarFromGiver:
                    reason = QuestRefusals.FarFromGiver;
                    break;
            }

            return reason;
        }
    }
}
