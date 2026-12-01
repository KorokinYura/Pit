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
        /// <summary>Cache key for shared colliders; <see cref="ColliderLibraryEditor.UncachedKey"/> for one-off ones.</summary>
        public int Key;
        public BlobAssetReference<Collider> Collider;
    }

    /// <summary>
    /// Creates runtime colliders and stores them in the library so ColliderLibrarySystem can dispose them.
    /// Unit spheres are shared per radius and team.
    /// </summary>
    public struct ColliderLibraryEditor
    {
        public const int UncachedKey = -1;

        private DynamicBuffer<ColliderLibraryEntry> _entries;

        public ColliderLibraryEditor(DynamicBuffer<ColliderLibraryEntry> entries)
        {
            _entries = entries;
        }

        public BlobAssetReference<Collider> GetUnitSphere(float radius, TeamKind team)
        {
            // Radius in millimeters, times 10, plus a one-digit team code.
            int key = (int)math.round(radius * 1000f) * 10 + (int)team / 10;
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Key == key)
                {
                    return _entries[i].Collider;
                }
            }

            var geometry = new SphereGeometry { Center = float3.zero, Radius = radius };
            var collider = SphereCollider.Create(geometry, default(CollisionLayers).ForUnit(team), Frictionless());
            _entries.Add(new ColliderLibraryEntry { Key = key, Collider = collider });
            return collider;
        }

        /// <summary>A static wall box centered on its entity, <paramref name="size"/> on the ground plane and 1 unit tall on z.</summary>
        public BlobAssetReference<Collider> CreateWallBox(float2 size)
        {
            var geometry = new BoxGeometry
            {
                Center = float3.zero,
                Orientation = quaternion.identity,
                Size = new float3(size, 1f),
                BevelRadius = 0f,
            };
            var collider = BoxCollider.Create(geometry, default(CollisionLayers).ForWall(), Frictionless());
            _entries.Add(new ColliderLibraryEntry { Key = UncachedKey, Collider = collider });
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
