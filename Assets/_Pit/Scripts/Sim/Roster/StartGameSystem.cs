using System;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Stats;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Begins a new game: the first character, hired as HireRule allows it, for the price of a first hire (free while
    /// EconomyRules.FreeHires is above 0), under manual control, in a group of its own that is watched and goes into
    /// the StartLocation (ReenterLocation: it enters on the next tick, with the full health its gear gives). Without
    /// one the group stays in the hub. The training's first quest is taken with it. Taken only in a world without characters: once there is one, hired this tick
    /// or by a request before it, the request is refused. Several requests in one tick are handled in class, name and look
    /// order, so which one begins the game never depends on entity indices.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(HireCharacterSystem))]
    public partial struct StartGameSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _characters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<StartGameRequest>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LevelingRules>();
            state.RequireForUpdate<StatRules>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<StartLocation>();
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<PlayerWallet>();
            state.RequireForUpdate<QuestLog>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var leveling = SystemAPI.GetSingleton<LevelingRules>();
            var config = SystemAPI.GetSingleton<SimConfig>();
            var startLocation = SystemAPI.GetSingleton<StartLocation>().LocationId;
            var decisions = SystemAPI.GetSingleton<DecisionRules>();
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            ref var ids = ref SystemAPI.GetSingletonRW<PersistentIdAllocator>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var characters = new CharacterFactory(commands, content, SystemAPI.GetSingleton<StatRules>());
            var rule = new HireRule(config.CharacterLimit);

            bool hasBegun = !_characters.IsEmpty;
            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                if (hasBegun)
                {
                    rejections.Reject(RosterRefusals.GameBegun);
                    continue;
                }

                var request = requests[i].Request;
                var answer = rule.Check(request.Name, request.ClassId, true, request.Look, ref content.Value, economy, 0, wallet, out int classIndex);
                if (answer != HireCheck.Allowed)
                {
                    rejections.Reject(rule.ReasonOf(answer));
                    continue;
                }

                ref var characterClass = ref content.Value.Classes[classIndex];
                economy.PayHire(ref wallet);
                var stats = leveling.CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, 1);
                var character = characters.CreateNew(ids.Allocate(), default(CharacterNames).Trim(request.Name), ref characterClass, stats, request.Look, config, decisions);
                commands.SetComponent(character, new Control { Mode = ControlMode.Manual });
                CreateGroup(commands, character, ids.Allocate(), startLocation);
                TakeFirstQuest(ref state, ref content.Value, config);
                hasBegun = true;
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>The training's first quest, by itself; none for content without a training.</summary>
        private void TakeFirstQuest(ref SystemState state, ref ContentBlob content, in SimConfig config)
        {
            int root = content.FindTrainingRoot();
            if (root < 0)
            {
                return;
            }

            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            var active = SystemAPI.GetBuffer<ActiveQuest>(log);
            var questId = content.Quests[root].Id;
            // Level 0: a training quest asks for none.
            if (new QuestTakeRule(active, SystemAPI.GetBuffer<CompletedQuest>(log), config).Check(questId, 0, ref content) == QuestTake.Allowed)
            {
                active.Add(new ActiveQuest { QuestId = questId });
            }
        }

        /// <summary>The character's own group, on its way to the location (none: it stays in the hub) and asked to be watched.</summary>
        private void CreateGroup(EntityCommandBuffer commands, Entity character, ulong persistentId, ContentId location)
        {
            var noNames = new NativeHashSet<FixedString32Bytes>(1, Allocator.Temp);
            var groups = new GroupFactory(commands);
            var group = groups.Create(persistentId, default(GroupNames).FindDefault(noNames), GroupTargetMode.Defend);
            groups.Add(group, character);
            noNames.Dispose();
            if (!location.IsNone)
            {
                commands.AddComponent(group, new ReenterLocation { LocationId = location });
            }

            var observe = commands.CreateEntity();
            commands.AddComponent(observe, new ObserveGroupRequest { Group = group });
        }

        /// <summary>Requests in an order that depends only on their content (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests()
        {
            var requests = _requests.ToComponentDataArray<StartGameRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new OrderedRequest { Request = requests[i] };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public StartGameRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = Request.ClassId.Value.CompareTo(other.Request.ClassId.Value);
                if (order == 0)
                {
                    order = Request.Name.CompareTo(other.Request.Name);
                }

                return order != 0 ? order : Request.Look.CompareTo(other.Request.Look);
            }
        }
    }
}
