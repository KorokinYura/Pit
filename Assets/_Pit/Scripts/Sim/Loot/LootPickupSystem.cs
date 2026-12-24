using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Loot
{
    /// <summary>
    /// Living characters that are not stunned pick up ground items whose position is within PickupRadius of their body's edge, as much as
    /// their inventory takes; the rest stays on the ground with the same despawn tick. Per location in registry order,
    /// characters and items by PersistentId, so who gets what is deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup), OrderLast = true)]
    public partial struct LootPickupSystem : ISystem
    {
        private EntityQuery _characters;
        private EntityQuery _items;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _characters = SystemAPI.QueryBuilder()
                .WithAll<Character, PersistentId, LocalTransform, BodyRadius, LocationId>()
                .WithAllRW<InventorySlot>()
                .WithDisabled<Dead, Stunned>()
                .Build();
            _items = SystemAPI.QueryBuilder().WithAll<GroundItem, PersistentId, LocalTransform, LocationId>().Build();
            state.RequireForUpdate(_characters);
            state.RequireForUpdate(_items);
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LocationRegistry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            float pickupRadius = SystemAPI.GetSingleton<SimConfig>().PickupRadius;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var comparer = new PersistentIdComparer(SystemAPI.GetComponentLookup<PersistentId>(true));
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var groundItems = SystemAPI.GetComponentLookup<GroundItem>();
            // A bag is taken read-write only for an item in range that it has room for, so a character standing far from
            // loot, or by loot its full bag can't take, doesn't move its change version every tick (requests.md).
            var seenInventories = SystemAPI.GetBufferLookup<InventorySlot>(true);
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            var commands = new EntityCommandBuffer(Allocator.Temp);

            for (int index = 0; index < registry.Count; index++)
            {
                var filter = new LocationId { Index = locations[registry.GetLocation(index)].Index };
                _characters.SetSharedComponentFilter(filter);
                _items.SetSharedComponentFilter(filter);
                if (_characters.IsEmpty || _items.IsEmpty)
                {
                    continue;
                }

                var characters = _characters.ToEntityArray(Allocator.Temp);
                var items = _items.ToEntityArray(Allocator.Temp);
                characters.Sort(comparer);
                items.Sort(comparer);
                for (int c = 0; c < characters.Length; c++)
                {
                    var character = characters[c];
                    var body = new UnitBody(transforms[character].Position.xy, radii[character].Value);
                    var seen = new InventoryEditor(seenInventories[character], content);
                    for (int i = 0; i < items.Length; i++)
                    {
                        var item = groundItems[items[i]];
                        if (item.Count == 0 || body.EdgeDistanceTo(transforms[items[i]].Position.xy) > pickupRadius || !seen.CanAcceptAny(item.ItemId))
                        {
                            continue;
                        }

                        item.Count -= new InventoryEditor(inventories[character], content).TryAdd(item.ItemId, item.Count);
                        groundItems[items[i]] = item;
                        if (item.Count == 0)
                        {
                            commands.DestroyEntity(items[i]);
                        }
                    }
                }

                characters.Dispose();
                items.Dispose();
            }

            _characters.ResetFilter();
            _items.ResetFilter();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
