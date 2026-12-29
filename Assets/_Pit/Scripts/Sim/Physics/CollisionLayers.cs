using Unity.Physics;

namespace Pit.Sim.Physics
{
    /// <summary>
    /// Collision layers and filters. Walls and low obstacles collide with units; units collide with both and with all units, but for
    /// one on its charge and a Dummy, which pass through units.
    /// <c>default(CollisionLayers)</c> is enough to build filters.
    /// </summary>
    public struct CollisionLayers
    {
        public const uint Wall = 1u << 0;
        public const uint Player = 1u << 1;
        public const uint Enemy = 1u << 2;
        /// <summary>Cells that something low blocks, deep water or a fence: it stops feet, and shots fly over it.</summary>
        public const uint Low = 1u << 3;

        /// <summary>
        /// The layers no unit's body passes, on its charge either: what a unit collides with besides units, what a path's segments
        /// (PathSmoother) and a charge's way (ShotLine.IsWayClear) keep clear of. What stops a shot is <see cref="Wall"/> alone.
        /// </summary>
        public const uint StopsBodies = Wall | Low;

        private const uint Units = Player | Enemy;

        /// <summary>A static body on one of the layers of <see cref="StopsBodies"/>.</summary>
        public CollisionFilter ForStatic(uint layer)
        {
            return new CollisionFilter { BelongsTo = layer, CollidesWith = Units };
        }

        /// <param name="passesUnits">The body passes through units, and only the layers of <see cref="StopsBodies"/> stop it; queries for its team still find it.</param>
        public CollisionFilter ForUnit(TeamKind team, bool passesUnits)
        {
            var layer = team == TeamKind.Players ? Player : Enemy;
            return new CollisionFilter { BelongsTo = layer, CollidesWith = passesUnits ? StopsBodies : StopsBodies | Units };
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
