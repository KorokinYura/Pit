using UnityEngine;

namespace Pit.Presentation.Village
{
    /// <summary>
    /// How the hub's walkers walk (presentation only, never the simulation): their own random's seed, their speed, how
    /// long they stand at a walk spot, and how far apart two walk spots may be and still be linked.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Village Config")]
    public sealed class VillageConfig : ScriptableObject
    {
        [Tooltip("Seed of the walkers' own random (Unity.Mathematics.Random, never the simulation's SimRandom); not 0.")]
        [Min(1)]
        public uint Seed = 1;
        [Tooltip("How fast a walker walks between two spots, in cells per second (scaled time).")]
        [Min(0.01f)]
        public float WalkSpeed = 1f;
        [Tooltip("The shortest time a walker stands at a spot before it walks on (seconds of scaled time).")]
        [Min(0f)]
        public float IdleSecondsMin = 2f;
        [Tooltip("The longest time a walker stands at a spot; at least IdleSecondsMin.")]
        [Min(0f)]
        public float IdleSecondsMax = 8f;
        [Tooltip("Two walk spots are linked when their centers are at most this many cells apart and the straight line between them crosses only walkable cells.")]
        [Min(1f)]
        public float LinkCells = 8f;
    }
}
