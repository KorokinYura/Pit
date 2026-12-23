using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Pit.Tests.PlayMode
{
    /// <summary>The short tufts in one mesh, on <see cref="TilePhotographs"/>: what the shader makes of a single one is in <see cref="PlantShaderTests"/>.</summary>
    public sealed class TuftPictureTests
    {
        // Cells on both axes to a tuft far across the map.
        private const int FarApart = 33;

        private readonly GameScenes _game = new GameScenes();
        private TilePhotographs _tiles = null!;

        [SetUp]
        public void SetUp()
        {
            _tiles = new TilePhotographs(_game);
        }

        [TearDown]
        public void TearDown()
        {
            _tiles.Dispose();
        }

        /// <summary>
        /// The short tufts are one mesh (<see cref="TuftLayers"/>), so the shader finds each one's foot without a matrix of its
        /// own: tufts side by side, one over another and far apart, one of them tinted, on a map far from the origin, look as
        /// they do one sprite each, to the pixel. Of those that overlap the nearer one's kind comes later by name: the kinds are
        /// drawn in that order.
        /// </summary>
        [UnityTest]
        public IEnumerator TuftsDrawnTogether_LookAsOneByOne()
        {
            yield return StandTufts();
            var oneByOne = _tiles.Tilemap.GetComponent<TilemapRenderer>();
            var config = _tiles.CreateStrongWind();
            var destroyer = new ViewDestroyer();
            using var wind = new Wind(config, destroyer);
            var tufts = new TuftLayers(config, wind, destroyer);
            var moved = new int[_tiles.Cells.Count];
            try
            {
                var together = DrawTogether(tufts);
                foreach (float scale in new[] { 1f, 1.4f })
                {
                    together.enabled = false;
                    oneByOne.enabled = true;
                    yield return null;
                    var still = _tiles.Photograph(_tiles.SpriteLit, scale);
                    for (int step = 0; step < 4; step++)
                    {
                        wind.Sync(7.3f);
                        together.enabled = false;
                        oneByOne.enabled = true;
                        yield return null;
                        var wanted = _tiles.Photograph(wind.PlantMaterial, scale);
                        oneByOne.enabled = false;
                        together.enabled = true;
                        yield return null;
                        var drawn = _tiles.Photograph(wind.PlantMaterial, scale);

                        Assert.That(CountDifferent(wanted, drawn), Is.Zero, $"pixels that differ at {scale}, step {step}");
                        for (int tile = 0; tile < _tiles.Cells.Count; tile++)
                        {
                            moved[tile] += _tiles.CountMoved(still, wanted, tile, 0, _tiles.SizeOf(tile).y);
                        }
                    }
                }

                var draws = new List<long>();
                yield return CountDraws(wind.PlantMaterial, draws);
                together.enabled = false;
                yield return CountDraws(wind.PlantMaterial, draws);
                TestContext.WriteLine($"[Tufts] {draws[0]} draw calls with the mesh, {draws[1]} without");
                Assert.That(draws[0] - draws[1], Is.GreaterThan(0).And.LessThanOrEqualTo(together.sharedMaterials.Length), "a draw call per kind at most");
            }
            finally
            {
                tufts.Clear();
            }

            Assert.That(moved, Has.All.GreaterThan(50), "the wind bends the tufts");
        }

        /// <summary>
        /// Tufts on a map far from the origin: one with a nearer one of its kind partly over it, and, far off, one of each kind,
        /// each nearer than the one before and partly over it. The first is tinted. The cells are half a map's: on a map the
        /// shipped tufts of two cells side by side share no pixel, and which covers which would not show.
        /// </summary>
        private IEnumerator StandTufts()
        {
            yield return _tiles.Stand();
            _tiles.Tilemap.transform.parent.GetComponent<Grid>().cellSize = new Vector3(0.5f, 0.25f, 1f);
            var first = _tiles.FindTile("grass_tuft_a_tile");
            _tiles.Place(first);
            _tiles.Place(first, FarApart);
            _tiles.Tilemap.SetTile(_tiles.Cells[0] + Vector3Int.down, first);
            _tiles.Tilemap.SetTile(_tiles.Cells[1] + Vector3Int.down, _tiles.FindTile("grass_tuft_b_tile"));
            _tiles.Tilemap.SetTile(_tiles.Cells[1] + new Vector3Int(-1, -1, 0), _tiles.FindTile("grass_tuft_c_tile"));
            _tiles.Paint(0, new Color(0.6f, 0.4f, 0.8f, 1f));
            _tiles.Tilemap.transform.parent.position = new Vector3(-90.25f, 80.5f, 0f);
            Assert.That(_tiles.Tilemap.GetComponent<TilemapRenderer>().mode, Is.EqualTo(TilemapRenderer.Mode.Individual), "precondition: as the maps' Decor");
        }

        /// <summary>A copy of the row's grid whose tufts are drawn together, for the row's camera.</summary>
        private MeshRenderer DrawTogether(TuftLayers tufts)
        {
            var copy = _tiles.Track(Object.Instantiate(_tiles.Tilemap.transform.parent.gameObject));
            var map = copy.AddComponent<LocationMap>();
            map.Decor = copy.GetComponentInChildren<Tilemap>();
            // The copy's tiles start with their own colors.
            _tiles.Paint(map.Decor, 0, _tiles.Tilemap.GetColor(_tiles.Cells[0]));
            tufts.Draw(map);
            Assert.That(map.Decor.GetUsedTilesCount(), Is.Zero, "every tuft left Decor");
            var together = copy.GetComponentInChildren<MeshRenderer>();
            _tiles.Show(together.gameObject);
            return together;
        }

        /// <summary>Adds the draw calls of a frame with one picture of the row, with whatever else the frame draws.</summary>
        private IEnumerator CountDraws(Material material, List<long> counts)
        {
            yield return null;
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _tiles.Photograph(material, 1f);
            yield return null;
            counts.Add(draws.LastValue);
        }

        private int CountDifferent(TilePhotographs.Picture wanted, TilePhotographs.Picture drawn)
        {
            // Equals: Color's == lets small differences pass.
            return wanted.Pixels.Where((pixel, i) => !pixel.Equals(drawn.Pixels[i])).Count();
        }
    }
}
