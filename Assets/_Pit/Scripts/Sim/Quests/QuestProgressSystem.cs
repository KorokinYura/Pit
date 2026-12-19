using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Keeps the live progress of every active quest objective, capped at its Count. Kill: each enemy death this tick
    /// credited to the player (KillCredit, the same rule as KillRewardSystem) adds one to the objectives naming that
    /// enemy, anywhere or in the death's location; the victim still exists until EnemyDeathSystem. BringItems and
    /// ReachLevel follow the stash and the characters (ObjectiveProgress). A tick without deaths on which nothing the pass
    /// reads changed since the last update returns before it. The quest log and the stash are only read, and a quest is
    /// written only when its capped progress changed, so a steady tick moves neither's change version. Levels gained this
    /// tick show on the next one, since LevelUpSystem runs later in the group; claiming checks the live level, so nothing
    /// waits on it.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(KillRewardSystem))]
    [UpdateBefore(typeof(EnemyDeathSystem))]
    public partial struct QuestProgressSystem : ISystem
    {
        private EntityQuery _deaths;
        private EntityQuery _characters;
        private int _fullPasses;

        /// <summary>Read-only diagnostics: how many updates went through the quests, not returning early. Never used for work.</summary>
        public readonly int FullPasses => _fullPasses;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deaths = SystemAPI.QueryBuilder().WithAll<UnitDiedEvent>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            state.RequireForUpdate<QuestLog>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<LocationRegistry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; earlier jobs write inventories and levels.
            state.CompleteDependency();
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            // Read through read-only lookups: indexing a read-write one moves the chunk's change version even when
            // nothing is written, and the quest log's and the stash's readers would then read again every tick.
            var active = SystemAPI.GetBufferLookup<ActiveQuest>(true)[log];
            if (active.Length == 0)
            {
                return;
            }

            // Deaths are asked every tick, since a death event lives for one.
            if (_deaths.IsEmpty && !IsAnyInputChanged(ref state, log))
            {
                return;
            }

            _fullPasses++;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var stash = new InventoryEditor(SystemAPI.GetBufferLookup<InventorySlot>(true)[SystemAPI.GetSingletonEntity<SharedStash>()], content);
            var progress = new ObjectiveProgress(stash, _characters);
            var kills = CollectKills(ref state);
            var logs = SystemAPI.GetBufferLookup<ActiveQuest>();

            for (int q = 0; q < active.Length; q++)
            {
                int questIndex = content.Value.FindQuest(active[q].QuestId);
                if (questIndex < 0)
                {
                    continue;
                }

                ref var objectives = ref content.Value.Quests[questIndex].Objectives;
                var quest = active[q];
                for (int o = 0; o < objectives.Length && o < ActiveQuest.MaxObjectives; o++)
                {
                    ref var objective = ref objectives[o];
                    int killed = objective.Kind == QuestObjectiveKind.Kill ? quest.Progress[o] + CountKills(kills, objective.EnemyId, objective.LocationId) : 0;
                    quest.Progress[o] = math.min(objective.Count, progress.Calculate(ref objective, killed));
                }

                // Only a quest whose capped progress changed is written.
                if (!quest.Progress.Equals(active[q].Progress))
                {
                    var written = logs[log];
                    written[q] = quest;
                }
            }

            kills.Dispose();
        }

        /// <summary>
        /// Whether the taken quests, the stash's slots, the content or a character (its level) may have been written since
        /// this system's last update: after it in that tick, before it in this one, or between ticks (a load). The world's
        /// version moves on after every update, so each such write is newer than LastSystemVersion, while this system's own
        /// is not. An update that returned early loses nothing: it saw no change, or no quest was taken and taking one is a
        /// change.
        /// The content goes by its singleton's version, not its blob's address, which a blob streamed in anew may reuse.
        /// Characters are never destroyed, so a lost one needs no check.
        /// </summary>
        private bool IsAnyInputChanged(ref SystemState state, Entity log)
        {
            uint lastVersion = state.LastSystemVersion;
            if (SystemAPI.GetBufferLookup<ActiveQuest>(true).DidChange(log, lastVersion)
                || SystemAPI.GetBufferLookup<InventorySlot>(true).DidChange(SystemAPI.GetSingletonEntity<SharedStash>(), lastVersion)
                || SystemAPI.GetComponentLookup<ContentDatabase>(true).DidChange(SystemAPI.GetSingletonEntity<ContentDatabase>(), lastVersion))
            {
                return true;
            }

            var levels = SystemAPI.GetComponentTypeHandle<Character>(true);
            var chunks = _characters.ToArchetypeChunkArray(Allocator.Temp);
            bool isChanged = false;
            for (int i = 0; i < chunks.Length && !isChanged; i++)
            {
                isChanged = chunks[i].DidChange(ref levels, lastVersion);
            }

            chunks.Dispose();
            return isChanged;
        }

        /// <summary>
        /// This tick's credited enemy kills: the victim's definition and the death location's definition. Counting
        /// doesn't depend on order; the deaths are still read in UnitDiedEventOrder, as every death consumer does.
        /// </summary>
        private NativeList<Kill> CollectKills(ref SystemState state)
        {
            var kills = new NativeList<Kill>(4, Allocator.Temp);
            if (_deaths.IsEmpty)
            {
                return kills;
            }

            var enemies = SystemAPI.GetComponentLookup<EnemyUnit>(true);
            var credit = new KillCredit(enemies, SystemAPI.GetComponentLookup<GroupMember>(true), SystemAPI.GetBufferLookup<GroupMemberEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var deaths = new UnitDiedEventOrder(SystemAPI.GetComponentLookup<PersistentId>(true)).ToOrderedArray(_deaths, Allocator.Temp);
            for (int i = 0; i < deaths.Length; i++)
            {
                var death = deaths[i];
                if (!credit.IsCredited(death))
                {
                    continue;
                }

                var location = death.LocationIndex >= 0 && death.LocationIndex < registry.Count ? registry.GetLocation(death.LocationIndex) : Entity.Null;
                kills.Add(new Kill
                {
                    EnemyId = enemies[death.Victim].DefinitionId,
                    LocationId = locations.HasComponent(location) ? locations[location].DefinitionId : default,
                });
            }

            deaths.Dispose();
            return kills;
        }

        private int CountKills(NativeList<Kill> kills, ContentId enemyId, ContentId locationId)
        {
            int count = 0;
            for (int i = 0; i < kills.Length; i++)
            {
                if (kills[i].EnemyId == enemyId && (locationId.IsNone || kills[i].LocationId == locationId))
                {
                    count++;
                }
            }

            return count;
        }

        private struct Kill
        {
            public ContentId EnemyId;
            public ContentId LocationId;
        }
    }
}
