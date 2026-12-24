using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Loot;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Who presses the tall grass: every drawn unit and walker of the village at its feet, and loot, bodies and corpses
    /// along their whole picture. Whoever is drawn lower than <see cref="PresentationConfig.GrassTallUnit"/>, and all that
    /// lies, presses it flat and also as far toward the viewer as the blades there are high, or they would cover it; the grass
    /// covers the others' legs. Loot, which is drawn below all grass, does the same, and over its icon no blade is drawn. Reads the views only.
    /// </summary>
    public sealed class GrassPressers
    {
        private readonly UnitViews _units;
        private readonly Bodies _bodies;
        private readonly LootViews _loot;
        private readonly HubWalkers _walkers;
        private readonly SpriteFigures _figures;
        private readonly PresentationConfig _config;
        // Half of a standing body's width and whether it is a tall one, read once for each look.
        private readonly Dictionary<BodyLook, (float HalfWidth, bool IsTall)> _looks = new Dictionary<BodyLook, (float, bool)>();

        public GrassPressers(UnitViews units, Bodies bodies, LootViews loot, HubWalkers walkers, SpriteFigures figures, PresentationConfig config)
        {
            _units = units;
            _bodies = bodies;
            _loot = loot;
            _walkers = walkers;
            _figures = figures;
            _config = config;
        }

        /// <summary>Adds a stamp for each whose foot is in the window. Call when all of them are drawn where they are in this frame.</summary>
        internal void Gather(PressWindow window, NativeList<PressStamp> stamps)
        {
            // By index: a foreach over a read-only list allocates.
            var units = _units.Visible;
            for (int i = 0; i < units.Count; i++)
            {
                if (_units.TryGetView(units[i].Entity, out var view))
                {
                    AddStanding(new StampKey(StampSource.Unit, units[i].Entity), view);
                }
            }

            var corpses = _units.Corpses;
            for (int i = 0; i < corpses.Count; i++)
            {
                // Not the fallen unit's key: the grass goes down to where a corpse has it while the body falls.
                AddLying(new StampKey(StampSource.Corpse, corpses[i].Root.GetEntityId().GetHashCode()), corpses[i]);
            }

            foreach (var pair in _bodies)
            {
                AddLying(new StampKey(StampSource.Body, pair.Key), pair.Value);
            }

            foreach (var pair in _loot)
            {
                Add(Under(new StampKey(StampSource.Loot, pair.Key), pair.Value.IconRect));
            }

            if (_walkers.IsShown)
            {
                var walkers = _walkers.Walkers;
                for (int i = 0; i < walkers.Count; i++)
                {
                    AddStanding(new StampKey(StampSource.Walker, walkers[i].Index), walkers[i].View);
                }
            }

            void AddStanding(StampKey key, UnitView view)
            {
                if (view.Look != null)
                {
                    Add(Standing(key, view.Look, ((float3)view.Position).xy));
                }
            }

            void AddLying(StampKey key, UnitView view)
            {
                var figure = _figures.BoundsOf(view.Body.sprite);
                // Mirrored when it faces left.
                float middle = figure.center.x * view.Layers.localScale.x;
                var place = new Vector2(view.Position.x + middle - figure.width * 0.5f, view.Position.y + figure.yMin);
                Add(Lying(key, new Rect(place, figure.size)));
            }

            void Add(in PressStamp stamp)
            {
                if (window.Contains(stamp.Foot))
                {
                    stamps.Add(stamp);
                }
            }
        }

        /// <summary>The stamp of somebody on its feet.</summary>
        internal PressStamp Standing(StampKey key, BodyLook look, float2 feet)
        {
            if (!_looks.TryGetValue(look, out var body))
            {
                body = (look.ShadowWidth * 0.5f, _figures.BoundsOf(look.Idle.Frames[0]).yMax >= _config.GrassTallUnit);
                _looks.Add(look, body);
            }

            return new PressStamp
            {
                Key = key,
                Foot = feet,
                HalfWidth = body.HalfWidth + _config.GrassPressAside,
                Behind = _config.GrassPressBehind,
                Before = _config.GrassPressBefore,
                Blades = body.IsTall ? 0f : 1f,
                Loss = body.IsTall ? _config.GrassPressed : _config.GrassFlat,
            };
        }

        /// <summary>The stamp of a body, from the lowest pixels of its picture up to past its highest: grass that stands among them would cover it.</summary>
        internal PressStamp Lying(StampKey key, Rect picture)
        {
            return new PressStamp
            {
                Key = key,
                Foot = new float2(picture.center.x, picture.yMin),
                HalfWidth = picture.width * 0.5f + _config.GrassPressAside,
                Behind = picture.height + _config.GrassPressBehind,
                Before = _config.GrassPressBefore,
                Blades = 1f,
                Loss = _config.GrassFlat,
            };
        }

        /// <summary>The stamp of what lies on the ground, under all grass and all units: as a body's, and over the picture itself no blade is drawn.</summary>
        internal PressStamp Under(StampKey key, Rect picture)
        {
            var stamp = Lying(key, picture);
            // So its round corners (Plant.shader's IsBare, a curve of the fourth power) go through the picture's.
            stamp.Bare = (float2)picture.size * (0.5f * math.sqrt(math.SQRT2)) + _config.GrassBareAround;
            stamp.BareAbove = picture.height * 0.5f;
            return stamp;
        }
    }
}
