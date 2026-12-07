using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// A unit that died loses its claim on the effects it applied: every active effect whose source died this tick gets
    /// no source, so its damage over time credits nobody, even after the source's group is wiped or recalled or the source
    /// rejoins. Runs after this tick's kill credit, which UnitDiedEvent.Killer already fixed (DeathSystem copies
    /// LastDamagedBy.Source into it in SimResolveGroup), so a source dying in the same tick as its effect's kill still gets
    /// that kill; the slot after the reward systems (KillRewardSystem, QuestProgressSystem) only keeps the chain readable.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(KillRewardSystem))]
    [UpdateAfter(typeof(QuestProgressSystem))]
    public partial struct ForgetDeadSourcesSystem : ISystem
    {
        private EntityQuery _deaths;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deaths = SystemAPI.QueryBuilder().WithAll<UnitDiedEvent>().Build();
            state.RequireForUpdate(_deaths);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; earlier jobs of the tick may still use the effect buffers.
            state.CompleteDependency();
            var deaths = _deaths.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            var victims = new NativeHashSet<Entity>(deaths.Length, Allocator.Temp);
            for (int i = 0; i < deaths.Length; i++)
            {
                victims.Add(deaths[i].Victim);
            }

            deaths.Dispose();
            foreach (var effects in SystemAPI.Query<DynamicBuffer<ActiveEffect>>())
            {
                Forget(effects, victims);
            }

            victims.Dispose();
        }

        private void Forget(DynamicBuffer<ActiveEffect> effects, NativeHashSet<Entity> victims)
        {
            for (int i = 0; i < effects.Length; i++)
            {
                var effect = effects[i];
                if (victims.Contains(effect.Source))
                {
                    effect.Source = Entity.Null;
                    effects[i] = effect;
                }
            }
        }
    }
}
