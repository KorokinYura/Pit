using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Everybody drawn on its feet in this frame, the watched location's living units and NPCs and the village's walkers, gathered once for
    /// all that happens under feet: the tall grass gives way (<see cref="GrassPressers"/>) and the shallows splash
    /// (<see cref="WaterSteps"/>). Reads the views only.
    /// </summary>
    public sealed class Standers
    {
        private readonly UnitViews _units;
        private readonly NpcViews _npcs;
        private readonly HubWalkers _walkers;
        private readonly PresentationConfig _config;
        private readonly List<Stander> _all = new List<Stander>();
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.Standers.Sync");
        // Half of a standing body's width, whether it is a tall one and how far its soles reach under its feet's point, read once for each look.
        private readonly Dictionary<BodyLook, (float HalfWidth, bool IsTall, float Soles)> _bodies = new Dictionary<BodyLook, (float, bool, float)>();

        public Standers(UnitViews units, NpcViews npcs, HubWalkers walkers, PresentationConfig config)
        {
            _units = units;
            _npcs = npcs;
            _walkers = walkers;
            _config = config;
        }

        /// <summary>As of the last <see cref="Sync"/>. Walk it by index: a foreach over a read-only list allocates.</summary>
        internal IReadOnlyList<Stander> All => _all;

        /// <summary>Call every frame when the units and the walkers are drawn in their places. Allocates nothing once warm.</summary>
        public void Sync()
        {
            using var marker = _syncMarker.Auto();
            _all.Clear();
            var units = _units.Visible;
            for (int i = 0; i < units.Count; i++)
            {
                if (_units.TryGetView(units[i].Entity, out var view))
                {
                    Add(new StampKey(StampSource.Unit, units[i].Entity), view);
                }
            }

            var npcs = _npcs.Visible;
            for (int i = 0; i < npcs.Count; i++)
            {
                Add(new StampKey(StampSource.Npc, npcs[i].Entity), npcs[i].View);
            }

            if (_walkers.IsShown)
            {
                var walkers = _walkers.Walkers;
                for (int i = 0; i < walkers.Count; i++)
                {
                    Add(KeyOf(walkers[i]), walkers[i].View);
                }
            }
        }

        /// <summary>A villager is known by its place in the hub's list, a character by its entity: the numbers of the two may be the same.</summary>
        internal StampKey KeyOf(Walker walker)
        {
            return walker.IsVillager ? new StampKey(StampSource.Villager, walker.Index) : new StampKey(StampSource.Walker, walker.Character);
        }

        /// <summary>
        /// Half the width a body of this look stands on, whether it is a tall one, a human rather than a beast
        /// (<see cref="PresentationConfig.GrassTallUnit"/>), and how far its soles reach under its feet's point as it stands and walks:
        /// a sheet whose pivot is between the feet has the nearer foot under it.
        /// </summary>
        internal (float HalfWidth, bool IsTall, float Soles) BodyOf(BodyLook look)
        {
            if (!_bodies.TryGetValue(look, out var body))
            {
                body = (look.ShadowWidth * 0.5f, look.MeasuredFrame.yMax >= _config.GrassTallUnit, Mathf.Max(SolesOf(look.Idle), SolesOf(look.Walk)));
                _bodies.Add(look, body);
            }

            return body;
        }

        private float SolesOf(SpriteClip clip)
        {
            float soles = 0f;
            foreach (var sprite in clip.Frames)
            {
                soles = Mathf.Max(soles, -sprite.bounds.min.y);
            }

            return soles;
        }

        private void Add(StampKey key, UnitView view)
        {
            if (view.Look != null)
            {
                _all.Add(new Stander(key, view));
            }
        }
    }
}
