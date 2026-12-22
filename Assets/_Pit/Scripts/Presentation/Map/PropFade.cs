using System;
using System.Collections.Generic;
using Pit.Presentation.Units;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Makes the drawn map's Walls props (tree crowns, walls) that hide a drawn unit see-through, and brings them back when
    /// it leaves. A Walls tile that stands nearer to the viewer than a unit's drawn feet (x + y below the feet's, in
    /// continuous cell coordinates; its own transform moves where it stands) and whose sprite there overlaps the unit's drawn
    /// pick bounds covers it. Only units on the screen or within <see cref="PresentationConfig.PropFadeScreenMargin"/> of it
    /// count: a prop over one that left it comes back.
    /// A covering prop's alpha moves toward <see cref="PresentationConfig.PropFadeAlpha"/>, or lower the more props stand over
    /// the unit, so that together they leave <see cref="PresentationConfig.PropFadeVisibleShare"/> of it visible, but not
    /// below <see cref="PresentationConfig.PropFadeMinAlpha"/>, which under many props leaves less than the share. Their
    /// number counts in bands (one, up to 4, 8, 16, more), each fading as its largest number needs, and a unit drops to a
    /// lower band only when a few less than its top stand over it, so walking under a wood doesn't change every crown at each
    /// step. A prop over several units takes the lowest of their alphas, and never more than its tile's own. A faded prop over
    /// nobody goes back to its tile's own alpha, and once there leaves the faded set. A fade from opaque takes
    /// <see cref="PresentationConfig.PropFadeSeconds"/> however deep, the way back as long (0: at once). Decor never fades.
    /// Writes only the drawn Walls tilemap's tile colors and flags (a tile loses LockColor when it first fades, so its
    /// color shows), and only for cells in the faded set whose alpha changed: an idle frame writes nothing. The Walls are
    /// the drawn map's shared <see cref="PropIndex"/> (built by <see cref="MapView"/> after drawing, compared in the view
    /// root's space, where <see cref="VisibleUnit.PickBounds"/> lives), read here but never built or cleared; tiles painted
    /// on a drawn map afterwards are not seen. A new map (a watched-location change) or none forgets the set without
    /// touching the old tilemap. The hub's village never fades (an exception to the see-through rule: its walkers are
    /// scenery). A frame allocates nothing: the lists are sized with the map, the bands for <see cref="UnitCapacity"/> units
    /// under two props or more on one screen, and grow only if there are ever more.
    /// </summary>
    public sealed class PropFade : IDisposable
    {
        // How many units on one screen the bands have room for from the start: twice the 250 the stress tests put there.
        private const int UnitCapacity = 512;
        // How many fewer props than a lower band's top must stand over a unit before it drops to that band.
        private const int BandSlack = 2;

        // The most props over a unit in each band but the last, which has no end.
        private readonly int[] _bandTops = { 1, 4, 8, 16 };
        // The alpha each band's props fade to; read from the config once per map.
        private readonly float[] _bandAlphas;
        private readonly MapView _map;
        private readonly UnitViews _units;
        private readonly WatchedLocation _watched;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly PropIndex _props;
        // The props over one unit, and those over any unit this frame, each once.
        private readonly List<int> _over = new List<int>();
        private readonly List<int> _found = new List<int>();
        // The faded set, as prop numbers; per prop (by its PropIndex number): in the set, unlocked, its tile's own color, its
        // drawn alpha, the last frame it covered a unit in and the alpha it faded to then. Sized once per map.
        private readonly List<int> _faded = new List<int>();
        private bool[] _isFaded = Array.Empty<bool>();
        private bool[] _isUnlocked = Array.Empty<bool>();
        private Color[] _baseColors = Array.Empty<Color>();
        private float[] _alphas = Array.Empty<float>();
        private int[] _coveredFrames = Array.Empty<int>();
        private float[] _targets = Array.Empty<float>();
        private int _frame;
        // The bands above the first of the units on the screen, this frame's and the last one's.
        private Dictionary<Entity, int> _bands = new Dictionary<Entity, int>(UnitCapacity);
        private Dictionary<Entity, int> _lastBands = new Dictionary<Entity, int>(UnitCapacity);
        private Tilemap? _walls;

        public PropFade(MapView map, PropIndex props, UnitViews units, WatchedLocation watched, PresentationScene scene, PresentationConfig config)
        {
            _map = map;
            _props = props;
            _units = units;
            _watched = watched;
            _scene = scene;
            _config = config;
            _bandAlphas = new float[_bandTops.Length + 1];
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

        /// <summary>
        /// A new map, or none: forgets the old one's faded cells unwritten, sizes the state for the new one's props and works
        /// out the bands' alphas.
        /// </summary>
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
                _coveredFrames = new int[count];
                _targets = new float[count];
            }

            Reserve(_over, count);
            Reserve(_found, count);
            Reserve(_faded, count);
            Array.Clear(_isFaded, 0, count);
            Array.Clear(_isUnlocked, 0, count);
            Array.Clear(_coveredFrames, 0, count);
            _frame = 0;
            ReadBands();
        }

        /// <summary>Room for every prop of the map, so no frame grows the list.</summary>
        private void Reserve(List<int> props, int count)
        {
            if (props.Capacity < count)
            {
                props.Capacity = count;
            }
        }

        /// <summary>Each band's alpha: so many of it as the band's top, one over the other, leave the config's share visible.</summary>
        private void ReadBands()
        {
            float least = _config.PropFadeMinAlpha;
            for (int band = 0; band < _bandAlphas.Length; band++)
            {
                float alpha = band < _bandTops.Length ? 1f - Mathf.Pow(_config.PropFadeVisibleShare, 1f / _bandTops[band]) : 0f;
                _bandAlphas[band] = Mathf.Min(_config.PropFadeAlpha, Mathf.Max(least, alpha));
            }
        }

        /// <summary>The props over the units on the screen, each with the alpha the unit under most of them needs.</summary>
        private void FindCovered()
        {
            _found.Clear();
            _frame++;
            float margin = _config.PropFadeScreenMargin;
            var screen = _scene.ScreenRect();
            screen.min -= new Vector2(margin, margin);
            screen.max += new Vector2(margin, margin);
            var units = _units.Visible;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (!screen.Overlaps(unit.PickBounds))
                {
                    continue;
                }

                _over.Clear();
                _props.FindCovering(unit.PickBounds, unit.Feet, _over);
                if (_over.Count == 0)
                {
                    continue;
                }

                float target = _bandAlphas[BandOf(unit.Entity, _over.Count)];
                foreach (int prop in _over)
                {
                    if (!IsCovering(prop))
                    {
                        _coveredFrames[prop] = _frame;
                        _targets[prop] = target;
                        _found.Add(prop);
                    }
                    else if (target < _targets[prop])
                    {
                        _targets[prop] = target;
                    }
                }
            }

            (_bands, _lastBands) = (_lastBands, _bands);
            _bands.Clear();
        }

        /// <summary>
        /// The band of a unit under so many props: theirs, or the higher one it was in last frame until the number is
        /// <see cref="BandSlack"/> below the next one's top (at a lone prop at once).
        /// </summary>
        private int BandOf(Entity unit, int count)
        {
            int band = 0;
            while (band < _bandTops.Length && count > _bandTops[band])
            {
                band++;
            }

            if (_lastBands.TryGetValue(unit, out int last))
            {
                while (last > band && count <= Mathf.Max(_bandTops[last - 1] - BandSlack, 1))
                {
                    last--;
                }

                band = Mathf.Max(band, last);
            }

            if (band > 0)
            {
                _bands[unit] = band;
            }

            return band;
        }

        private bool IsCovering(int prop)
        {
            return _coveredFrames[prop] == _frame;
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

            float seconds = _config.PropFadeSeconds;
            float share = seconds > 0f ? deltaTime / seconds : float.MaxValue;
            for (int i = _faded.Count - 1; i >= 0; i--)
            {
                int prop = _faded[i];
                bool isCovering = IsCovering(prop);
                float baseAlpha = _baseColors[prop].a;
                float target = isCovering ? Mathf.Min(_targets[prop], baseAlpha) : baseAlpha;
                // On the way back too by the alpha it had faded to.
                float alpha = Mathf.MoveTowards(_alphas[prop], target, share * (1f - _targets[prop]));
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
            _bands.Clear();
            _lastBands.Clear();
        }
    }
}
