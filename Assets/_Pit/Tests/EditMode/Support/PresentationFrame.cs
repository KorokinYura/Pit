using System;
using Pit.Presentation.Map;
using Pit.Presentation.Units;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The presentation classes up to the unit views for a test world and rig, in the loop's order: <see cref="Observe"/>
    /// (watched location, map, clock), then <see cref="Sync"/> (unit views). Later classes of the loop are built on its
    /// parts by the test that needs them. <see cref="Dispose"/> releases the unit views, then the map (its blend's runtime
    /// tiles with it), as the container does; dispose it before the rig and the world.
    /// </summary>
    public sealed class PresentationFrame : IDisposable
    {
        public PresentationFrame(SimTestWorld sim, PresentationRig rig)
        {
            Watched = new WatchedLocation(sim.World);
            Map = new MapView(sim.World, Watched, rig.Scene, rig.Assets, rig.Destroyer, new GroundBlend(rig.Destroyer));
            Clock = new TickClock(sim.World);
            Projection = new IsoProjection(rig.Scene);
            Units = new UnitViews(sim.World, Watched, Projection, Clock, new UnitViewFactory(rig.Scene, rig.Config), rig.Looks, rig.Layers, rig.Animator, new Corpses(sim.World, Watched, Projection, Clock, rig.Animator, rig.Layers, rig.Config), rig.Config, rig.Destroyer);
        }

        public WatchedLocation Watched { get; }

        public MapView Map { get; }

        public TickClock Clock { get; }

        public IsoProjection Projection { get; }

        public UnitViews Units { get; }

        /// <summary>Everything before the unit views: watched location, map and clock.</summary>
        public void Observe(float now)
        {
            Watched.Refresh();
            Map.Sync();
            Clock.Observe(now);
        }

        public void Sync(float now)
        {
            Units.Sync(now);
        }

        public void Dispose()
        {
            Units.Dispose();
            Map.Dispose();
        }
    }
}
