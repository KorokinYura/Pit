using System;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Hires characters into the pool when HireRule allows it (a name, a known class, a starter class for the first
    /// character, a valid chosen look, the gold), asked with the count and the wallet the requests before it left, so a
    /// refusal says RosterRefusals' words and pays nothing. A hire starts under manual control, gets level 1 stats from the
    /// class, wears its starting gear for free (see CharacterFactory.CreateNew), keeps its name without the spaces around
    /// it, and takes its chosen look, or without one a look rolled from its own seed (AppearanceOptions.RollFor), so a hire
    /// never draws from SimRandom. A new game's first character comes from StartGameSystem. Each hire pays from the
    /// wallet (EconomyRules.PayHire). Requests are handled in class, name and look order (Appearance.CompareTo), rolled before chosen,
    /// so who is hired when gold runs short never depends on entity indices (several requests in one tick are a batch;
    /// the UI sends one per click).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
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
            state.RequireForUpdate<StatRules>();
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
            var characters = new CharacterFactory(commands, content, SystemAPI.GetSingleton<StatRules>());
            var rule = new HireRule();
            var names = new CharacterNames();

            // Characters are never destroyed, so the existing ones plus this update's hires are all ever hired.
            int hiredCount = _characters.CalculateEntityCount();
            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                var answer = rule.Check(request.Name, request.ClassId, request.IsLookChosen, request.Look, ref content.Value, economy, hiredCount, wallet, out int classIndex);
                if (answer != HireCheck.Allowed)
                {
                    rejections.Reject(rule.ReasonOf(answer));
                    continue;
                }

                ref var characterClass = ref content.Value.Classes[classIndex];
                economy.PayHire(ref wallet, hiredCount);
                var stats = leveling.CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, 1);
                ulong persistentId = ids.Allocate();
                var appearance = request.IsLookChosen ? request.Look : content.Value.Appearance.RollFor(persistentId, config.RandomSeed);
                var character = characters.CreateNew(persistentId, names.Trim(request.Name), ref characterClass, stats, appearance, config, decisions);
                commands.SetComponent(character, new Control { Mode = ControlMode.Manual });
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
                if (order == 0)
                {
                    order = Request.Name.CompareTo(other.Request.Name);
                }

                if (order == 0)
                {
                    order = Request.Look.CompareTo(other.Request.Look);
                }

                // Rolled (false) before chosen.
                return order != 0 ? order : (Request.IsLookChosen ? 1 : 0).CompareTo(other.Request.IsLookChosen ? 1 : 0);
            }
        }
    }
}
