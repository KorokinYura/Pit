using Unity.Physics;

namespace Pit.Sim.Physics
{
    /// <summary>
    /// Collision layers and filters. Walls collide with units; units collide with walls and with all units.
    /// <c>default(CollisionLayers)</c> is enough to build filters.
    /// </summary>
    public struct CollisionLayers
    {
        public const uint Wall = 1u << 0;
        public const uint Player = 1u << 1;
        public const uint Enemy = 1u << 2;

        private const uint Units = Player | Enemy;

        public CollisionFilter ForWall()
        {
            return new CollisionFilter { BelongsTo = Wall, CollidesWith = Units };
        }

        public CollisionFilter ForUnit(TeamKind team)
        {
            var layer = team == TeamKind.Players ? Player : Enemy;
            return new CollisionFilter { BelongsTo = layer, CollidesWith = Wall | Units };
        }

        /// <summary>The layer of the units a team fights.</summary>
        public uint OpponentsOf(TeamKind team)
        {
            return team == TeamKind.Players ? Enemy : Player;
        }

        /// <summary>A filter for spatial queries that hit only the given layers.</summary>
        public CollisionFilter ForQuery(uint layers)
        {
            return new CollisionFilter { BelongsTo = ~0u, CollidesWith = layers };
        }
    }
}
