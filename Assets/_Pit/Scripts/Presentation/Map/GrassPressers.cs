using Pit.ContentAssets;
using Pit.Presentation.Loot;
using Pit.Presentation.Units;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Who presses the tall grass: every drawn unit and walker of the village at its feet (<see cref="Standers"/>), and loot, bodies and corpses
    /// along their whole picture. Whoever is drawn lower than <see cref="PresentationConfig.GrassTallUnit"/>, and all that
    /// lies, presses it flat and also as far toward the viewer as the blades there are high, or they would cover it; the grass
    /// covers the others' legs. Reads the views only.
    /// </summary>
    public sealed class GrassPressers
    {
        private readonly Standers _standers;
        private readonly UnitViews _units;
        private readonly Bodies _bodies;
        private readonly LootViews _loot;
        private readonly SpriteFigures _figures;
        private readonly PresentationConfig _config;

        public GrassPressers(Standers standers, UnitViews units, Bodies bodies, LootViews loot, SpriteFigures figures, PresentationConfig config)
        {
            _standers = standers;
            _units = units;
            _bodies = bodies;
            _loot = loot;
            _figures = figures;
            _config = config;
        }

        /// <summary>Adds a stamp for each whose foot is in the window. Call after <see cref="Standers.Sync"/>, when all of them are drawn where they are in this frame.</summary>
        internal void Gather(PressWindow window, NativeList<PressStamp> stamps)
        {
            // By index: a foreach over a read-only list allocates.
            var standers = _standers.All;
            for (int i = 0; i < standers.Count; i++)
            {
                var stander = standers[i];
                Add(Standing(stander.Key, stander.View.Look!, ((float3)stander.View.Position).xy));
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
                Add(Item(new StampKey(StampSource.Loot, pair.Key), pair.Value.IconRect));
            }

            void AddLying(StampKey key, UnitView view)
            {
                var figure = _figures.BoundsOf(view.Body.sprite);
                // Mirrored when it faces left.
                float middle = figure.center.x * view.Layers.localScale.x;
                var place = new Vector2(view.Position.x + middle - figure.width * 0.5f, view.Position.y + figure.yMin);
                Add(Body(key, new Rect(place, figure.size)));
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
            var body = _standers.BodyOf(look);
            var reach = body.IsTall ? _config.GrassTallReach : _config.GrassLowReach;
            return new PressStamp
            {
                Key = key,
                Foot = feet,
                HalfWidth = body.HalfWidth + reach.Aside,
                Behind = reach.Behind,
                Before = reach.Before,
                Blades = body.IsTall ? 0f : 1f,
                Loss = body.IsTall ? _config.GrassPressed : _config.GrassFlat,
            };
        }

        /// <summary>The stamp of a dead character or a corpse.</summary>
        internal PressStamp Body(StampKey key, Rect picture)
        {
            return Lying(key, picture, _config.GrassLowReach);
        }

        /// <summary>The stamp of an item on the ground.</summary>
        internal PressStamp Item(StampKey key, Rect icon)
        {
            return Lying(key, icon, _config.GrassLootReach);
        }

        /// <summary>The stamp of what lies, from the lowest pixels of its picture up to past its highest: grass that stands among them would cover it.</summary>
        private PressStamp Lying(StampKey key, Rect picture, in PressReach reach)
        {
            return new PressStamp
            {
                Key = key,
                Foot = new float2(picture.center.x, picture.yMin),
                HalfWidth = picture.width * 0.5f + reach.Aside,
                Behind = picture.height + reach.Behind,
                Before = reach.Before,
                Blades = 1f,
                Loss = _config.GrassFlat,
            };
        }
    }
}
