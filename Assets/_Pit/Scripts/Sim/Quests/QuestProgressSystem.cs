using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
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
    /// enemy, anywhere or in the death's location; the victim still exists until EnemyDeathSystem. TalkTo counts the tick's
    /// talks, HitEnemy and Autobattle its blows by characters, Craft the runs of its recipes that take the item, one made in the
    /// tick of the take too. Visit keeps the most living members of one group that ever stood in its location at once (GroupsTogether),
    /// looked at every tick while it isn't met. BringItems, ReachLevel, WearItem, LearnSkill and Hire follow the stash
    /// and the characters (ObjectiveProgress). A tick without deaths, talks, crafts, hits a taken quest asks for or more
    /// at a Visit's location than ever, on which nothing the pass reads changed since the last update, returns before it. The quest log
    /// and the stash are only read, and a quest is written only when its capped progress changed, so a steady tick moves neither's change version. Levels gained this
    /// tick show on the next one, since LevelUpSystem runs later in the group; claiming checks the live level, so nothing
    /// waits on it.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(KillRewardSystem))]
    [UpdateBefore(typeof(EnemyDeathSystem))]
    public partial struct QuestProgressSystem : ISystem
    {
        private EntityQuery _deaths;
        private EntityQuery _talks;
        private EntityQuery _hits;
        private EntityQuery _crafts;
        private EntityQuery _characters;
        private EntityQuery _groups;
        private int _fullPasses;
        // As the last full pass counted them.
        private int _characterCount;

        /// <summary>Read-only diagnostics: how many updates went through the quests, not returning early. Never used for work.</summary>
        public readonly int FullPasses => _fullPasses;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deaths = SystemAPI.QueryBuilder().WithAll<UnitDiedEvent>().Build();
            _talks = SystemAPI.QueryBuilder().WithAll<TalkedEvent>().Build();
            _hits = SystemAPI.QueryBuilder().WithAll<HitEvent>().Build();
            _crafts = SystemAPI.QueryBuilder().WithAll<ItemCraftedEvent>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            _groups = SystemAPI.QueryBuilder().WithAll<Group, GroupMemberEntry>().Build();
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

            // Events are asked every tick, since each lives for one; a fight's hits count only for a quest that asks for them.
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            bool hasHits = !_hits.IsEmpty && AsksForHits(active, ref content.Value);
            var together = new GroupsTogether(
                _groups,
                new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true)),
                SystemAPI.GetComponentLookup<Location>(true),
                SystemAPI.GetComponentLookup<Group>(true),
                SystemAPI.GetBufferLookup<GroupMemberEntry>(true),
                new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager));
            bool hasMoreTogether = HasMoreTogether(active, ref together, ref content.Value);
            if (_deaths.IsEmpty && _talks.IsEmpty && _crafts.IsEmpty && !hasHits && !hasMoreTogether && !IsAnyInputChanged(ref state, log))
            {
                return;
            }

            _fullPasses++;
            _characterCount = _characters.CalculateEntityCount();
            var stash = new InventoryEditor(SystemAPI.GetBufferLookup<InventorySlot>(true)[SystemAPI.GetSingletonEntity<SharedStash>()], content);
            var progress = new ObjectiveProgress(stash, _characters, SystemAPI.GetBufferLookup<EquipmentSlot>(true), SystemAPI.GetBufferLookup<KnownSkill>(true), content);
            var kills = CollectKills(ref state);
            var talks = CollectTalks(ref state);
            var blows = CollectBlows(ref state, hasHits);
            var crafts = _crafts.ToComponentDataArray<ItemCraftedEvent>(Allocator.Temp);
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
                    int counted = quest.Progress[o] + objective.Kind switch
                    {
                        QuestObjectiveKind.Kill => CountKills(kills, objective.EnemyId, objective.LocationId),
                        QuestObjectiveKind.TalkTo => CountTalks(talks, objective.NpcId),
                        QuestObjectiveKind.HitEnemy => CountBlows(blows, objective.EnemyId),
                        QuestObjectiveKind.Autobattle => CountAutoBlows(blows),
                        QuestObjectiveKind.Craft => CountRuns(crafts, objective.ItemId, ref content.Value),
                        // Only what is more than ever: the most is kept.
                        QuestObjectiveKind.Visit => math.max(0, together.CountMost(objective.LocationId) - quest.Progress[o]),
                        _ => 0,
                    };
                    quest.Progress[o] = math.min(objective.Count, progress.Calculate(ref objective, counted));
                }

                // Only a quest whose capped progress changed is written.
                if (!quest.Progress.Equals(active[q].Progress))
                {
                    var written = logs[log];
                    written[q] = quest;
                }
            }

            kills.Dispose();
            talks.Dispose();
            blows.Dispose();
            crafts.Dispose();
        }

        /// <summary>Whether a taken quest still counts hits: one whose hits are done may stay taken long after.</summary>
        private bool AsksForHits(DynamicBuffer<ActiveQuest> active, ref ContentBlob content)
        {
            for (int q = 0; q < active.Length; q++)
            {
                int questIndex = content.FindQuest(active[q].QuestId);
                if (questIndex < 0)
                {
                    continue;
                }

                ref var objectives = ref content.Quests[questIndex].Objectives;
                for (int o = 0; o < objectives.Length && o < ActiveQuest.MaxObjectives; o++)
                {
                    if (objectives[o].Kind is QuestObjectiveKind.HitEnemy or QuestObjectiveKind.Autobattle && active[q].Progress[o] < objectives[o].Count)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Whether more of one group stand at an unmet Visit's location than its quest has seen: no change version tells it.</summary>
        private bool HasMoreTogether(DynamicBuffer<ActiveQuest> active, ref GroupsTogether together, ref ContentBlob content)
        {
            for (int q = 0; q < active.Length; q++)
            {
                int questIndex = content.FindQuest(active[q].QuestId);
                if (questIndex < 0)
                {
                    continue;
                }

                ref var objectives = ref content.Quests[questIndex].Objectives;
                for (int o = 0; o < objectives.Length && o < ActiveQuest.MaxObjectives; o++)
                {
                    int seen = active[q].Progress[o];
                    if (objectives[o].Kind == QuestObjectiveKind.Visit && seen < objectives[o].Count && together.CountMost(objectives[o].LocationId) > seen)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Whether the taken quests, the stash's slots, the content or a character (its level, gear or skills) may have been written since
        /// this system's last update: after it in that tick, before it in this one, or between ticks (a load). The world's
        /// version moves on after every update, so each such write is newer than LastSystemVersion, while this system's own
        /// is not. An update that returned early loses nothing: it saw no change, or no quest was taken and taking one is a
        /// change.
        /// The content goes by its singleton's version, not its blob's address, which a blob streamed in anew may reuse.
        /// A dismissed character may leave no chunk written, so another count of characters is a change too.
        /// </summary>
        private bool IsAnyInputChanged(ref SystemState state, Entity log)
        {
            uint lastVersion = state.LastSystemVersion;
            if (_characters.CalculateEntityCount() != _characterCount
                || SystemAPI.GetBufferLookup<ActiveQuest>(true).DidChange(log, lastVersion)
                || SystemAPI.GetBufferLookup<InventorySlot>(true).DidChange(SystemAPI.GetSingletonEntity<SharedStash>(), lastVersion)
                || SystemAPI.GetComponentLookup<ContentDatabase>(true).DidChange(SystemAPI.GetSingletonEntity<ContentDatabase>(), lastVersion))
            {
                return true;
            }

            var levels = SystemAPI.GetComponentTypeHandle<Character>(true);
            var equipment = SystemAPI.GetBufferTypeHandle<EquipmentSlot>(true);
            var known = SystemAPI.GetBufferTypeHandle<KnownSkill>(true);
            var chunks = _characters.ToArchetypeChunkArray(Allocator.Temp);
            bool isChanged = false;
            for (int i = 0; i < chunks.Length && !isChanged; i++)
            {
                isChanged = chunks[i].DidChange(ref levels, lastVersion) || chunks[i].DidChange(ref equipment, lastVersion) || chunks[i].DidChange(ref known, lastVersion);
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

        /// <summary>The definitions of the NPCs talked to this tick.</summary>
        private NativeList<ContentId> CollectTalks(ref SystemState state)
        {
            var talks = new NativeList<ContentId>(2, Allocator.Temp);
            var npcs = SystemAPI.GetComponentLookup<Npc>(true);
            foreach (var talk in SystemAPI.Query<RefRO<TalkedEvent>>())
            {
                if (npcs.TryGetComponent(talk.ValueRO.Npc, out var npc))
                {
                    talks.Add(npc.DefinitionId);
                }
            }

            return talks;
        }

        /// <summary>This tick's hits by characters on enemies, damage over time left out: it goes on after the character stopped fighting.</summary>
        private NativeList<Blow> CollectBlows(ref SystemState state, bool hasHits)
        {
            var blows = new NativeList<Blow>(8, Allocator.Temp);
            if (!hasHits)
            {
                return blows;
            }

            var enemies = SystemAPI.GetComponentLookup<EnemyUnit>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var controls = SystemAPI.GetComponentLookup<Control>(true);
            foreach (var hit in SystemAPI.Query<RefRO<HitEvent>>())
            {
                var source = hit.ValueRO.Source;
                if (!hit.ValueRO.IsOverTime && characters.HasComponent(source) && enemies.TryGetComponent(hit.ValueRO.Target, out var enemy))
                {
                    blows.Add(new Blow { EnemyId = enemy.DefinitionId, IsAuto = controls.TryGetComponent(source, out var control) && control.Mode == ControlMode.Auto });
                }
            }

            return blows;
        }

        private int CountTalks(NativeList<ContentId> talks, ContentId npcId)
        {
            int count = 0;
            for (int i = 0; i < talks.Length; i++)
            {
                count += talks[i] == npcId ? 1 : 0;
            }

            return count;
        }

        private int CountBlows(NativeList<Blow> blows, ContentId enemyId)
        {
            int count = 0;
            for (int i = 0; i < blows.Length; i++)
            {
                count += blows[i].EnemyId == enemyId ? 1 : 0;
            }

            return count;
        }

        private int CountAutoBlows(NativeList<Blow> blows)
        {
            int count = 0;
            for (int i = 0; i < blows.Length; i++)
            {
                count += blows[i].IsAuto ? 1 : 0;
            }

            return count;
        }

        /// <summary>The runs of the recipes that take the item.</summary>
        private int CountRuns(NativeArray<ItemCraftedEvent> crafts, ContentId itemId, ref ContentBlob content)
        {
            int count = 0;
            for (int i = 0; i < crafts.Length; i++)
            {
                int recipeIndex = content.FindRecipe(crafts[i].RecipeId);
                count += recipeIndex >= 0 && Takes(ref content.Recipes[recipeIndex], itemId) ? crafts[i].Times : 0;
            }

            return count;
        }

        private bool Takes(ref RecipeBlob recipe, ContentId itemId)
        {
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                if (recipe.Ingredients[i].ItemId == itemId)
                {
                    return true;
                }
            }

            return false;
        }

        private struct Blow
        {
            public ContentId EnemyId;
            /// <summary>By a character on autobattle.</summary>
            public bool IsAuto;
        }

        private struct Kill
        {
            public ContentId EnemyId;
            public ContentId LocationId;
        }
    }
}
