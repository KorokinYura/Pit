using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Presentation.Village
{
    /// <summary>
    /// Lights the hovered building with a window on the drawn village: while <see cref="HoveredBuilding"/> names it, each of
    /// its strips shows its lit copy (<see cref="MapTile.HoverSprite"/>), and it is put back as painted when the pointer
    /// leaves. The lit copies are runtime tiles made once per drawn map from its <see cref="PropIndex"/> and destroyed with it
    /// (<see cref="ViewDestroyer"/>); a change of the hovered building is one SetTiles to put the old one back and one to
    /// light the new one, and a frame on the same building writes nothing and allocates nothing. A new drawn map (or none)
    /// forgets the old one's tiles without writing to it, and the hover sampled against the old map is dropped (None) until
    /// the next sample. Call after <see cref="MapView.Sync"/> of the same frame.
    /// </summary>
    public sealed class BuildingHover : IDisposable
    {
        private readonly MapView _map;
        private readonly PropIndex _props;
        private readonly HoveredBuilding _hovered;
        private readonly ViewDestroyer _destroyer;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _readMarker = new ProfilerMarker("Pit.BuildingHover.Read");
        // The drawn map's buildings with a window, each with its strips' cells, painted tiles and lit tiles.
        private readonly List<Strips> _buildings = new List<Strips>();
        private Tilemap? _walls;

        public BuildingHover(MapView map, PropIndex props, HoveredBuilding hovered, ViewDestroyer destroyer)
        {
            _map = map;
            _props = props;
            _hovered = hovered;
            _destroyer = destroyer;
        }

        /// <summary>SetTiles calls so far, for tests; production code never reads it.</summary>
        public int Writes { get; private set; }

        /// <summary>The building drawn lit; None when none is.</summary>
        public BuildingKind Lit { get; private set; }

        public void Sync()
        {
            var walls = _map.Instance != null ? _map.Instance.Walls : null;
            if (!ReferenceEquals(walls, _walls))
            {
                Forget();
                _walls = walls;
                if (walls != null)
                {
                    Read(walls);
                }

                // Sampled against the map that went.
                _hovered.Drop();
            }

            if (_walls == null || _hovered.Kind == Lit)
            {
                return;
            }

            if (TryFind(Lit, out var lit))
            {
                _walls.SetTiles(lit.Cells, lit.Painted);
                Writes++;
            }

            Lit = _hovered.Kind;
            if (TryFind(Lit, out var hovered))
            {
                _walls.SetTiles(hovered.Cells, hovered.Lit);
                Writes++;
            }
        }

        public void Dispose()
        {
            Forget();
            _walls = null;
        }

        /// <summary>Groups the drawn map's strips with a lit copy by building and makes their lit tiles.</summary>
        private void Read(Tilemap walls)
        {
            using var scope = _readMarker.Auto();
            for (int prop = 0; prop < _props.Count; prop++)
            {
                var kind = _props.KindOf(prop);
                if (kind == BuildingKind.None || _props.HoverSpriteOf(prop) == null || TryFind(kind, out _))
                {
                    continue;
                }

                int count = 0;
                for (int other = prop; other < _props.Count; other++)
                {
                    if (_props.KindOf(other) == kind && _props.HoverSpriteOf(other) != null)
                    {
                        count++;
                    }
                }

                var strips = new Strips(kind, count);
                int strip = 0;
                for (int other = prop; other < _props.Count; other++)
                {
                    var sprite = _props.HoverSpriteOf(other);
                    if (_props.KindOf(other) != kind || sprite == null)
                    {
                        continue;
                    }

                    var cell = _props.CellOf(other);
                    var painted = walls.GetTile(cell);
                    strips.Cells[strip] = cell;
                    strips.Painted[strip] = painted;
                    strips.Lit[strip] = LitTile(painted as Tile, sprite);
                    strip++;
                }

                _buildings.Add(strips);
            }
        }

        /// <summary>A runtime copy of a strip's tile drawing its lit sprite.</summary>
        private Tile LitTile(Tile? painted, Sprite sprite)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = painted != null ? painted.name + "_lit" : "lit";
            tile.hideFlags = HideFlags.DontSave;
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None;
            if (painted != null)
            {
                tile.color = painted.color;
                tile.transform = painted.transform;
                tile.flags = painted.flags;
            }

            return tile;
        }

        private bool TryFind(BuildingKind kind, out Strips found)
        {
            for (int i = 0; i < _buildings.Count; i++)
            {
                if (_buildings[i].Kind == kind)
                {
                    found = _buildings[i];
                    return true;
                }
            }

            found = null!;
            return false;
        }

        /// <summary>Destroys the lit tiles; the map they lit is gone or going, so nothing is written to it.</summary>
        private void Forget()
        {
            foreach (var strips in _buildings)
            {
                foreach (Object tile in strips.Lit)
                {
                    _destroyer.Destroy(tile);
                }
            }

            _buildings.Clear();
            Lit = BuildingKind.None;
        }

        private sealed class Strips
        {
            public readonly BuildingKind Kind;
            public readonly Vector3Int[] Cells;
            public readonly TileBase[] Painted;
            public readonly TileBase[] Lit;

            public Strips(BuildingKind kind, int count)
            {
                Kind = kind;
                Cells = new Vector3Int[count];
                Painted = new TileBase[count];
                Lit = new TileBase[count];
            }
        }
    }
}
