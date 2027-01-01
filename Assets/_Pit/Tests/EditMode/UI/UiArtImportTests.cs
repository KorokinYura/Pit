using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.DevTools;
using Pit.Tests.Support;
using Pit.UI;
using TMPro;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;

namespace Pit.Tests.UI
{
    /// <summary>The UI art is imported as its manifest says: sharp pixels at the canvas's scale, 9-slice borders, one atlas, one pixel font.</summary>
    public sealed class UiArtImportTests
    {
        /// <summary>The canvas's reference pixels per unit; MainSceneTests holds the canvas to the same number.</summary>
        public const float PixelsPerUnit = 32f;

        private const string ArtRoot = "Assets/_Pit/Art";
        private const string UiFolder = ArtRoot + "/UI";
        private const string IconsFolder = ArtRoot + "/Icons";
        private const string FontFolder = UiFolder + "/Fonts";
        private const string ManifestPath = UiFolder + "/ui.manifest.json";
        private const string AtlasPath = UiFolder + "/UiAtlas.spriteatlasv2";
        private const string LicensePath = FontFolder + "/LICENSE.md";
        private const string ConfigPath = "Assets/_Pit/Presentation/UiConfig.asset";
        private const char FirstCapital = 'А';
        private const char LastSmall = 'я';
        private const char CapitalIo = 'Ё';
        private const char SmallIo = 'ё';

        [Test]
        public void UiSprites_PointFilter_NoCompression_NoMips_PpuMatchesCanvas()
        {
            var entries = Entries();
            Assert.That(SpritePaths(), Is.EquivalentTo(entries.Select(PathOf)), "the manifest lists every sprite");
            foreach (var entry in entries)
            {
                string path = PathOf(entry);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(PixelsPerUnit), path);

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                var size = VectorOf(entry["size"]!);
                Assert.That(sprite.rect.size, Is.EqualTo(size), path);
                Assert.That(sprite.pivot, Is.EqualTo(VectorOf(entry["pivot"]!) * size), path);
            }
        }

        [Test]
        public void NineSliceSprites_HaveBorders()
        {
            int sliced = 0;
            foreach (var entry in Entries())
            {
                var border = entry["border"];
                if (border == null)
                {
                    continue;
                }

                var expected = new Vector4((float)border["left"]!, (float)border["bottom"]!, (float)border["right"]!, (float)border["top"]!);
                Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(PathOf(entry)).border, Is.EqualTo(expected), PathOf(entry));
                sliced += expected == Vector4.zero ? 0 : 1;
            }

            Assert.That(sliced, Is.GreaterThan(0));
        }

        [Test]
        public void UiAtlas_PacksUiAndIcons_IncludedInBuild()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            Assert.That(atlas, Is.Not.Null, "the UI atlas ships");
            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(AtlasPath);
            Assert.That(importer.includeInBuild, Is.True, "packed into players");
            Assert.That(importer.textureSettings.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureSettings.generateMipMaps, Is.False);
            Assert.That(importer.GetPlatformSettings("DefaultTexturePlatform").textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            Assert.That(importer.packingSettings.enableRotation, Is.False, "a rotated sprite breaks in a UI Image");
            Assert.That(importer.packingSettings.enableTightPacking, Is.False, "a tightly packed sprite shows its neighbours in a UI Image");
            Assert.That(atlas.GetPackables().Select(AssetDatabase.GetAssetPath), Is.EquivalentTo(new[] { UiFolder, IconsFolder }));
            foreach (string path in SpritePaths())
            {
                Assert.That(atlas.CanBindTo(AssetDatabase.LoadAssetAtPath<Sprite>(path)), Is.True, path);
            }
        }

        [Test]
        public void Font_HasLicenseFile_AndCyrillic()
        {
            Assert.That(File.Exists(LicensePath), Is.True, "the font's license ships next to it");
            var config = AssetDatabase.LoadAssetAtPath<UiConfig>(ConfigPath);
            Assert.That(config, Is.Not.Null);
            var font = config.Font;
            Assert.That(font, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(font), Does.StartWith(FontFolder + "/"));

            Assert.That(font.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static));
            Assert.That(font.atlasRenderMode, Is.EqualTo(GlyphRenderMode.RASTER), "a bitmap, not an SDF");
            Assert.That(font.atlasTextures, Has.Length.EqualTo(1));
            Assert.That(font.atlasTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(config.TextSize, Is.GreaterThan(0));
            Assert.That(config.TextSize % font.faceInfo.pointSize, Is.Zero, "texts are drawn at the native size or a whole multiple");
            for (char character = ' '; character <= '~'; character++)
            {
                Assert.That(font.HasCharacter(character), Is.True, $"'{character}'");
            }

            for (char letter = FirstCapital; letter <= LastSmall; letter++)
            {
                Assert.That(font.HasCharacter(letter), Is.True, $"'{letter}'");
            }

            Assert.That(font.HasCharacter(CapitalIo), Is.True);
            Assert.That(font.HasCharacter(SmallIo), Is.True);

            var alphas = font.atlasTexture.GetPixels32().Select(pixel => pixel.a).Distinct();
            Assert.That(alphas, Is.EquivalentTo(new byte[] { 0, 255 }), "drawn, and without antialiasing");
        }

        /// <summary>Version 13 (M4c), as v15 keeps it: the stash block as v12 and the shop with lists; the sprites they name are imported, list_arrow with them.</summary>
        [Test]
        public void Manifest_V13_StashAndShopWithLists()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(13));
            var stash = manifest["stash"]!;
            Assert.That(new[] { (int)stash["w"]!, (int)stash["h"]!, (int)stash["columns"]!, (int)stash["rows"]! }, Is.EqualTo(new[] { 376, 411, 9, 9 }));
            Assert.That(new[] { (float)stash["firstPlace"]!["x"]!, (float)stash["firstPlace"]!["y"]! }, Is.EqualTo(new[] { 136f, 24f }));
            Assert.That(stash["sort"]!["labels"]!.Select(label => (string)label!), Is.EqualTo(new[] { "Kind", "Rank", "Rarity", "Name" }));
            Assert.That((float)stash["grid"]!["pitch"]!, Is.EqualTo(38f));
            Assert.That((string)stash["enhancement"]!["title"]!, Is.EqualTo("Enhance: Stash"));
            var shop = manifest["shop"]!;
            Assert.That(new[] { (int)shop["w"]!, (int)shop["h"]! }, Is.EqualTo(new[] { 460, 417 }), "v14: a row taller; v15: wider by the list's bar");
            Assert.That(shop["tabs"]!["labels"]!.Select(label => (string)label!), Is.EqualTo(new[] { "Buy", "Sell", "Buyback" }));
            var grid = shop["grid"]!;
            var list = shop["list"]!;
            Assert.That(new[] { (int)grid["columns"]!, (int)grid["rows"]!, (int)grid["pitch"]! }, Is.EqualTo(new[] { 6, 7, 38 }));
            Assert.That(new[] { (int)list["columns"]!, (int)list["rows"]!, (int)list["pitch"]! }, Is.EqualTo(new[] { 4, 7, 38 }));
            Assert.That(shop["row"], Is.Null, "no rows any more");
            Assert.That(shop["header"], Is.Null, "no rank headers");
            var named = new[] { stash["search"]!["icon"]!["sprite"]!, shop["search"]!["icon"]!["sprite"]!, stash["grid"]!["sprite"]!, shop["arrow"]!["sprite"]!, shop["body"]!["sprite"]!, shop["gold"]!["sprite"]!, shop["gold"]!["icon"]!["sprite"]!, shop["total"]!["icon"]!["sprite"]! }.Select(name => (string)name!);
            named = named.Concat(new[] { stash["sort"]!["sprites"]!, stash["search"]!["sprites"]!, shop["tabs"]!["sprites"]!, shop["into"]!["sprites"]!, shop["confirm"]!["sprites"]!, shop["reset"]!["sprites"]! }.SelectMany(names => names.Select(name => (string)name!)));
            AssertImported(manifest, named);
            Assert.That((string)shop["arrow"]!["sprite"]!, Is.EqualTo("list_arrow"));
        }

        /// <summary>
        /// Version 14 (M4d): the shop's filter row right under the tabs, the search row under it on Buy and Sell, the
        /// categories in ItemCategories.Row's order with their names, the filter's sprites imported.
        /// </summary>
        [Test]
        public void Manifest_V14_ShopFilter()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(14));
            var shop = manifest["shop"]!;
            var filter = shop["filter"]!;
            var search = shop["search"]!;
            Assert.That(new[] { (int)filter["x"]!, (int)filter["y"]!, (int)filter["w"]!, (int)filter["h"]!, (int)filter["pitch"]! }, Is.EqualTo(new[] { 4, 19, 22, 22, 24 }));
            Assert.That((int)filter["y"]!, Is.EqualTo((int)shop["tabs"]!["h"]! + 3), "right under the tabs");
            Assert.That((int)search["y"]!, Is.EqualTo(43), "the search row under the filter row");
            Assert.That((int)search["y"]!, Is.EqualTo((int)filter["y"]! + (int)filter["h"]! + 2));
            Assert.That(search["tabs"]!.Select(tab => (string)tab!), Is.EqualTo(new[] { "buy", "sell" }), "v3: Buy has the search too");
            Assert.That(filter["tabs"]!.Select(tab => (string)tab!), Is.EqualTo(new[] { "buy", "sell" }));
            var categories = filter["categories"]!.ToList();
            var row = new Pit.UI.Common.ItemCategories(new Pit.Presentation.ContentAssetIndex(new Pit.Tests.Support.ShippedContent().LoadCatalog())).Row;
            Assert.That(categories, Has.Count.EqualTo(row.Count));
            Assert.That(categories.Select(category => (string)category["name"]!), Is.EqualTo(new[] { "All", "Weapons", "Armor", "Jewelry", "Consumables", "Scrolls, books", "Materials", "Other" }));
            Assert.That((string)categories.Last()["name"]!, Is.EqualTo("Other"), "Other last");
            Assert.That(row.Last(), Is.EqualTo(Pit.UI.Common.ItemCategory.Other));
            var glyph = filter["glyph"]!;
            Assert.That(new[] { (int)glyph["x"]!, (int)glyph["y"]!, (int)glyph["w"]!, (int)glyph["h"]! }, Is.EqualTo(new[] { 3, 3, 16, 16 }));
            Assert.That(new[] { (string)glyph["tint"]!["plain"]!, (string)glyph["tint"]!["chosen"]! }, Is.EqualTo(new[] { "text", "digits" }));
            var label = filter["label"]!;
            Assert.That(new[] { (int)label["x"]!, (int)label["y"]!, (int)label["w"]! }, Is.EqualTo(new[] { 198, 24, 72 }));
            string widest = (string)label["widest"]!;
            Assert.That(widest, Is.EqualTo("Scrolls, books"));
            Assert.That(widest.Length, Is.EqualTo(categories.Max(category => ((string)category["name"]!).Length)), "the widest of the names");
            var empty = shop["grid"]!["empty"]!;
            var texts = empty["texts"]!.Children<JProperty>().SelectMany(tab => tab.Value.Select(text => (string)text!)).ToList();
            Assert.That(texts, Has.Member("Nothing in this category."));
            Assert.That(((string)empty["widest"]!).Length, Is.EqualTo(texts.Max(text => text.Length)), "grid.empty.widest the widest of its texts");
            var named = categories.Select(category => (string)category["sprite"]!).Concat(filter["sprites"]!.Select(name => (string)name!)).ToList();
            Assert.That(named, Has.Count.EqualTo(11));
            AssertImported(manifest, named);
        }

        /// <summary>
        /// Version 15 (M4e): the shop's list gets the left grid's scroll bar from the kit's own sprites, the window wider by it;
        /// the list's capacity is config now (UiConfig.ShopListCapacity), so the manifest has none; the count's widest is the
        /// largest the config allows.
        /// </summary>
        [Test]
        public void Manifest_V15_ShopListScroll()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(15));
            var shop = manifest["shop"]!;
            var list = shop["list"]!;
            var grid = shop["grid"]!;
            Assert.That((int)shop["w"]!, Is.EqualTo(460));
            Assert.That(list["capacity"], Is.Null, "the capacity is config");
            var bar = list["scrollBar"]!;
            Assert.That(new[] { (int)bar["x"]!, (int)bar["y"]!, (int)bar["w"]!, (int)bar["h"]! }, Is.EqualTo(new[] { 156, 4, 12, 266 }));
            var gridBar = grid["scrollBar"]!;
            Assert.That(((int)bar["w"]!, (int)bar["h"]!), Is.EqualTo(((int)gridBar["w"]!, (int)gridBar["h"]!)), "the left grid's bar");
            Assert.That((int)bar["x"]! - (int)list["columns"]! * (int)list["pitch"]! - (int)list["slotInset"]!, Is.EqualTo((int)gridBar["x"]! - (int)grid["columns"]! * (int)grid["pitch"]! - (int)grid["slotInset"]!), "as far right of its last column");
            Assert.That((int)list["w"]!, Is.EqualTo((int)bar["x"]! + (int)bar["w"]! + (int)list["slotInset"]!));
            Assert.That((string)shop["count"]!["widest"]!, Is.EqualTo("999/999"));
            Assert.That((int)shop["count"]!["x"]! + (int)shop["count"]!["w"]!, Is.EqualTo((int)list["x"]! + (int)bar["x"]! + (int)bar["w"]!), "the count's right edge on the bar's");
            AssertImported(manifest, new[] { "scroll_track", "scroll_thumb" });
        }

        /// <summary>
        /// Version 16 (M5 Task 20a): the quests and forge windows' blocks, the group panel's third header button with its
        /// mark, and every new sprite imported as the kit's are (Simple, no border).
        /// </summary>
        [Test]
        public void Manifest_V16_QuestsForgeAndQuestsButton()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(16));
            var quests = manifest["quests"]!;
            Assert.That(((int)quests["w"]!, (int)quests["h"]!), Is.EqualTo((436, 286)));
            Assert.That(((string)quests["firstPlace"]!["anchor"]!, (int)quests["firstPlace"]!["y"]!), Is.EqualTo(("right", 22)));
            Assert.That(quests["tabs"]!["labels"]!.Select(label => (string)label!), Is.EqualTo(new[] { "Taken", "Available", "Completed" }));
            Assert.That((int)quests["list"]!["rows"]!, Is.EqualTo(11));
            Assert.That((int)quests["details"]!["scroll"]!["step"]!, Is.EqualTo(12));
            Assert.That(quests["buttons"]!["taken"]!.Select(label => (string)label!), Is.EqualTo(new[] { "Abandon", "Claim" }));
            Assert.That(manifest["forge"], Is.Not.Null);
            var header = manifest["groupPanel"]!["header"]!;
            Assert.That(header["buttons"]!.Select(button => (string)button!), Is.EqualTo(new[] { "hub", "groups", "quests", "wiki" }));
            Assert.That((string)header["mark"]!["sprite"]!, Is.EqualTo("quest_ready"));
            var added = new[]
            {
                "button_quests", "button_quests_hover", "button_quests_pressed", "button_quests_disabled", "quest_ready", "reward_gold",
                "reward_characters", "slot_big", "slot_big_back", "forge_backdrop", "count_up", "count_up_hover", "count_up_pressed",
                "count_up_disabled", "count_down", "count_down_hover", "count_down_pressed", "count_down_disabled",
            };
            AssertImported(manifest, added);
            foreach (string name in added)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/UI/{name}.png");
                Assert.That(sprite.border, Is.EqualTo(Vector4.zero), name);
                var entry = manifest["sprites"]!.Single(item => (string)item["name"]! == name);
                Assert.That(new[] { sprite.rect.width, sprite.rect.height }, Is.EqualTo(new[] { (float)entry["size"]![0]!, (float)entry["size"]![1]! }), name);
            }
        }

        /// <summary>Version 17 (M5b, Task 21a): the tavern window's block, and its sprites imported whole, unsliced.</summary>
        [Test]
        public void Manifest_V17_Tavern()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(17));
            var tavern = manifest["tavern"]!;
            Assert.That(((int)tavern["w"]!, (int)tavern["h"]!), Is.EqualTo((520, 344)));
            Assert.That(tavern["tabs"]!["labels"]!.Select(label => (string)label!), Is.EqualTo(new[] { "Hire", "Appearance" }), "decision 55: the second tab's label");
            Assert.That((int)tavern["portrait"]!["scale"]!, Is.EqualTo(2));
            var added = new[]
            {
                "tavern_backdrop", "pick_left", "pick_left_hover", "pick_left_pressed", "pick_left_disabled", "pick_right",
                "pick_right_hover", "pick_right_pressed", "pick_right_disabled", "button_die", "button_die_hover",
                "button_die_pressed", "button_die_disabled", "swatch", "swatch_hover", "swatch_selected", "swatch_fill",
            };
            AssertImported(manifest, added);
            foreach (string name in added)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/UI/{name}.png");
                Assert.That(sprite.border, Is.EqualTo(Vector4.zero), name);
                var entry = manifest["sprites"]!.Single(item => (string)item["name"]! == name);
                Assert.That(new[] { sprite.rect.width, sprite.rect.height }, Is.EqualTo(new[] { (float)entry["size"]![0]!, (float)entry["size"]![1]! }), name);
            }
        }

        /// <summary>
        /// Version 18 (M5c, Task 23a): the settings window's and the save message's blocks, the top bar's gear, the path
        /// line; the checkbox and the category pointer imported as the kit's sprites, the path's goal ring as a map sprite.
        /// </summary>
        [Test]
        public void Manifest_V18_SettingsMessageAndPathGoal()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(18));
            var settings = manifest["settings"]!;
            Assert.That(((int)settings["w"]!, (int)settings["h"]!), Is.EqualTo((440, 302)));
            Assert.That(settings["categories"]!["labels"]!.Select(label => (string)label!), Is.EqualTo(new[] { "Display", "Screen", "Game" }));
            Assert.That((string)manifest["message"]!["title"]!, Is.EqualTo("Saved game"));
            Assert.That(((int)manifest["topBar"]!["gear"]!["x"]!, (int)manifest["topBar"]!["gear"]!["w"]!), Is.EqualTo((140, 12)));
            Assert.That(manifest["pathLine"], Is.Not.Null);
            var added = new[]
            {
                "checkbox", "checkbox_hover", "checkbox_disabled", "checkbox_on", "checkbox_on_hover", "checkbox_on_disabled",
                "category_pointer",
            };
            AssertImported(manifest, added);
            Assert.That(settings["line"]!["switch"]!["box"]!["sprites"]!.Select(name => (string)name!), Is.EquivalentTo(added.Take(6)));
            foreach (string name in added)
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/UI/{name}.png").border, Is.EqualTo(Vector4.zero), name);
            }

            var goal = manifest["mapSprites"]!["path_goal"]!;
            string path = $"{ArtRoot}/{goal["file"]}";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single), path);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
            Assert.That(importer.mipmapEnabled, Is.False, path);
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo((float)goal["pixelsPerUnit"]!), path);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var size = VectorOf(goal["size"]!);
            Assert.That(sprite.rect.size, Is.EqualTo(size), path);
            Assert.That(sprite.pivot, Is.EqualTo(VectorOf(goal["pivot"]!) * size), path);
        }

        /// <summary>
        /// Version 19 (M5d, Task 25a): the Debug window's block and the wrench, drawn as the hub button (no disabled look: it
        /// is never off); the dev tools list no more rejections than the window has rows, nor more speeds than it has room for.
        /// </summary>
        [Test]
        public void Manifest_V19_DebugWindowAndWrench()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(19));
            var debug = manifest["debug"]!;
            Assert.That(((int)debug["w"]!, (int)debug["h"]!), Is.EqualTo((512, 352)), "352 tall since the character's mana line");
            Assert.That((string)debug["title"]!, Is.EqualTo("Debug"));
            var wrench = manifest["groupPanel"]!["header"]!["tool"]!["sprites"]!.Select(name => (string)name!).ToArray();
            Assert.That(wrench, Is.EqualTo(new[] { "button_debug", "button_debug_hover", "button_debug_pressed" }));
            AssertImported(manifest, wrench);
            var hub = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/button_hub.png");
            foreach (string name in wrench)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/{name}.png");
                Assert.That((sprite.rect.size, sprite.border), Is.EqualTo((hub.rect.size, hub.border)), name);
            }

            var config = AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath);
            Assert.That(config.RejectionCount, Is.InRange(1, (int)debug["left"]!["rejections"]!["rows"]!));
            var speeds = debug["left"]!["speed"]!["buttons"]!;
            Assert.That((int)speeds["x"]! + (config.Speeds.Length - 1) * (int)speeds["pitch"]! + (int)speeds["w"]!, Is.LessThanOrEqualTo((int)debug["left"]!["w"]!));
            var view = config.DebugWindowPrefab.GetComponent<DebugView>();
            var grid = debug["right"]!["grid"]!;
            Assert.That((view.ItemColumns, view.ItemRows, view.SlotPitch), Is.EqualTo(((int)grid["columns"]!, (int)grid["rows"]!, (float)grid["pitch"]!)));
            var bag = debug["right"]!["bag"]!;
            Assert.That((view.BagRows, view.BagPitch), Is.EqualTo(((int)bag["rows"]!, (float)bag["row"]!["pitch"]!)));
        }

        /// <summary>Version 11 (M3c, Yura's variant c of the top bar): the blocks this milestone reads, and the sprites they name are imported.</summary>
        [Test]
        public void Manifest_V11_TopBarAndSkillsTabs()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(11));
            var top = manifest["topBar"]!;
            Assert.That((string)top["anchor"]!, Is.EqualTo("top center"));
            Assert.That(new[] { (float)top["w"]!, (float)top["h"]! }, Is.EqualTo(new[] { 160f, 20f }), "v18: 160 wide with the settings gear");
            Assert.That(manifest["groupPanel"]!["header"]!["gold"], Is.Null, "the gold left the panel's header");
            Assert.That((int)manifest["skills"]!["h"]!, Is.EqualTo(401));
            Assert.That(manifest["skills"]!["tabs"], Is.Not.Null);
            Assert.That(manifest["skills"]!["grid"], Is.Not.Null);
            var named = new[] { top["sprite"]!, top["gold"]!["icon"]!["sprite"]!, top["characters"]!["icon"]!["sprite"]!, manifest["skills"]!["grid"]!["header"]!["line"]!["sprite"]! }.Select(name => (string)name!);
            named = named.Concat(manifest["skills"]!["tabs"]!["sprites"]!.Select(name => (string)name!));
            AssertImported(manifest, named);
            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{manifest["icons"]!["skills"]!["dual_wield"]!["file"]}"), Is.Not.Null, "Dual wield's icon");
        }

        /// <summary>
        /// Version 32 (the wiki): its button's four looks, drawn as the quests button, the small slot with its back inside it,
        /// and every sprite the wiki's block names imported.
        /// </summary>
        [Test]
        public void Manifest_V32_WikiButtonAndSmallSlot()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            Assert.That((int)manifest["version"]!, Is.GreaterThanOrEqualTo(32));
            var looks = new[] { "button_wiki", "button_wiki_hover", "button_wiki_pressed", "button_wiki_disabled" };
            AssertImported(manifest, looks);
            var quests = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/button_quests.png");
            foreach (string name in looks)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/{name}.png");
                Assert.That((sprite.rect.size, sprite.border), Is.EqualTo((quests.rect.size, quests.border)), name);
            }

            var wiki = (JObject)manifest["wiki"]!;
            var named = wiki.Descendants().OfType<JProperty>()
                .Where(property => property.Name is "sprite" or "sprites" or "back")
                .SelectMany(property => property.Value is JArray names ? names.AsEnumerable() : new[] { property.Value })
                .Where(value => value.Type == JTokenType.String)
                .Select(value => (string)value!)
                .ToList();
            Assert.That(named, Is.SupersetOf(new[] { "slot_small", "slot_small_back" }));
            AssertImported(manifest, named);

            var slot = wiki["slot"]!;
            var frame = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/slot_small.png");
            var back = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/slot_small_back.png");
            var size = new Vector2((float)slot["w"]!, (float)slot["h"]!);
            var inset = new Vector2((float)slot["back"]!["x"]!, (float)slot["back"]!["y"]!);
            Assert.That(frame.rect.size, Is.EqualTo(size), "the slot the block places");
            Assert.That(back.rect.size, Is.EqualTo(size - (2f * inset)), "the back centered in it");
        }

        /// <summary>Every named sprite is in the manifest's list and imported as a sprite.</summary>
        private void AssertImported(JObject manifest, IEnumerable<string> named)
        {
            var sprites = manifest["sprites"]!.ToDictionary(sprite => (string)sprite["name"]!, PathOf);
            foreach (string name in named)
            {
                Assert.That(sprites.ContainsKey(name), Is.True, name);
                Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(sprites[name]), Is.Not.Null, name);
            }
        }

        private List<JToken> Entries()
        {
            var manifest = JObject.Parse(File.ReadAllText(ManifestPath));
            var entries = manifest["sprites"]!.ToList();
            entries.AddRange(manifest["icons"]!["items"]!.Children<JProperty>().Select(icon => icon.Value));
            entries.AddRange(manifest["icons"]!["skills"]!.Children<JProperty>().Select(icon => icon.Value));
            entries.AddRange(manifest["icons"]!["effects"]!.Children<JProperty>().Select(icon => icon.Value));
            entries.AddRange(manifest["icons"]!["classes"]!.Children<JProperty>().Select(icon => icon.Value));
            return entries;
        }

        private string PathOf(JToken entry)
        {
            return $"{ArtRoot}/{entry["file"]}";
        }

        private Vector2 VectorOf(JToken pair)
        {
            return new Vector2((float)pair[0]!, (float)pair[1]!);
        }

        private IEnumerable<string> SpritePaths()
        {
            return AssetDatabase.FindAssets("t:Texture2D", new[] { UiFolder, IconsFolder }).Select(AssetDatabase.GUIDToAssetPath).Where(path => path.EndsWith(".png")).Distinct();
        }
    }
}
