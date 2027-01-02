using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>One shipped location for the tests of its layout: its asset, and it and the rest of the content as the bake makes them. Dispose frees the blob.</summary>
    public sealed class ShippedLocation : IDisposable
    {
        private readonly string _key;
        private BlobAssetReference<ContentBlob> _blob;

        public ShippedLocation(string key)
        {
            _key = key;
            using var subscene = new SimulationSubscene();
            Rules = subscene.Find<SimConfigAuthoring>().CreateDecisionRules();
            var assets = subscene.Catalog.Assets;
            Asset = assets.OfType<LocationAsset>().Single(location => location.name == key);
            _blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
        }

        public LocationAsset Asset { get; }

        public DecisionRules Rules { get; }

        public ref ContentBlob Content => ref _blob.Value;

        public ref LocationBlob Baked => ref _blob.Value.Locations[_blob.Value.FindLocation(new ContentId(_key))];

        /// <summary>The region of the walkable cells the entry is in: whatever can be walked to lies in it.</summary>
        public int EntryRegion => RegionOf((int2)math.floor(Baked.EntryPosition));

        public int RegionOf(int2 cell) => Baked.Regions[IndexOf(cell)];

        /// <summary>Where a cell stands in the baked location's arrays.</summary>
        public int IndexOf(int2 cell) => cell.y * Baked.Size.x + cell.x;

        /// <summary>The zones by the way as the crow flies from the entry to their nearest cell.</summary>
        public List<Zone> ZonesByDistance()
        {
            ref var location = ref Baked;
            var zones = new List<Zone>();
            for (int i = 0; i < location.SpawnZones.Length; i++)
            {
                ref var zone = ref location.SpawnZones[i];
                ref var enemy = ref Content.Enemies[Content.FindEnemy(zone.EnemyId)];
                zones.Add(new Zone(enemy.Key.ToString(), zone.Count, zone.RespawnTicks, zone.Cells.ToArray()));
            }

            var entry = location.EntryPosition;
            return zones.OrderBy(zone => zone.Cells.Min(cell => math.distance((float2)cell + 0.5f, entry))).ToList();
        }

        /// <summary>How many of an enemy each of its zones keeps, in the order of <see cref="ZonesByDistance"/>.</summary>
        public int[] CountsOf(string enemy) => ZonesByDistance().Where(zone => zone.Enemy == enemy).Select(zone => zone.Count).ToArray();

        /// <summary>The group of the character with this name.</summary>
        public Entity GroupOf(SimTestWorld sim, string character) => sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter(character)).Group;

        public void Dispose()
        {
            if (_blob.IsCreated)
            {
                _blob.Dispose();
            }
        }

        /// <summary>A spawn zone as baked.</summary>
        public sealed class Zone
        {
            public Zone(string enemy, int count, int respawnTicks, int2[] cells)
            {
                Enemy = enemy;
                Count = count;
                RespawnTicks = respawnTicks;
                Cells = cells;
            }

            public string Enemy { get; }

            public int Count { get; }

            public int RespawnTicks { get; }

            public IReadOnlyList<int2> Cells { get; }
        }
    }
}
