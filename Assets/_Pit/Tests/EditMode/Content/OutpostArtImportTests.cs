using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The outpost's art is imported as its manifest says: the palisade and the ruins cut into a piece a cell, every object its whole
    /// texture, each piece with a tile that stands where it was drawn to stand.
    /// </summary>
    public sealed class OutpostArtImportTests
    {
        private const string Folder = "Assets/_Pit/Art/Outpost/";
        private const string TilesFolder = Folder + "Tiles/";
        // A unit, not a part of the map.
        private const string Dummy = "dummy";
        private readonly string[] _sheets = { "palisade", "ruins" };

        [Test]
        public void Sheets_CutAsTheManifestSays()
        {
            foreach (string sheet in _sheets)
            {
                var sprites = AssetDatabase.LoadAllAssetsAtPath(Folder + sheet + ".png").OfType<Sprite>().ToDictionary(sprite => sprite.name);
                var pieces = Manifest()[sheet]!["pieces"]!;
                Assert.That(sprites.Keys, Is.EquivalentTo(pieces.Select(piece => (string?)piece["name"])), sheet);
                foreach (var piece in pieces)
                {
                    var sprite = sprites[(string)piece["name"]!];
                    float[] rect = Numbers(piece["rect"]!);
                    Assert.That(sprite.rect, Is.EqualTo(new Rect(rect[0], rect[1], rect[2], rect[3])), sprite.name);
                    AssertPivot(sprite, piece);
                }
            }
        }

        [Test]
        public void Objects_TheirWholeTextures()
        {
            foreach (var entry in Objects())
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + (string?)entry.Value["file"]);
                Assert.That(sprite, Is.Not.Null, entry.Name);
                Assert.That(sprite.rect, Is.EqualTo(new Rect(0f, 0f, (float)entry.Value["w"]!, (float)entry.Value["h"]!)), entry.Name);
                AssertPivot(sprite, entry.Value);
            }
        }

        [Test]
        public void EveryPicture_InTheManifest_ItsPixelsAsDrawn()
        {
            var paths = Directory.GetFiles(Folder, "*.png");
            var files = _sheets.Select(sheet => (string?)Manifest()[sheet]!["file"]).Concat(Objects().Select(entry => (string?)entry.Value["file"]));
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

        /// <summary>One tile a piece and an object, on the layer the manifest names (a sheet's piece blocks its cell); the fire's frames share one.</summary>
        [Test]
        public void Tiles_OneAPiece_OnItsLayer()
        {
            var expected = new Dictionary<string, (string, MapLayer)>();
            foreach (var piece in _sheets.SelectMany(sheet => Manifest()[sheet]!["pieces"]!))
            {
                expected.Add($"{piece["name"]}_tile", ((string)piece["name"]!, MapLayer.Walls));
            }

            foreach (var entry in Objects().Where(entry => entry.Name != Dummy && !entry.Name.StartsWith("campfire_")))
            {
                expected.Add($"{entry.Name}_tile", (entry.Name, System.Enum.Parse<MapLayer>((string)entry.Value["layer"]!)));
            }

            expected.Add("campfire_tile", ("campfire_00", MapLayer.Walls));
            var tiles = AssetDatabase.FindAssets("t:MapTile", new[] { TilesFolder.TrimEnd('/') }).Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid))).ToList();
            Assert.That(tiles.Select(tile => tile.name), Is.EquivalentTo(expected.Keys));
            foreach (var tile in tiles)
            {
                Assert.That((tile.sprite.name, tile.Layer), Is.EqualTo(expected[tile.name]), tile.name);
                Assert.That(AssetDatabase.GetAssetPath(tile.sprite), Does.StartWith(Folder), tile.name);
            }
        }

        /// <summary>The fire burns: every frame of it that the manifest has, in its order.</summary>
        [Test]
        public void Campfire_PlaysItsEightFrames()
        {
            var campfire = AssetDatabase.LoadAssetAtPath<AnimatedMapTile>(TilesFolder + "campfire_tile.asset");

            Assert.That(campfire.Frames.Select(frame => frame.name), Is.EqualTo(Enumerable.Range(0, 8).Select(i => $"campfire_{i:00}")));
            Assert.That(campfire.Frames.Select(frame => frame.name), Is.EquivalentTo(Objects().Select(entry => entry.Name).Where(name => name.StartsWith("campfire_"))));
            Assert.That(campfire.FrameRate, Is.EqualTo(10f));
        }

        private void AssertPivot(Sprite sprite, JToken entry)
        {
            float[] pivot = Numbers(entry["pivot"]!);
            Assert.That(Vector2.Distance(sprite.pivot, new Vector2(pivot[0], pivot[1])), Is.LessThan(1e-2f), sprite.name);
        }

        private JObject Manifest() => JObject.Parse(File.ReadAllText(Folder + "outpost.manifest.json"));

        private IEnumerable<JProperty> Objects() => ((JObject)Manifest()["objects"]!).Properties();

        private float[] Numbers(JToken values) => values.Select(value => (float)value).ToArray();
    }
}
