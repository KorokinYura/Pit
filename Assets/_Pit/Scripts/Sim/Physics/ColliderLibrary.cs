using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Sim.Physics
{
    /// <summary>Singleton tag of the entity that owns every runtime collider (in its ColliderLibraryEntry buffer).</summary>
    public struct ColliderLibrary : IComponentData
    {
    }

    public struct ColliderLibraryEntry : IBufferElementData
    {
        /// <summary>
        /// Cache key of a unit sphere (its radius, its team and whether it collides with units);
        /// <see cref="ColliderLibraryEditor.WallKey"/> for a wall box.
        /// </summary>
        public int Key;
        /// <summary>A wall box's size on the ground plane, part of its cache key with <see cref="ColliderLibraryEditor.WallKey"/>; zero for a unit sphere.</summary>
        public float2 WallSize;
        /// <summary>A wall box's layer (CollisionLayers.Wall or Low), the rest of its cache key; zero for a unit sphere.</summary>
        public uint WallLayer;
        public BlobAssetReference<Collider> Collider;
    }

    /// <summary>
    /// Creates runtime colliders and stores them in the library so ColliderLibrarySystem can dispose them, each once.
    /// Unit spheres are shared per radius, team and what they collide with, wall boxes per size and layer.
    /// </summary>
    public struct ColliderLibraryEditor
    {
        /// <summary>The key of every wall box entry; a sphere's key is never negative.</summary>
        public const int WallKey = -1;

        private DynamicBuffer<ColliderLibraryEntry> _entries;

        public ColliderLibraryEditor(DynamicBuffer<ColliderLibraryEntry> entries)
        {
            _entries = entries;
        }

        /// <param name="passesUnits">The sphere of a unit on its charge, or of a Dummy, that other units pass through; walls and what is low stop it.</param>
        public BlobAssetReference<Collider> GetUnitSphere(float radius, TeamKind team, bool passesUnits = false)
        {
            // Radius in millimeters, times 10, plus one digit: the team's code, 2 more for a sphere that no unit stops.
            int key = (int)math.round(radius * 1000f) * 10 + (int)team / 10 + (passesUnits ? 2 : 0);
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Key == key)
                {
                    return _entries[i].Collider;
                }
            }

            var geometry = new SphereGeometry { Center = float3.zero, Radius = radius };
            var collider = SphereCollider.Create(geometry, default(CollisionLayers).ForUnit(team, passesUnits), Frictionless());
            _entries.Add(new ColliderLibraryEntry { Key = key, Collider = collider });
            return collider;
        }

        /// <summary>
        /// A static wall box centered on its entity, <paramref name="size"/> on the ground plane and 1 unit tall on z; walls of
        /// one size and layer share it (a big map has many wall runs but few run lengths).
        /// </summary>
        /// <param name="layer">CollisionLayers.Wall, or Low for a box that stops units but no shot.</param>
        public BlobAssetReference<Collider> GetWallBox(float2 size, uint layer)
        {
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Key == WallKey && _entries[i].WallLayer == layer && math.all(_entries[i].WallSize == size))
                {
                    return _entries[i].Collider;
                }
            }

            var geometry = new BoxGeometry
            {
                Center = float3.zero,
                Orientation = quaternion.identity,
                Size = new float3(size, 1f),
                BevelRadius = 0f,
            };
            var collider = BoxCollider.Create(geometry, default(CollisionLayers).ForStatic(layer), Frictionless());
            _entries.Add(new ColliderLibraryEntry { Key = WallKey, WallSize = size, WallLayer = layer, Collider = collider });
            return collider;
        }

        /// <summary>Bodies slide along walls and past each other instead of sticking where they touch.</summary>
        private Material Frictionless()
        {
            var material = Material.Default;
            material.Friction = 0f;
            material.FrictionCombinePolicy = Material.CombinePolicy.Minimum;
            return material;
        }
    }
}
