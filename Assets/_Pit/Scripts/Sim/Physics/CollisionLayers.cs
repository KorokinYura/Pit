using Unity.Physics;

namespace Pit.Sim.Physics
{
    /// <summary>
    /// Collision layers and filters. Walls and deep water collide with units; units collide with both and with all
    /// units. A query says what it asks about: what stops feet is <see cref="Blockers"/>, what stops a shot <see cref="Wall"/> alone.
    /// <c>default(CollisionLayers)</c> is enough to build filters.
    /// </summary>
    public struct CollisionLayers
    {
        public const uint Wall = 1u << 0;
        public const uint Player = 1u << 1;
        public const uint Enemy = 1u << 2;
        /// <summary>Cells that only deep water blocks.</summary>
        public const uint Water = 1u << 3;

        /// <summary>Everything a unit's body can't pass.</summary>
        public const uint Blockers = Wall | Water;

        private const uint Units = Player | Enemy;

        /// <summary>A static body of one of the <see cref="Blockers"/>' layers: it stops units.</summary>
        public CollisionFilter ForStatic(uint layer)
        {
            return new CollisionFilter { BelongsTo = layer, CollidesWith = Units };
        }

        public CollisionFilter ForUnit(TeamKind team)
        {
            var layer = team == TeamKind.Players ? Player : Enemy;
            return new CollisionFilter { BelongsTo = layer, CollidesWith = Blockers | Units };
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
