using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>
    /// A location definition; its key is the asset name. Positions are local to the location, one unit per tile.
    /// The map fields are filled by hand for now; a Tilemap import fills them later.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Location")]
    public sealed class LocationAsset : ScriptableObject
    {
        public int2 Size = new int2(10, 10);
        public List<int2> BlockedCells = new List<int2>();
        public List<SpawnPoint> SpawnPoints = new List<SpawnPoint>();
        public float2 EntryPosition = new float2(1.5f, 1.5f);
        public bool IsHub;

        [Serializable]
        public sealed class SpawnPoint
        {
            public float2 Position;
            public EnemyAsset? Enemy;
            [Min(1)]
            public int RespawnTicks = 100;
        }
    }
}
