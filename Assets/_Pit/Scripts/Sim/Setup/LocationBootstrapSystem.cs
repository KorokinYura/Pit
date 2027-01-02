using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Setup
{
    /// <summary>
    /// Creates every location from content once (<see cref="LocationFactory"/>), location i (in content definition order) at registry
    /// index i, then the registry, a new game's opened locations, the ObservedGroup singleton (hub view) and the PlayerWallet with
    /// the starting gold.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SimClockSystem))]
    public partial struct LocationBootstrapSystem : ISystem
    {
        private LocationArchetypes _archetypes;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<StartLocation>();
            state.RequireForUpdate<EconomyRules>();
            _archetypes = new LocationArchetypes(state.EntityManager);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (SystemAPI.HasSingleton<LocationRegistry>())
            {
                return;
            }

            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var factory = new LocationFactory(commands, colliders, content, _archetypes, SystemAPI.GetSingleton<SimConfig>());

            var registry = commands.CreateEntity();
            commands.AddComponent<LocationRegistry>(registry);
            commands.AddComponent<LastRunStart>(registry);
            var registryEntries = commands.AddBuffer<LocationEntry>(registry);

            ref var order = ref content.Value.LocationOrder;
            for (int index = 0; index < order.Length; index++)
            {
                registryEntries.Add(new LocationEntry { Location = factory.Create(order[index], index, out _) });
            }

            CreateOpenedLocations(ref commands, ref content.Value, SystemAPI.GetSingleton<StartLocation>().LocationId);

            var observed = commands.CreateEntity();
            commands.AddComponent(observed, new ObservedGroup { Group = Entity.Null });

            var wallet = commands.CreateEntity();
            commands.AddComponent(wallet, new PlayerWallet { Gold = SystemAPI.GetSingleton<EconomyRules>().StartingGold });

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>What a new game has open: the start location alone, or every location when the config names none.</summary>
        private void CreateOpenedLocations(ref EntityCommandBuffer commands, ref ContentBlob content, ContentId startLocation)
        {
            var entity = commands.CreateEntity();
            commands.AddComponent<OpenedLocations>(entity);
            var opened = commands.AddBuffer<OpenedLocation>(entity);
            if (!startLocation.IsNone)
            {
                opened.Add(new OpenedLocation { LocationId = startLocation });
                return;
            }

            for (int i = 0; i < content.Locations.Length; i++)
            {
                opened.Add(new OpenedLocation { LocationId = content.Locations[i].Id });
            }
        }
    }
}
