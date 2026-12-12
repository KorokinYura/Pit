#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// A test tool, only in the editor and development builds: adds a positive amount to the wallet, the sum clamped to
    /// long.MaxValue; a non-positive amount is rejected. A sum doesn't depend on order, so the requests need none. It runs
    /// right after the item gives, before the later spends of the tick (the manual, item, shop and skill commands); hiring
    /// spends earlier.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(GiveItemSystem))]
    [UpdateBefore(typeof(ManualCommandSystem))]
    public partial struct GiveGoldSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<GiveGoldRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<PlayerWallet>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var requests = _requests.ToComponentDataArray<GiveGoldRequest>(Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                int amount = requests[i].Amount;
                if (amount < 1)
                {
                    rejections.Reject("Invalid gold amount.");
                    continue;
                }

                wallet.Gold = wallet.Gold > long.MaxValue - amount ? long.MaxValue : wallet.Gold + amount;
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
#endif
