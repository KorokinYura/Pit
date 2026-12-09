using System;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Hires characters of known classes into the pool, with level 1 stats from the class, wearing its starting gear for
    /// free (see CharacterFactory.CreateNew), with a look rolled from its own seed (AppearanceOptions.RollFor), so a hire
    /// never draws from SimRandom; the first character of a new game is hired here too. The
    /// first character must be of a starter class; each hire pays EconomyRules.CalculateHireCost from the wallet.
    /// Requests are handled in class and name order, so who is hired when gold runs short never depends on entity indices
    /// (several requests in one tick are a batch; the UI sends one per click).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LocationBootstrapSystem))]
    public partial struct HireCharacterSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _characters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<HireCharacterRequest>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LevelingRules>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<PlayerWallet>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var leveling = SystemAPI.GetSingleton<LevelingRules>();
            var config = SystemAPI.GetSingleton<SimConfig>();
            var decisions = SystemAPI.GetSingleton<DecisionRules>();
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            ref var ids = ref SystemAPI.GetSingletonRW<PersistentIdAllocator>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var characters = new CharacterFactory(commands);

            // Characters are never destroyed, so the existing ones plus this update's hires are all ever hired.
            int hiredCount = _characters.CalculateEntityCount();
            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                int classIndex = content.Value.FindClass(request.ClassId);
                if (classIndex < 0)
                {
                    rejections.Reject("Unknown character class.");
                    continue;
                }

                ref var characterClass = ref content.Value.Classes[classIndex];
                if (hiredCount == 0 && !characterClass.IsStarter)
                {
                    rejections.Reject("Only a starter class can be the first character.");
                    continue;
                }

                int cost = economy.CalculateHireCost(hiredCount);
                if (wallet.Gold < cost)
                {
                    rejections.Reject("Not enough gold.");
                    continue;
                }

                wallet.Gold -= cost;
                var stats = leveling.CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, 1);
                ulong persistentId = ids.Allocate();
                var appearance = content.Value.Appearance.RollFor(persistentId, config.RandomSeed);
                characters.CreateNew(persistentId, request.Name, ref characterClass, stats, appearance, config, decisions);
                hiredCount++;
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content (guidelines 4.2).</summary>
        private NativeArray<HireCharacterRequest> OrderRequests()
        {
            var requests = _requests.ToComponentDataArray<HireCharacterRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new OrderedRequest { Request = requests[i] };
            }

            ordered.Sort();
            for (int i = 0; i < requests.Length; i++)
            {
                requests[i] = ordered[i].Request;
            }

            ordered.Dispose();
            return requests;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public HireCharacterRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = Request.ClassId.Value.CompareTo(other.Request.ClassId.Value);
                return order != 0 ? order : Request.Name.CompareTo(other.Request.Name);
            }
        }
    }
}
