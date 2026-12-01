using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Marks units whose health reached 0 as Dead: stops their body and intents and emits a UnitDiedEvent credited to
    /// whoever damaged them last. Removing the unit is up to the reward-group systems.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(ApplyDamageSystem))]
    public partial struct DeathSystem : ISystem
    {
        private EntityQuery _livingUnits;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _livingUnits = SystemAPI.QueryBuilder()
                .WithAll<PersistentId, Health, LastDamagedBy, LocalTransform, LocationId>()
                .WithAllRW<PhysicsVelocity>()
                .WithPresentRW<MoveIntent, ActionIntent>()
                .WithDisabledRW<Dead>()
                .Build();
            state.RequireForUpdate(_livingUnits);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();

            // Collected first: enabling Dead while iterating a query filtered on it would change what it matches.
            var units = _livingUnits.ToEntityArray(Allocator.Temp);
            var healths = _livingUnits.ToComponentDataArray<Health>(Allocator.Temp);
            var dying = new NativeList<Entity>(Allocator.Temp);
            for (int i = 0; i < units.Length; i++)
            {
                if (healths[i].Current <= 0)
                {
                    dying.Add(units[i]);
                }
            }

            units.Dispose();
            healths.Dispose();

            dying.Sort(new PersistentIdComparer(SystemAPI.GetComponentLookup<PersistentId>(true)));
            var commands = new EntityCommandBuffer(Allocator.Temp);
            for (int i = 0; i < dying.Length; i++)
            {
                var unit = dying[i];
                SystemAPI.SetComponentEnabled<Dead>(unit, true);
                SystemAPI.SetComponentEnabled<MoveIntent>(unit, false);
                SystemAPI.SetComponentEnabled<ActionIntent>(unit, false);
                SystemAPI.SetComponent(unit, new PhysicsVelocity());

                var died = commands.CreateEntity();
                commands.AddComponent(died, new UnitDiedEvent
                {
                    Victim = unit,
                    Killer = SystemAPI.GetComponent<LastDamagedBy>(unit).Source,
                    LocationIndex = state.EntityManager.GetSharedComponent<LocationId>(unit).Index,
                    Position = SystemAPI.GetComponent<LocalTransform>(unit).Position.xy,
                });
                commands.AddComponent<SimEvent>(died);
            }

            dying.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
