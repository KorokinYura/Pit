using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Content
{
    /// <summary>The cave's pictures are imported as their manifest says: the sheet of its walls cut into the named pieces, every ground and object its whole texture.</summary>
    public sealed class CaveArtImportTests
    {
        private const string Folder = "Assets/_Pit/Art/Cave/";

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
            var floor = AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.Tile>("Assets/_Pit/Art/Placeholders/Tiles/floor_tile.asset").sprite;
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
