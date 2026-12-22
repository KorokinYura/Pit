using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A location definition; its key is the asset name. Positions are local to the location, one unit per tile. Its
    /// walkable cells and the cells of its spawn zones come only from its painted <see cref="Map"/> prefab; each
    /// <see cref="SpawnZone"/> here names its zone tile (painted on the map's Zones tilemap) with the enemy it holds,
    /// how many at once and its respawn time. The entry stays here. The hub also lists the villagers who walk in its village
    /// and its shop, and every location how it ends past its map (<see cref="Edges"/>); all of it presentation only.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Location")]
    public sealed class LocationAsset : ScriptableObject
    {
        [Tooltip("What the interface calls it; read by presentation only.")]
        public string DisplayName = "";
        public LocationMap? Map;
        public List<SpawnZone> SpawnZones = new List<SpawnZone>();
        public float2 EntryPosition = new float2(1.5f, 1.5f);
        public bool IsHub;
        [Tooltip("The hub only: the villagers who walk in its village, one walker per entry (a villager listed twice walks twice). Read by presentation only; the converter refuses villagers on any other location.")]
        public List<VillagerAsset> Villagers = new List<VillagerAsset>();
        [Tooltip("The hub only: the shop its shop building opens. Read by presentation only; the simulation takes any shop id.")]
        public ShopAsset? Shop;
        [Tooltip("What lies past the map: an edge per side, the corners' rounding and the roads that leave. Read by presentation only.")]
        public LocationEdges Edges = new LocationEdges();

        [Serializable]
        public sealed class SpawnZone
        {
            public MapTile? Tile;
            public EnemyAsset? Enemy;
            [Min(1)]
            public int Count = 1;
            [Min(1)]
            public int RespawnTicks = 100;
        }
    }
}
