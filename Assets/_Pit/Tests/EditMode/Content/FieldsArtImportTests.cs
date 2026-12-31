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
    /// <summary>
    /// The fields' art is imported as its manifest says: the empty farms cut into a strip a cell of their front edges, every object
    /// its whole texture, each strip and object with a tile, all of them on the fields' palette.
    /// </summary>
    public sealed class FieldsArtImportTests
    {
        private const string Folder = "Assets/_Pit/Art/Fields/";
        private const string TilesFolder = Folder + "Tiles/";
        private const string PalettePath = "Assets/_Pit/Art/Palettes/Fields.prefab";
        private const string BlockTilePath = "Assets/_Pit/Art/Village/Tiles/building_block_tile.asset";

        [Test]
        public void Buildings_CutIntoTheManifestsStrips()
        {
            Assert.That(Buildings(), Is.Not.Empty);
            foreach (var building in Buildings())
            {
                var sprites = AssetDatabase.LoadAllAssetsAtPath(Folder + (string?)building.Value["sheet"]).OfType<Sprite>().ToDictionary(sprite => sprite.name);
                var strips = building.Value["strips"]!;
                Assert.That(sprites.Keys, Is.EquivalentTo(strips.Select(strip => StripName(building, strip))), building.Name);
                foreach (var strip in strips)
                {
                    var sprite = sprites[StripName(building, strip)];
                    float[] rect = Numbers(strip["rect"]!);
                    Assert.That(sprite.rect, Is.EqualTo(new Rect(rect[0], rect[1], rect[2], rect[3])), sprite.name);
                    AssertPivot(sprite, strip);
                }
            }
        }

        [Test]
        public void Objects_TheirWholeTextures()
        {
            Assert.That(Objects(), Is.Not.Empty);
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
            var files = Buildings().Select(building => (string?)building.Value["sheet"]).Concat(Objects().Select(entry => (string?)entry.Value["file"]));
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

        /// <summary>One tile a strip and an object, on the layer the manifest names (a strip blocks its cell); nobody lives here, so no building has a window.</summary>
        [Test]
        public void Tiles_OneAStripAndAnObject_OnItsLayer()
        {
            var expected = new Dictionary<string, (string, MapLayer)>();
            foreach (var building in Buildings())
            {
                foreach (var strip in building.Value["strips"]!)
                {
                    string name = StripName(building, strip);
                    expected.Add($"{name}_tile", (name, MapLayer.Walls));
                }
            }

            foreach (var entry in Objects())
            {
                expected.Add($"{entry.Name}_tile", (entry.Name, System.Enum.Parse<MapLayer>((string)entry.Value["layer"]!)));
            }

            var tiles = Tiles();
            Assert.That(tiles.Select(tile => tile.name), Is.EquivalentTo(expected.Keys));
            foreach (var tile in tiles)
            {
                Assert.That((tile.sprite.name, tile.Layer), Is.EqualTo(expected[tile.name]), tile.name);
                Assert.That(AssetDatabase.GetAssetPath(tile.sprite), Does.StartWith(Folder), tile.name);
                Assert.That((tile.Building, tile.HoverSprite == null), Is.EqualTo((BuildingKind.None, true)), tile.name);
            }
        }

        /// <summary>The palette holds every tile, and each building whole, its strips on their cells and blocks behind them, so that it can be stamped.</summary>
        [Test]
        public void Palette_EveryTile_TheBuildingsWhole()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
            Assert.That(palette, Is.Not.Null, PalettePath);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(PalettePath).OfType<GridPalette>().Count(), Is.EqualTo(1), "what the Tile Palette window needs");
            var painted = PaintedTiles(palette.GetComponentInChildren<Tilemap>());
            var block = AssetDatabase.LoadAssetAtPath<MapTile>(BlockTilePath);
            Assert.That(painted.Values.Distinct(), Is.EquivalentTo(Tiles().Append(block)));
            foreach (var building in Buildings())
            {
                var strips = building.Value["strips"]!.ToDictionary(strip => CellOf(strip["cell"]!), strip => StripName(building, strip) + "_tile");
                var near = painted.Single(cell => cell.Value.name == strips[Vector3Int.zero]).Key;
                var footprint = CellOf(building.Value["footprint"]!);
                for (int x = 0; x < footprint.x; x++)
                {
                    for (int y = 0; y < footprint.y; y++)
                    {
                        var cell = new Vector3Int(x, y);
                        Assert.That(painted[near + cell].name, Is.EqualTo(strips.TryGetValue(cell, out string strip) ? strip : block.name), $"{building.Name} {cell}");
                    }
                }
            }
        }

        private void AssertPivot(Sprite sprite, JToken entry)
        {
            float[] pivot = Numbers(entry["pivot"]!);
            Assert.That(Vector2.Distance(sprite.pivot, new Vector2(pivot[0], pivot[1])), Is.LessThan(1e-2f), sprite.name);
        }

        private Dictionary<Vector3Int, TileBase> PaintedTiles(Tilemap tilemap)
        {
            var tiles = new Dictionary<Vector3Int, TileBase>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(cell))
                {
                    tiles.Add(cell, tilemap.GetTile(cell));
                }
            }

            return tiles;
        }

        private List<MapTile> Tiles()
        {
            return AssetDatabase.FindAssets("t:MapTile", new[] { TilesFolder.TrimEnd('/') }).Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid))).ToList();
        }

        private JObject Manifest() => JObject.Parse(File.ReadAllText(Folder + "fields.manifest.json"));

        private IEnumerable<JProperty> Buildings() => ((JObject)Manifest()["buildings"]!).Properties();

        private IEnumerable<JProperty> Objects() => ((JObject)Manifest()["objects"]!).Properties();

        private string StripName(JProperty building, JToken strip) => $"{building.Name}_{strip["name"]}";

        private Vector3Int CellOf(JToken values) => new Vector3Int((int)values[0]!, (int)values[1]!);

        private float[] Numbers(JToken values) => values.Select(value => (float)value).ToArray();
    }
}
