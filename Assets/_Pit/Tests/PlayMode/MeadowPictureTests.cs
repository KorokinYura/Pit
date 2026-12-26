using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>A meadow in strips among what stands in it, on <see cref="TilePhotographs"/>: what the shader makes of a single clump is in <see cref="PlantShaderTests"/>.</summary>
    public sealed class MeadowPictureTests
    {
        private const float CleanScale = 5f;
        private const int UnitWidth = 20;
        private const int UnitHeight = 60;
        private const int ItemHeight = 16;

        private readonly int2 _middle = new int2(6, -6);
        private readonly GameScenes _game = new GameScenes();
        private TilePhotographs _tiles = null!;
        private PresentationConfig _config = null!;
        private Wind? _wind;
        private MeadowStrips? _meadows;

        [SetUp]
        public void SetUp()
        {
            _tiles = new TilePhotographs(_game);
        }

        [TearDown]
        public void TearDown()
        {
            _meadows?.Clear();
            _meadows = null;
            _wind?.Dispose();
            _wind = null;
            _tiles.Dispose();
        }

        /// <summary>The foot of the meadow's middle cell, in texels from the first tile's.</summary>
        private Vector2Int Middle => new Vector2Int((_middle.x - _middle.y) * 32, (_middle.x + _middle.y) * 16);

        /// <summary>
        /// Wherever a person's feet are in a strip of waist-high grass, it is seen from about the waist up and its legs aren't: at the
        /// wide zooms the worst place is just under the strip's own, with grass before and behind it drawn over it.
        /// </summary>
        [UnityTest]
        public IEnumerator PersonInWaistHighGrass_SeenFromTheWaistUp([Values(false, true)] bool isWide)
        {
            yield return Photograph("meadow_grass_high_tile", isWide, UnitHeight, (pressers, place) => new[] { pressers.Standing(default, _game.Container.Resolve<ContentAssetIndex>().Appearance!.MaleBody.Of(WeaponSet.OneHanded)!, place) }, (drawn, place, offset) =>
            {
                Assert.That(ShareSeen(drawn, place, 0, 6), Is.LessThan(0.35f), $"its feet, {offset} up the strip");
                Assert.That(ShareSeen(drawn, place, 32, UnitHeight), Is.GreaterThan(0.95f), $"from the waist up, {offset} up the strip");
            });
        }

        /// <summary>A rat is no higher than the grass: it lies flat all around it, in each of the three kinds.</summary>
        [UnityTest]
        public IEnumerator RatInAMeadow_IsSeen([Values("meadow_grass_tile", "meadow_grass_high_tile", "wheat_tile")] string tile, [Values(false, true)] bool isWide)
        {
            const int rat = 18;
            yield return Photograph(tile, isWide, rat, (pressers, place) => new[] { pressers.Standing(default, RatLook(), place) }, (drawn, place, offset) =>
            {
                Assert.That(ShareSeen(drawn, place, 0, rat), Is.GreaterThan(0.5f), $"most of it, {offset} up the strip");
                Assert.That(ShareSeen(drawn, place, rat / 2, rat), Is.GreaterThan(0.8f), $"its back, {offset} up the strip");
            });
        }

        /// <summary>It lies on the ground, where any blade would be drawn over it: none is.</summary>
        [UnityTest]
        public IEnumerator ItemInAMeadow_IsNotCovered([Values("meadow_grass_tile", "meadow_grass_high_tile", "wheat_tile")] string tile, [Values(false, true)] bool isWide)
        {
            yield return Photograph(tile, isWide, ItemHeight, (pressers, place) => new[] { pressers.Item(default, ItemAt(place)) }, (drawn, place, offset) =>
            {
                Assert.That(ShareSeen(drawn, place, 0, ItemHeight), Is.EqualTo(1f), $"{offset} up the strip");
            }, isOnGround: true);
        }

        /// <summary>One death scatters its loot that close, so a clump reaches over two or three icons at once: no blade is drawn on any of them.</summary>
        [UnityTest]
        public IEnumerator ItemsCloseTogether_NoneIsCovered([Values("meadow_grass_tile", "meadow_grass_high_tile")] string tile, [Values(2, 3)] int count)
        {
            // From a clump's lower left, of which the places below go through many.
            var apart = new[] { new Vector2Int(12, -6), new Vector2Int(6, 14), new Vector2Int(18, 14) };
            yield return StandMeadow(tile, false);
            var items = apart.Take(count).Select(_ => CreateUnit(_config, ItemHeight, isOnGround: true)).ToList();
            using var pressed = new PressedByHand(_config);
            var pressers = _game.Container.Resolve<GrassPressers>();
            for (int step = 0; step < 8; step++)
            {
                var places = apart.Take(count).Select(way => Middle + new Vector2Int(5 * step % 16, 3 * step) + way).ToList();
                var feet = places.Select(place => (Vector2)(_tiles.FootOf(0) + place) / TilePhotographs.TexelsPerUnit).ToList();
                for (int i = 0; i < count; i++)
                {
                    items[i].transform.position = (Vector3)feet[i];
                }

                pressed.Press(feet.Select(foot => pressers.Item(default, ItemAt(foot))).ToArray());

                var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

                for (int i = 0; i < count; i++)
                {
                    Assert.That(ShareSeen(drawn, places[i], 0, ItemHeight), Is.EqualTo(1f), $"item {i} at step {step}");
                }
            }
        }

        /// <summary>Only the icon's own pixels are free of grass, not what is clear in it or all but clear: every other blade is as without it.</summary>
        [UnityTest]
        public IEnumerator ItemInAMeadow_CutsOnlyItsOwnShape([Values("meadow_grass_tile", "meadow_grass_high_tile", "wheat_tile")] string tile)
        {
            yield return StandMeadow(tile, false);
            var item = CreateUnit(_config, ItemHeight, isOnGround: true);
            var texture = item.sprite.texture;
            texture.filterMode = FilterMode.Point;
            texture.SetPixels(0, 0, 8, ItemHeight, Enumerable.Repeat(Color.clear, 8 * ItemHeight).ToArray());
            texture.SetPixels(8, 0, 4, ItemHeight, Enumerable.Repeat(new Color(1f, 1f, 1f, 0.05f), 4 * ItemHeight).ToArray());
            texture.Apply();
            using var pressed = new PressedByHand(_config);
            var place = Middle + new Vector2Int(3, 10);
            var foot = (Vector2)(_tiles.FootOf(0) + place) / TilePhotographs.TexelsPerUnit;
            item.transform.position = (Vector3)foot;
            pressed.Press(new[] { _game.Container.Resolve<GrassPressers>().Item(default, ItemAt(foot)) });
            var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            item.enabled = false;
            var without = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            var differ = Enumerable.Range(0, drawn.Pixels.Length).Where(i => !_tiles.IsNear(drawn.Pixels[i], without.Pixels[i], TilePhotographs.Same)).ToList();
            Assert.That(differ.All(i => IsWhite(drawn.Pixels[i])), Is.True, "nothing else has changed");
            Assert.That(differ, Has.Count.EqualTo((int)((UnitWidth - 12) * ItemHeight * CleanScale * CleanScale)), "the whole icon");
        }

        /// <summary>Whoever stands just before an item covers it as everywhere, and is seen as well as without it.</summary>
        [UnityTest]
        public IEnumerator UnitBeforeAnItem_IsDrawnOverIt([Values(0, 8, 16)] int before, [Values] bool isPerson)
        {
            int height = isPerson ? UnitHeight : 18;
            // A person is seen from the waist up, a rat its back, and most of both.
            int above = isPerson ? 32 : 9;
            yield return StandMeadow("meadow_grass_high_tile", true);
            var item = CreateUnit(_config, ItemHeight, isOnGround: true);
            item.color = Color.blue;
            var unit = CreateUnit(_config, height);
            using var pressed = new PressedByHand(_config);
            var pressers = _game.Container.Resolve<GrassPressers>();
            var look = isPerson ? _game.Container.Resolve<ContentAssetIndex>().Appearance!.MaleBody.Of(WeaponSet.OneHanded)! : RatLook();
            var place = Middle + new Vector2Int(3, 14);
            var foot = (Vector2)(_tiles.FootOf(0) + place) / TilePhotographs.TexelsPerUnit;
            var itemFoot = foot + new Vector2(0f, (float)before / TilePhotographs.TexelsPerUnit);
            unit.transform.position = (Vector3)foot;
            item.transform.position = (Vector3)itemFoot;
            pressed.Press(new[] { pressers.Standing(default, look, foot), pressers.Item(default, ItemAt(itemFoot)) });

            var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            Assert.That(ShareSeen(drawn, place, 0, height), Is.GreaterThan(isPerson ? 0.55f : 0.7f));
            Assert.That(ShareSeen(drawn, place, above, height), isPerson ? Is.GreaterThan(0.95f) : Is.EqualTo(1f), "its upper part");
        }

        /// <summary>
        /// A figure at eight places up a strip in the middle of a meadow, the grass pressed as the game presses it there: a picture of each.
        /// </summary>
        private IEnumerator Photograph(string tile, bool isWide, int height, Func<GrassPressers, float2, PressStamp[]> press, Action<TilePhotographs.Picture, Vector2Int, int> check, bool isOnGround = false)
        {
            yield return StandMeadow(tile, isWide);
            var unit = CreateUnit(_config, height, isOnGround);
            using var pressed = new PressedByHand(_config);
            var pressers = _game.Container.Resolve<GrassPressers>();
            for (int offset = 2; offset < 34; offset += 4)
            {
                var place = Middle + new Vector2Int(3, offset);
                var foot = (Vector2)(_tiles.FootOf(0) + place) / TilePhotographs.TexelsPerUnit;
                unit.transform.position = (Vector3)foot;
                pressed.Press(press(pressers, foot));

                check(_tiles.Photograph(_tiles.SpriteLit, CleanScale), place, offset);
            }

            unit.gameObject.SetActive(false);
        }

        /// <summary>Whoever stands in the middle of a cell of waist-high grass nobody has pressed is hidden up to the waist by the grass before it and covers the grass behind it.</summary>
        [UnityTest]
        public IEnumerator UnitInAMeadow_StandsBetweenTheStrips([Values(false, true)] bool isWide)
        {
            yield return StandMeadow("meadow_grass_high_tile", isWide);
            var unit = CreateUnit(_config, UnitHeight);
            unit.transform.position = (Vector3)(Vector2)(_tiles.FootOf(0) + Middle) / TilePhotographs.TexelsPerUnit;

            var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            Assert.That(ShareSeen(drawn, Middle, 0, 8), Is.LessThan(isWide ? 0.6f : 0.4f), "its feet are in the grass before it");
            Assert.That(ShareSeen(drawn, Middle, 38, UnitHeight), Is.EqualTo(1f), "no grass farther behind covers it");
        }

        private BodyLook RatLook()
        {
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetEnemy(new ContentId("rat"), out var asset), Is.True);
            return asset!.Look;
        }

        /// <summary>What an icon as wide as the figures covers whose lower edge has its middle there.</summary>
        private Rect ItemAt(Vector2 foot)
        {
            var size = new Vector2(UnitWidth, ItemHeight) / TilePhotographs.TexelsPerUnit;
            return new Rect(foot - new Vector2(size.x * 0.5f, 0f), size);
        }

        /// <summary>The strips of a patch of seven by seven cells, without wind, as a zoom shows them.</summary>
        private IEnumerator StandMeadow(string tile, bool isWide)
        {
            // Two bushes at the picture's sides, the meadow between them.
            yield return _tiles.Stand("bush_tile");
            _tiles.Place(_tiles.Tilemap.GetTile(_tiles.Cells[0]), 12);
            _wind = _tiles.CreateStrongWind(out _config);
            var map = CreateMap();
            var painter = new MeadowPainter();
            painter.PaintPatch(map, map, FindMeadowTile(tile), _middle, new int2(3, 3));
            var scene = painter.CreateScene(isWide ? _config.MaxZoom : _config.MinZoom);
            _tiles.Track(scene.gameObject);
            _meadows = painter.CreateStrips(_config, scene, _wind);
            _meadows.Draw(map);
            _meadows.Sync(false);
            foreach (var strip in map.GetComponentsInChildren<MeshRenderer>())
            {
                _tiles.Show(strip.gameObject);
                strip.sharedMaterial.SetFloat("_WindStrength", 0f);
            }
        }

        /// <summary>The field has no wheat; the village has.</summary>
        private MapTile FindMeadowTile(string name)
        {
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            Assert.That(assets.TryGetLocation(new ContentId(name.Contains("wheat") ? "hub" : "field"), out var location), Is.True);
            return new MeadowPainter().FindTile(location!.Map!, name);
        }

        /// <summary>The row's grid as a location's map, with ground under every cell and nothing that blocks.</summary>
        private LocationMap CreateMap()
        {
            var map = _tiles.Tilemap.transform.parent.gameObject.AddComponent<LocationMap>();
            map.Decor = _tiles.Tilemap;
            map.Ground = CreateTilemap("Ground", map.transform);
            map.Walls = CreateTilemap("Blocks", map.transform);
            var floor = _tiles.Track(ScriptableObject.CreateInstance<MapTile>());
            foreach (var cell in new BoundsInt(0, -12, 0, 13, 13, 1).allPositionsWithin)
            {
                map.Ground.SetTile(cell, floor);
            }

            return map;
        }

        private Tilemap CreateTilemap(string name, Transform parent)
        {
            var created = new GameObject(name);
            created.transform.SetParent(parent, false);
            return created.AddComponent<Tilemap>();
        }

        /// <summary>A plain white figure sorted and drawn as a unit's body is, or as an item's icon.</summary>
        private SpriteRenderer CreateUnit(PresentationConfig config, int height, bool isOnGround = false)
        {
            var texture = _tiles.Track(new Texture2D(UnitWidth, height));
            texture.SetPixels(Enumerable.Repeat(Color.white, UnitWidth * height).ToArray());
            texture.Apply();
            var unit = _tiles.Track(new GameObject("Unit")).AddComponent<SpriteRenderer>();
            _tiles.Show(unit.gameObject);
            unit.sprite = _tiles.Track(Sprite.Create(texture, new Rect(0f, 0f, UnitWidth, height), new Vector2(0.5f, 0f), TilePhotographs.TexelsPerUnit));
            unit.spriteSortPoint = SpriteSortPoint.Pivot;
            unit.sortingLayerName = isOnGround ? config.GroundLayer : config.UnitLayer;
            unit.sharedMaterial = isOnGround ? config.MarkMaterial : _tiles.SpriteLit;
            return unit;
        }

        /// <summary>How much of the figure between two heights is seen; no grass is as blue as it is red.</summary>
        private float ShareSeen(TilePhotographs.Picture drawn, Vector2Int foot, int from, int to)
        {
            var pivot = Vector2Int.RoundToInt(_tiles.Tilemap.GetSprite(_tiles.Cells[0]).pivot);
            int seen = 0;
            for (int y = from; y < to; y++)
            {
                for (int x = -UnitWidth / 2; x < UnitWidth / 2; x++)
                {
                    var color = drawn.At(0, pivot.x + foot.x + x, pivot.y + foot.y + y);
                    seen += IsWhite(color) ? 1 : 0;
                }
            }

            return (float)seen / ((to - from) * UnitWidth);
        }

        private bool IsWhite(Color color)
        {
            return color.a > 0.99f && Mathf.Abs(color.r - color.b) < 0.02f && color.r > 0.3f;
        }
    }
}
