using System;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The presentation classes up to the unit views for a test world and rig, in the loop's order: <see cref="Observe"/>
    /// (watched location, map, clock), then <see cref="Sync"/> (unit views, with the bodies). Later classes of the loop are
    /// built on its parts by the test that needs them. <see cref="Dispose"/> releases the unit views and the bodies, then
    /// the map (its blend's runtime tiles with it), as the container does; dispose it before the rig and the world.
    /// </summary>
    public sealed class PresentationFrame : IDisposable
    {
        public PresentationFrame(SimTestWorld sim, PresentationRig rig)
        {
            Watched = new WatchedLocation(sim.World);
            Map = new MapView(sim.World, Watched, rig.Scene, rig.Assets, rig.Destroyer, new GroundBlend(rig.Destroyer), Props);
            Clock = new TickClock(sim.World);
            Projection = new IsoProjection(rig.Scene);
            Details = new FieldDetails(Controls, new FakeScreen(FullScreenMode.FullScreenWindow), rig.Config);
            Units = rig.CreateUnitViews(sim, Watched, Clock, Projection, out var bodies, settings: Settings, details: Details);
            Bodies = bodies;
        }

        public WatchedLocation Watched { get; }

        /// <summary>The drawn map's props, built by <see cref="Map"/>.</summary>
        public PropIndex Props { get; } = new PropIndex();

        public MapView Map { get; }

        public TickClock Clock { get; }

        public IsoProjection Projection { get; }

        /// <summary>The settings the unit views read: a new player's, until a test changes one.</summary>
        public GameSettings Settings { get; } = TestSettings.Make();

        /// <summary>What <see cref="Details"/> reads the keyboard through; a test that presses Alt starts and disposes it.</summary>
        public Controls Controls { get; } = new Controls();

        /// <summary>Whether every unit has a bar; synced by the test that needs it.</summary>
        public FieldDetails Details { get; }

        /// <summary>The fallen characters' bodies, synced by <see cref="Units"/>.</summary>
        public Bodies Bodies { get; }

        public UnitViews Units { get; }

        /// <summary>Everything before the unit views: watched location, map and clock.</summary>
        public void Observe(float now)
        {
            Watched.Refresh();
            Map.Sync();
            Clock.Observe(now);
        }

        /// <summary>Reads the drawn map's props again, as MapView does after drawing: for a test that repainted the drawn Walls.</summary>
        public void IndexProps(PresentationRig rig)
        {
            var walls = Map.Instance!.Walls;
            Props.Build(walls, rig.Scene.ViewRoot.worldToLocalMatrix * walls.transform.localToWorldMatrix);
        }

        public void Sync(float now)
        {
            Units.Sync(now);
        }

        public void Dispose()
        {
            Units.Dispose();
            Bodies.Dispose();
            Map.Dispose();
        }
    }
}
