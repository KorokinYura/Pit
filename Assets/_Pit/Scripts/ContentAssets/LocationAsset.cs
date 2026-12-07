using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A location definition; its key is the asset name. Positions are local to the location, one unit per tile. Its
    /// walkable cells come only from its painted <see cref="Map"/> prefab; spawn points and the entry stay here.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Location")]
    public sealed class LocationAsset : ScriptableObject
    {
        public LocationMap? Map;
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
