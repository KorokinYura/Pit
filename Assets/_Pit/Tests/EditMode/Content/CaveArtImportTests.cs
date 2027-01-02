using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>The cave's pictures are imported as their manifest says: the sheet of its walls cut into the named pieces, every ground and object its whole texture, each with a tile on the cave's palette.</summary>
    public sealed class CaveArtImportTests
    {
        private const string Folder = "Assets/_Pit/Art/Cave/";
        private const string PalettePath = "Assets/_Pit/Art/Palettes/Cave.prefab";
        /// <summary>What blocks the cells past the floor: the rock drawn there lies flat on Decor.</summary>
        private const string BlockTile = "cave_block_tile";

        [Test]
        public void Walls_CutIntoTheManifestsPieces()
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Folder + (string?)Walls()["file"]).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            var pieces = Walls()["pieces"]!;

            Assert.That(pieces, Is.Not.Empty);
            Assert.That(sprites.Keys, Is.EquivalentTo(pieces.Select(piece => (string?)piece["name"])));
            foreach (var piece in pieces)
            {
                var sprite = sprites[(string)piece["name"]!];
                float[] rect = Numbers(piece["rect"]!);
                Assert.That(sprite.rect, Is.EqualTo(new Rect(rect[0], rect[1], rect[2], rect[3])), sprite.name);
                AssertPivot(sprite, piece);
            }
        }

        [Test]
        public void GroundsAndObjects_TheirWholeTextures()
        {
            var floor = AssetDatabase.LoadAssetAtPath<Tile>("Assets/_Pit/Art/Placeholders/Tiles/floor_tile.asset").sprite;
            foreach (var ground in Entries("ground"))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + (string?)ground.Value);
                Assert.That((sprite.rect, sprite.pivot), Is.EqualTo((floor.rect, floor.pivot)), ground.Name);
            }

            foreach (var entry in Entries("objects"))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + (string?)entry.Value["file"]);
                Assert.That(sprite.rect, Is.EqualTo(new Rect(0f, 0f, (float)entry.Value["w"]!, (float)entry.Value["h"]!)), entry.Name);
                AssertPivot(sprite, entry.Value);
            }
        }

        [Test]
        public void EveryPicture_InTheManifest_ItsPixelsAsDrawn()
        {
            var paths = Directory.GetFiles(Folder, "*.png");
            var files = Entries("ground").Select(ground => (string?)ground.Value).Concat(Entries("objects").Select(entry => (string?)entry.Value["file"])).Append((string?)Walls()["file"]);

            Assert.That(paths.Select(Path.GetFileName), Is.EquivalentTo(files));
            foreach (string path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo((float)Manifest()["pixelsPerUnit"]!), path);
            }
        }

        /// <summary>A piece of the rock lies flat on Decor as the rubble does, so that it never covers a unit; only stalagmites stand. One tile more blocks without a picture.</summary>
        [Test]
        public void Tiles_OneAPicture_TheRockFlat()
        {
            var expected = new Dictionary<string, (string?, MapLayer, bool)> { [BlockTile] = (null, MapLayer.Walls, false) };
            foreach (var ground in Entries("ground"))
            {
                expected.Add(ground.Name + "_tile", (ground.Name, MapLayer.Ground, false));
            }

            foreach (string name in Walls()["pieces"]!.Select(piece => (string)piece["name"]!))
            {
                expected.Add(name + "_tile", (name, MapLayer.Decor, true));
            }

            foreach (var entry in Entries("objects"))
            {
                bool isFlat = (string?)entry.Value["layer"] == "Flat";
                expected.Add(entry.Name + "_tile", (entry.Name, isFlat ? MapLayer.Decor : MapLayer.Walls, isFlat));
            }

            var tiles = Tiles();
            Assert.That(tiles.Select(tile => tile.name), Is.EquivalentTo(expected.Keys));
            foreach (var tile in tiles)
            {
                string? picture = tile.sprite == null ? null : tile.sprite.name;
                Assert.That((picture, tile.Layer, tile.Flat != null), Is.EqualTo(expected[tile.name]), tile.name);
                Assert.That(tile.Flat == null || tile.Flat == tile.sprite, Is.True, $"{tile.name}: nothing of it stands");
            }
        }

        /// <summary>The palette holds every tile, the rock whole, each piece on its cell beside the others, so that it can be stamped.</summary>
        [Test]
        public void Palette_EveryTile_TheRockWhole()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
            Assert.That(palette, Is.Not.Null, PalettePath);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(PalettePath).OfType<GridPalette>().Count(), Is.EqualTo(1), "what the Tile Palette window needs");
            var tilemap = palette.GetComponentInChildren<Tilemap>();
            var painted = new List<(Vector3Int Cell, string Name)>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(cell))
                {
                    painted.Add((cell, tilemap.GetTile(cell).name));
                }
            }

            Assert.That(painted.Select(cell => cell.Name), Is.EquivalentTo(Tiles().Select(tile => tile.name)));
            var ways = Walls()["pieces"]!.Select(piece => painted.Single(cell => cell.Name == piece["name"] + "_tile").Cell - new Vector3Int((int)piece["cell"]![0]!, (int)piece["cell"]![1]!));
            Assert.That(ways.Distinct().Count(), Is.EqualTo(1), "all moved alike from their cells in the manifest");
        }

        private List<MapTile> Tiles()
        {
            return AssetDatabase.FindAssets("t:MapTile", new[] { Folder + "Tiles" }).Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid))).ToList();
        }

        private void AssertPivot(Sprite sprite, JToken entry)
        {
            float[] pivot = Numbers(entry["pivot"]!);
            Assert.That(Vector2.Distance(sprite.pivot, new Vector2(pivot[0], pivot[1])), Is.LessThan(1e-2f), sprite.name);
        }

        private JObject Manifest() => JObject.Parse(File.ReadAllText(Folder + "cave.manifest.json"));

        private JToken Walls() => Manifest()["walls"]!;

        private IEnumerable<JProperty> Entries(string group) => ((JObject)Manifest()[group]!).Properties();

        private float[] Numbers(JToken values) => values.Select(value => (float)value).ToArray();
    }
}
