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
    /// how many at once and its respawn time. The entry, the <see cref="Npcs"/> and the <see cref="Passages"/> stay here. The hub also lists the villagers who walk in its village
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
        [Tooltip("The item of kind BossKey that lets a group in, one for every entry; it makes this a boss location, which every group has for itself. No other location names it. Empty: an ordinary location.")]
        public ItemAsset? KeyItem;
        [Tooltip("Who stands here for good, one per cell: ways go round it and shots pass. Not in the hub.")]
        public List<NpcPlace> Npcs = new List<NpcPlace>();
        [Tooltip("The ways to other locations. A group walks through one that leads to an open location. Not in the hub.")]
        public List<PassagePlace> Passages = new List<PassagePlace>();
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
            [Min(0)]
            [Tooltip("How many ticks after its death an enemy comes again. 0, never, in a boss location and only there.")]
            public int RespawnTicks = 100;
        }

        [Serializable]
        public sealed class NpcPlace
        {
            public NpcAsset? Npc;
            [Tooltip("The cell it stands in the middle of: walkable ground, not the entry's and in no spawn zone.")]
            public int2 Cell;
            [Tooltip("Which way it looks, on the ground: (-1, 0) is down and left on screen, (0, -1) down and right. Not zero.")]
            public float2 Faces = new float2(-1f, 0f);
        }

        [Serializable]
        public sealed class PassagePlace
        {
            [Tooltip("Where a character comes to go through: walkable ground that can be reached from the entry.")]
            public float2 Position;
            [Tooltip("The near corner of where its entrance is drawn: a click there is one on the passage. Cells of the ground, blocked ones and past the map's edge too.")]
            public float2 AreaMin;
            [Tooltip("How far that place goes from its near corner, in cells. Above 0 both ways.")]
            public float2 AreaSize = new float2(1f, 1f);
            [Tooltip("The location it leads to; the hub is the way home, a recall.")]
            public LocationAsset? Target;
            [Tooltip("The first living character that comes near opens the target. Never on a way to the hub.")]
            public bool IsFoundByWalking;
        }
    }
}
