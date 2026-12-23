using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// Which way a hit drives what it does to the one it lands on, its recoil and its blood: a projectile's the way it flew,
    /// or for whom a burst hits beside its target the way from the burst's middle (HitEvent.ShotWay), wherever its shooter is
    /// by now; a blow's away from where its attacker is drawn.
    /// </summary>
    public sealed class HitWays
    {
        private readonly UnitViews _units;
        private readonly IsoProjection _projection;

        public HitWays(UnitViews units, IsoProjection projection)
        {
            _units = units;
            _projection = projection;
        }

        /// <summary>The way on the screen, a unit vector; zero when a blow's attacker isn't drawn or stands at the same spot, and for a shot that has no way.</summary>
        /// <param name="feet">Where the one who is hit is drawn, in the view root's space.</param>
        public Vector2 Of(in HitEvent hit, Vector3 feet)
        {
            if (hit.IsShot)
            {
                return _projection.Axes().ToView(hit.ShotWay).normalized;
            }

            return _units.TryGetDrawn(hit.Source, out var attacker) ? ((Vector2)(feet - attacker.Position)).normalized : Vector2.zero;
        }
    }
}
