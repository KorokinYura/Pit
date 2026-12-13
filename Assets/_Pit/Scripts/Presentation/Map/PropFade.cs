using System;
using System.Collections.Generic;
using Pit.Presentation.Units;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Makes the drawn map's Walls props (tree crowns, walls) that hide a drawn unit see-through, and brings them back when
    /// it leaves. A Walls cell whose center is nearer to the viewer than a unit's drawn feet (x + y below the feet's, in
    /// continuous cell coordinates) and whose sprite, placed at the cell's center, overlaps the unit's drawn pick bounds is
    /// covered. A covered cell's alpha moves toward <see cref="PresentationConfig.PropFadeAlpha"/> (or stays at its tile's
    /// own alpha if that is lower), a faded one no longer covered back to its tile's own alpha, at
    /// (1 - PropFadeAlpha) / <see cref="PresentationConfig.PropFadeSeconds"/> per second, so a full fade takes PropFadeSeconds
    /// (0: at once); a cell back at its own alpha leaves the faded set. Decor never fades.
    /// Writes only the drawn Walls tilemap's tile colors and flags (a tile loses LockColor when it first fades, so its
    /// color shows), and only for cells in the faded set whose alpha changed: an idle frame writes nothing. The Walls are
    /// the drawn map's shared <see cref="PropIndex"/> (built by <see cref="MapView"/> after drawing, compared in the view
    /// root's space, where <see cref="VisibleUnit.PickBounds"/> lives), read here but never built or cleared; tiles painted
    /// on a drawn map afterwards are not seen. A new map (a watched-location change) or none forgets the set without
    /// touching the old tilemap. The hub's village never fades (an exception to the see-through rule: its walkers are
    /// scenery). A frame allocates nothing.
    /// </summary>
    public sealed class PropFade : IDisposable
    {
        private readonly MapView _map;
        private readonly UnitViews _units;
        private readonly WatchedLocation _watched;
        private readonly PresentationConfig _config;
        private readonly PropIndex _props;
        // The props found covering a unit this frame, each once.
        private readonly List<int> _found = new List<int>();
        // The faded set, as prop numbers; per prop (by its PropIndex number): in the set, unlocked, its tile's own color and
        // its drawn alpha. Sized once per map.
        private readonly List<int> _faded = new List<int>();
        private bool[] _isFaded = Array.Empty<bool>();
        private bool[] _isUnlocked = Array.Empty<bool>();
        private Color[] _baseColors = Array.Empty<Color>();
        private float[] _alphas = Array.Empty<float>();
        private Tilemap? _walls;

        public PropFade(MapView map, PropIndex props, UnitViews units, WatchedLocation watched, PresentationConfig config)
        {
            _map = map;
            _props = props;
            _units = units;
            _watched = watched;
            _config = config;
        }

        /// <summary>Tilemap writes so far (flags and colors), for tests; production code never reads it.</summary>
        public int Writes { get; private set; }

        /// <summary>The cells in the faded set.</summary>
        public int FadedCount => _faded.Count;

        /// <summary>Call after <see cref="UnitViews.Sync"/> of the same frame, with the frame's unscaled seconds.</summary>
        public void Sync(float deltaTime)
        {
            var walls = _map.Instance != null ? _map.Instance.Walls : null;
            if (_watched.Changed || !ReferenceEquals(walls, _walls))
            {
                Read(walls);
            }

            if (_walls == null || _props.Count == 0 || _watched.IsHub)
            {
                return;
            }

            FindCovered();
            Fade(_walls, deltaTime);
        }

        public void Dispose()
        {
            Forget();
            _walls = null;
        }

        /// <summary>A new map, or none: forgets the old one's faded cells unwritten and sizes the state for the new one's props.</summary>
        private void Read(Tilemap? walls)
        {
            Forget();
            _walls = walls;
            if (walls == null)
            {
                return;
            }

            int count = _props.Count;
            if (_isFaded.Length < count)
            {
                _isFaded = new bool[count];
                _isUnlocked = new bool[count];
                _baseColors = new Color[count];
                _alphas = new float[count];
            }

            Array.Clear(_isFaded, 0, count);
            Array.Clear(_isUnlocked, 0, count);
        }

        private void FindCovered()
        {
            _found.Clear();
            _props.BeginFrame();
            var units = _units.Visible;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                _props.FindCovering(unit.PickBounds, unit.Feet, _found);
            }
        }

        /// <summary>Moves every faded or newly covered cell's alpha toward its target and writes the ones that changed.</summary>
        private void Fade(Tilemap walls, float deltaTime)
        {
            foreach (int prop in _found)
            {
                if (_isFaded[prop])
                {
                    continue;
                }

                var cell = _props.CellOf(prop);
                if (!_isUnlocked[prop])
                {
                    walls.RemoveTileFlags(cell, TileFlags.LockColor);
                    Writes++;
                    _isUnlocked[prop] = true;
                }

                _baseColors[prop] = walls.GetColor(cell);
                _alphas[prop] = _baseColors[prop].a;
                _isFaded[prop] = true;
                _faded.Add(prop);
            }

            float fadeAlpha = _config.PropFadeAlpha;
            float seconds = _config.PropFadeSeconds;
            float step = seconds > 0f ? deltaTime * (1f - fadeAlpha) / seconds : float.PositiveInfinity;
            for (int i = _faded.Count - 1; i >= 0; i--)
            {
                int prop = _faded[i];
                bool isCovering = _props.IsCovering(prop);
                float baseAlpha = _baseColors[prop].a;
                float target = isCovering ? Mathf.Min(fadeAlpha, baseAlpha) : baseAlpha;
                float alpha = Mathf.MoveTowards(_alphas[prop], target, step);
                if (alpha != _alphas[prop])
                {
                    _alphas[prop] = alpha;
                    var color = _baseColors[prop];
                    color.a = alpha;
                    walls.SetColor(_props.CellOf(prop), color);
                    Writes++;
                }

                if (!isCovering && alpha == baseAlpha)
                {
                    // Swap-remove: the order of the faded cells doesn't matter.
                    _isFaded[prop] = false;
                    _faded[i] = _faded[_faded.Count - 1];
                    _faded.RemoveAt(_faded.Count - 1);
                }
            }
        }

        private void Forget()
        {
            _found.Clear();
            _faded.Clear();
        }
    }
}
