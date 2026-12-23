using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Presentation
{
    /// <summary>The shipped cellar's walls around its map: how they are drawn and what they cover. Where each stands: <see cref="MapSurroundingsTests"/>.</summary>
    public sealed class EdgeWallsTests
    {
        // Between two places a unit is looked at along a wall (cells).
        private const float Step = 0.1f;
        // The most of a unit a near wall may cover, from its feet up (units): the wall's own height of 7 pixels and one more.
        private const float Ankle = 8f / 64f;

        private readonly List<Object> _created = new List<Object>();
        private ContentAssetIndex _assets = null!;
        private LocationAsset _cellar = null!;
        private LocationMap _map = null!;
        private int2 _size;
        private Tilemap _walls = null!;

        [SetUp]
        public void DrawCellar()
        {
            _assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            Assert.That(_assets.TryGetLocation(new ContentId("cellar"), out var cellar), Is.True);
            _cellar = cellar!;
            _map = Object.Instantiate(_cellar.Map!);
            _created.Add(_map.gameObject);
            var bounds = _map.Ground.cellBounds;
            _size = new int2(bounds.xMax, bounds.yMax);
            new EdgeWalls().Draw(_map, _cellar.Edges, _size);
            _walls = _map.transform.Find("EdgeWalls").GetComponent<Tilemap>();
        }

        [TearDown]
        public void DestroyMap()
        {
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Layer_RenderedAsTheMapsWalls()
        {
            var own = _map.Walls.GetComponent<TilemapRenderer>();
            var renderer = _walls.GetComponent<TilemapRenderer>();

            Assert.That(renderer.sharedMaterial, Is.SameAs(own.sharedMaterial));
            Assert.That(renderer.sortingLayerID, Is.EqualTo(own.sortingLayerID));
            Assert.That(renderer.sortingLayerName, Is.EqualTo("Units"));
            Assert.That(renderer.sortingOrder, Is.EqualTo(own.sortingOrder));
            Assert.That(renderer.mode, Is.EqualTo(TilemapRenderer.Mode.Individual), "each by the cell it stands on");
            Assert.That(renderer.sortOrder, Is.EqualTo(own.sortOrder));
            Assert.That(_walls.GetCellCenterWorld(Vector3Int.zero), Is.EqualTo(_map.Walls.GetCellCenterWorld(Vector3Int.zero)));
        }

        /// <summary>
        /// Whoever may be in the cellar, and a rat, as near to any of its walls or corners as the body lets it. A wall is drawn
        /// after the unit when its foot is lower on the screen. No far wall drawn so covers a pixel of the unit, and a near one
        /// none above its ankles, so a unit stands before the far walls and never behind a near one.
        /// </summary>
        [Test]
        public void UnitByAWall_BodyNeverCovered()
        {
            Assert.That(_assets.TryGetClass(new ContentId("warrior"), out var warrior), Is.True);
            var appearance = _assets.Appearance!;
            var units = new List<(string Name, BodyLook Look, float Radius)>
            {
                ("male", appearance.MaleBody, warrior!.BodyRadius),
                ("female", appearance.FemaleBody, warrior.BodyRadius),
            };
            Assert.That(_assets.TryGetEnemy(new ContentId("rat"), out var rat), Is.True);
            units.Add((rat!.name, rat.Look, rat.BodyRadius));
            foreach (var zone in _cellar.SpawnZones)
            {
                units.Add((zone.Enemy!.name, zone.Enemy.Look, zone.Enemy.BodyRadius));
            }

            var tiles = Tiles();
            int behind = 0;
            foreach (var (name, look, radius) in units)
            {
                var frame = look.Idle.Frames[0];
                var body = OpaquePixels(frame);
                foreach (var place in PlacesByTheWalls(radius))
                {
                    Vector2 feet = _map.Ground.layoutGrid.CellToLocalInterpolated(new Vector3(place.x, place.y, 0f));
                    foreach (var (cell, foot, sprite, pixels) in tiles)
                    {
                        if (foot.y >= feet.y)
                        {
                            behind++;
                            continue;
                        }

                        var onTile = frame.bounds;
                        onTile.center += (Vector3)(feet - foot);
                        if (!onTile.Intersects(sprite.bounds))
                        {
                            continue;
                        }

                        // The near sides' cells lie below 0.
                        float seen = cell.x < 0 || cell.y < 0 ? Ankle : float.NegativeInfinity;
                        if (FirstCovered(body, seen, feet - foot, sprite, pixels) is { } covered)
                        {
                            Assert.Fail($"{name} at {place}: the wall at {cell} covers {covered}");
                        }
                    }
                }
            }

            Assert.That(behind, Is.GreaterThan(0), "precondition: far walls are drawn before the unit");
        }

        /// <summary>The body's first pixel higher than <paramref name="above"/> that the wall tile covers; null if it covers none.</summary>
        private Vector2? FirstCovered(List<Vector2> body, float above, Vector2 fromFoot, Sprite wall, bool[,] pixels)
        {
            foreach (var pixel in body)
            {
                var onTile = (fromFoot + pixel) * wall.pixelsPerUnit + wall.pivot;
                int x = Mathf.FloorToInt(onTile.x);
                int y = Mathf.FloorToInt(onTile.y);
                bool isInside = x >= 0 && y >= 0 && x < pixels.GetLength(0) && y < pixels.GetLength(1);
                if (isInside && pixel.y > above && pixels[x, y])
                {
                    return pixel;
                }
            }

            return null;
        }

        /// <summary>Each wall tile's cell, where it stands, its sprite and the sprite's opaque pixels.</summary>
        private List<(Vector3Int Cell, Vector2 Foot, Sprite Sprite, bool[,] Pixels)> Tiles()
        {
            var pixels = new Dictionary<Sprite, bool[,]>();
            var tiles = new List<(Vector3Int, Vector2, Sprite, bool[,])>();
            foreach (var cell in _walls.cellBounds.allPositionsWithin)
            {
                var sprite = _walls.GetSprite(cell);
                if (sprite == null)
                {
                    continue;
                }

                if (!pixels.TryGetValue(sprite, out var opaque))
                {
                    opaque = new bool[(int)sprite.rect.width, (int)sprite.rect.height];
                    foreach (var pixel in OpaquePixels(sprite))
                    {
                        var at = Vector2Int.FloorToInt(pixel * sprite.pixelsPerUnit + sprite.pivot);
                        opaque[at.x, at.y] = true;
                    }

                    pixels.Add(sprite, opaque);
                }

                tiles.Add((cell, _walls.GetCellCenterLocal(cell), sprite, opaque));
            }

            Assert.That(tiles, Has.Count.EqualTo(2 * (_size.x + _size.y) + 4), "precondition: all the walls");
            return tiles;
        }

        /// <summary>Along all four walls, corners among them, a body's radius from the map's end.</summary>
        private IEnumerable<float2> PlacesByTheWalls(float radius)
        {
            var low = new float2(radius);
            var high = _size - low;
            for (float x = low.x; x <= high.x + 1e-3f; x += Step)
            {
                yield return new float2(x, low.y);
                yield return new float2(x, high.y);
            }

            for (float y = low.y; y <= high.y + 1e-3f; y += Step)
            {
                yield return new float2(low.x, y);
                yield return new float2(high.x, y);
            }
        }

        /// <summary>The middles of a sprite's opaque pixels, from its pivot (units); read from its file, since shipped textures aren't readable.</summary>
        private List<Vector2> OpaquePixels(Sprite sprite)
        {
            var texture = new Texture2D(2, 2);
            _created.Add(texture);
            Assert.That(texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), Is.True, sprite.name);
            var colors = texture.GetPixels32();
            var opaque = new List<Vector2>();
            for (int y = 0; y < (int)sprite.rect.height; y++)
            {
                for (int x = 0; x < (int)sprite.rect.width; x++)
                {
                    if (colors[((int)sprite.rect.y + y) * texture.width + (int)sprite.rect.x + x].a > 0)
                    {
                        opaque.Add((new Vector2(x + 0.5f, y + 0.5f) - sprite.pivot) / sprite.pixelsPerUnit);
                    }
                }
            }

            return opaque;
        }
    }
}
