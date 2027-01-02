using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped looks: complete for every class and enemy, the enemies cut from their sheets; only the fallback stays a
    /// placeholder. What people are drawn with (bodies, hair, beards, gear, the villagers' clothes): <see cref="PeopleLooksTests"/>.
    /// </summary>
    public sealed class LooksTests
    {
        private const string PresentationConfigPath = ShippedPresentation.ConfigPath;
        private const string PlaceholderFolder = "Assets/_Pit/Art/Placeholders/Units/";
        private const string EnemiesFolder = "Assets/_Pit/Art/Enemies/";
        private const string EnemiesManifest = "enemies.manifest.json";
        private const string SoldiersFolder = "Assets/_Pit/Art/Soldiers/";
        private const string SoldiersManifest = "soldiers.manifest.json";
        private const string FolkFolder = "Assets/_Pit/Art/Folk/";
        private const string FolkManifest = "folk.manifest.json";
        /// <summary>Ends the key of a soldier across the road, drawn as the one at the gate.</summary>
        private const string Road = "_road";
        private const string AtlasPath = "Assets/_Pit/Art/Placeholders/UnitsAtlas.spriteatlasv2";
        private const string ArtFolder = "Assets/_Pit/Art/";
        private const string ProjectilesFolder = ArtFolder + "Projectiles";
        private const float FallbackPixelsPerUnit = 128f;
        private readonly string[] _beasts = { "rat", "big_rat", "rat_king", "viper", "fox", "wolf", "wild_dog", "young_boar", "boar", "spider", "bear", "pack_leader" };
        private readonly string[] _soldiers = { "soldier", "soldier_shield", "soldier_archer", "soldier_knight", "sergeant_bruna" };
        private readonly string[] _folk = { "marta", "hask" };
        // The sheets each enemy is drawn from, its Look's first and its OtherLooks' in their order.
        private readonly Dictionary<string, string[]> _enemySheets = new Dictionary<string, string[]>
        {
            ["rat"] = new[] { "rat" }, ["rat_king"] = new[] { "rat_king" }, ["wolf"] = new[] { "wolf" },
            ["big_rat"] = new[] { "big_rat" }, ["viper"] = new[] { "viper" }, ["fox"] = new[] { "fox" },
            ["wild_dog"] = new[] { "wild_dog" }, ["young_boar"] = new[] { "young_boar" }, ["boar"] = new[] { "boar" },
            ["bandit"] = new[] { "bandit", "bandit_shaved", "bandit_bandana" }, ["bandit_archer"] = new[] { "bandit_archer" },
            ["spider"] = new[] { "spider" }, ["bear"] = new[] { "bear" }, ["looter"] = new[] { "looter", "looter_surcoat", "looter_sack" },
            ["pack_leader"] = new[] { "pack_leader" },
        };

        [Test]
        public void EveryShippedClassAndEnemy_HasCompleteLook()
        {
            var looks = ShippedLooks();

            Assert.That(looks, Is.Not.Empty);
            foreach (var (name, look, _) in looks)
            {
                AssertComplete(look, name);
            }
        }

        /// <summary>
        /// The light over a dead member lasts as long as it takes to get up, and every body a character can have is up in that
        /// time: its die clip, played backward, isn't longer.
        /// </summary>
        [Test]
        public void Rise_LightAndDieClips_FitItsTime()
        {
            using var subscene = new SimulationSubscene();
            var config = subscene.Find<SimConfigAuthoring>();
            float riseSeconds = (float)config.RiseTicks / config.TicksPerSecond;
            var appearance = ShippedAppearance();
            var bodies = Bodies(appearance);
            bodies.AddRange(new ShippedContent().LoadCatalog().Assets.OfType<ClassAsset>().Select(characterClass => characterClass.Look));

            Assert.That(SecondsOf(new ShippedPresentation().LoadConfig().HitEffects.Rise), Is.EqualTo(riseSeconds).Within(1e-4f));
            Assert.That(bodies.Select(body => SecondsOf(body.Die)), Is.All.LessThanOrEqualTo(riseSeconds));
        }

        [Test]
        public void ShippedFallbackLook_IsComplete()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);

            AssertComplete(config.FallbackLook, "FallbackLook");
            Assert.That(config.MoveThreshold, Is.GreaterThan(0f));
            Assert.That(config.StopThreshold, Is.InRange(0f, config.MoveThreshold), "walking keeps going at a lower speed than it starts at");
            Assert.That(config.FacingDeadZone, Is.InRange(0f, 0.5f));
        }

        /// <summary>
        /// Every shipped look has a shadow width, the fallback too (a forgotten one is 0, no shadow). The looks of the mock
        /// Yura approved (2026-12-21) have its widths in map art pixels: a humanoid's 30, the rat's 34, the wolf's 46, and
        /// the rat king's in proportion to the rat's (34 times their drawn widths' ratio, to the nearest pixel).
        /// </summary>
        [Test]
        public void ShippedLooks_ShadowWidths_AsInTheMock()
        {
            const float mapPixelsPerUnit = 64f;
            var mock = new Dictionary<string, float>
            {
                ["warrior"] = 30f, ["bandit"] = 30f, ["bandit_archer"] = 30f, ["rat"] = 34f, ["wolf"] = 46f, ["rat_king"] = 65f,
            };
            var appearance = ShippedAppearance();
            var looks = ShippedLooks();
            looks.Add(("fallback", new ShippedPresentation().LoadConfig().FallbackLook, -1f));

            Assert.That(looks.Select(look => look.Name), Is.SupersetOf(mock.Keys));
            foreach (var (name, look, _) in looks)
            {
                Assert.That(look.ShadowWidth, Is.GreaterThan(0f), $"{name}: a shadow width");
                if (mock.TryGetValue(name, out float pixels))
                {
                    Assert.That(look.ShadowWidth * mapPixelsPerUnit, Is.EqualTo(pixels).Within(1e-3f), $"{name}: the mock's width");
                }
            }

            Assert.That(Bodies(appearance).Select(body => body.ShadowWidth * mapPixelsPerUnit), Is.All.EqualTo(30f).Within(1e-3f), "both bodies with every set");
        }

        /// <summary>
        /// Every shipped weapon names the trail its swing leaves: a one-handed one the blade's, every two-handed one the wide
        /// one, but a bow none: it is shot, not swung. Nothing else that is worn has one.
        /// </summary>
        [Test]
        public void ShippedGear_WeaponsNameTheirTrail()
        {
            var items = ShippedMainSlotItems();
            Assert.That(items.Select(item => item.Equipment), Is.SupersetOf(new[] { EquipmentType.OneHandedWeapon, EquipmentType.TwoHandedWeapon }), "precondition");
            Assert.That(items.Select(item => item.Weapon), Is.SupersetOf(new[] { WeaponType.PhysicalBow, WeaponType.MagicBow }), "precondition: both bows ship");
            foreach (var item in items)
            {
                var trail = item.Equipment switch
                {
                    _ when item.Weapon is WeaponType.PhysicalBow or WeaponType.MagicBow => SwingTrail.None,
                    EquipmentType.OneHandedWeapon => SwingTrail.Blade,
                    EquipmentType.TwoHandedWeapon => SwingTrail.Wide,
                    _ => SwingTrail.None,
                };
                Assert.That(item.Look.Trail, Is.EqualTo(trail), item.name);
            }
        }

        /// <summary>The bandit and the looter swing a blade, the bandits' archer shoots, a beast bites; a class's look has none, since a character's is its weapon's.</summary>
        [Test]
        public void ShippedLooks_OnlyTheBanditAndTheLooterHaveATrail()
        {
            foreach (var (name, look, _) in ShippedLooks())
            {
                Assert.That(look.Trail, Is.EqualTo(name is "bandit" or "looter" ? SwingTrail.Blade : SwingTrail.None), name);
            }
        }

        [Test]
        public void ShippedLayerOrder_HoldsEveryLayerOnce()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            var layers = (UnitLayer[])System.Enum.GetValues(typeof(UnitLayer));

            Assert.That(config.LayerOrder, Is.EquivalentTo(layers));
        }

        /// <summary>
        /// The one layer order is the former front order (Yura, 2026-12-08: units are drawn from the front only), kept
        /// through the rename and saved under its new name, the back order gone: every layer once, the shield in front of
        /// the body and every armor piece, the main hand on top.
        /// </summary>
        [Test]
        public void Config_LayerOrder_MigratedFromFrontLayerOrder()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            string yaml = File.ReadAllText(PresentationConfigPath);
            var order = new List<UnitLayer>(config.LayerOrder);

            Assert.That(order, Is.EquivalentTo((UnitLayer[])System.Enum.GetValues(typeof(UnitLayer))), "every layer once");
            foreach (var layer in new[] { UnitLayer.Body, UnitLayer.Boots, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Helmet })
            {
                Assert.That(order.IndexOf(UnitLayer.OffHand), Is.GreaterThan(order.IndexOf(layer)), $"the off hand over {layer}");
            }

            Assert.That(order[^1], Is.EqualTo(UnitLayer.MainHand), "the main hand on top");
            // The cloak (New look Task 7): its cloth behind everything, its shoulders over the armor, under the helmet and the weapons.
            Assert.That(order[0], Is.EqualTo(UnitLayer.Cloak), "the cloak under every layer");
            foreach (var layer in new[] { UnitLayer.Body, UnitLayer.Boots, UnitLayer.Armor, UnitLayer.Gloves })
            {
                Assert.That(order.IndexOf(UnitLayer.CloakOver), Is.GreaterThan(order.IndexOf(layer)), $"the cloak's shoulders over {layer}");
            }

            foreach (var layer in new[] { UnitLayer.Helmet, UnitLayer.OffHand, UnitLayer.MainHand })
            {
                Assert.That(order.IndexOf(UnitLayer.CloakOver), Is.LessThan(order.IndexOf(layer)), $"the cloak's shoulders under {layer}");
            }

            // Hair and beard (New look Task 8b): over the body, the armor and the cloak's shoulders, the hair over the beard,
            // both under the helmet (which hides the hair) and the weapons.
            foreach (var face in new[] { UnitLayer.Beard, UnitLayer.Hair })
            {
                foreach (var layer in new[] { UnitLayer.Body, UnitLayer.Boots, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.CloakOver })
                {
                    Assert.That(order.IndexOf(face), Is.GreaterThan(order.IndexOf(layer)), $"{face} over {layer}");
                }

                foreach (var layer in new[] { UnitLayer.Helmet, UnitLayer.OffHand, UnitLayer.MainHand })
                {
                    Assert.That(order.IndexOf(face), Is.LessThan(order.IndexOf(layer)), $"{face} under {layer}");
                }
            }

            Assert.That(order.IndexOf(UnitLayer.Hair), Is.GreaterThan(order.IndexOf(UnitLayer.Beard)), "the hair over the beard");
            Assert.That(yaml, Does.Contain("\n  LayerOrder:"), "saved under its new name");
            Assert.That(yaml, Does.Not.Contain("FrontLayerOrder").And.Not.Contain("BackLayerOrder"));
        }

        /// <summary>
        /// The new art replaced the humanoid placeholders (New look Task 10): the warrior, gear and appearance placeholder
        /// sheets are gone, so the atlas packs no unused sheet; so are the enemies', and the sheets of their first redrawing.
        /// Only the fallback's sheet stays.
        /// </summary>
        [Test]
        public void ReplacedPlaceholderSheets_Removed()
        {
            Assert.That(AssetDatabase.LoadMainAssetAtPath(PlaceholderFolder + "warrior.png"), Is.Null, "the warrior placeholder");
            Assert.That(AssetDatabase.IsValidFolder("Assets/_Pit/Art/Placeholders/Gear"), Is.False, "the gear placeholders");
            Assert.That(AssetDatabase.IsValidFolder("Assets/_Pit/Art/Placeholders/Appearance"), Is.False, "the hair and beard placeholders");
            Assert.That(AssetDatabase.IsValidFolder("Assets/_Pit/Art/Units"), Is.False, "the enemies' first redrawing");
            foreach (string name in _enemySheets.Keys)
            {
                Assert.That(AssetDatabase.LoadMainAssetAtPath(PlaceholderFolder + name + ".png"), Is.Null, $"the {name} placeholder");
            }

            var left = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets(string.Empty, new[] { PlaceholderFolder.TrimEnd('/') }))
            {
                left.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            Assert.That(left, Is.EqualTo(new[] { PlaceholderFolder + "generic.png" }), "only the fallback's sheet stays");
        }

        /// <summary>People are drawn from Art/People: Art/Enemies holds the enemies' sheets alone, and the atlas packs none that nothing uses.</summary>
        [Test]
        public void EnemiesFolder_OnlyTheEnemiesSheets()
        {
            var used = EnemyLooks().SelectMany(enemy => Sprites(enemy.Look)).Select(AssetDatabase.GetAssetPath).Distinct();
            Assert.That(Directory.GetFiles(EnemiesFolder, "*.png").Select(path => path.Replace('\\', '/')), Is.EquivalentTo(used));
            Assert.That(Directory.GetFiles(EnemiesFolder, "*.manifest.json").Select(Path.GetFileName), Is.EqualTo(new[] { EnemiesManifest }));
        }

        [Test]
        public void ShippedSkinTones_Opaque()
        {
            var appearance = ShippedAppearance();

            Assert.That(appearance.SkinTones, Is.Not.Empty);
            foreach (var tone in appearance.SkinTones)
            {
                Assert.That(tone.Color.a, Is.EqualTo(1f), tone.Key);
            }
        }

        [Test]
        public void Clip_NoBackFrames_IsComplete()
        {
            using var rig = new PresentationRig();
            var clip = rig.CreateClip(3);

            Assert.That(clip.IsComplete, Is.True, "frames from one side only");
            Assert.That(new SpriteClip().IsComplete, Is.False, "no frames");
            clip.Frames[1] = null!;
            Assert.That(clip.IsComplete, Is.False, "a missing frame");
        }

        /// <summary>Every drawn slot (weapon, shield, helmet, armor, gloves, boots, cloak) has a shipped item with a look.</summary>
        [Test]
        public void ShippedGear_CoversAllSevenDrawnSlots()
        {
            var slots = new Dictionary<string, EquipmentType[]>
            {
                ["weapon"] = new[] { EquipmentType.OneHandedWeapon, EquipmentType.TwoHandedWeapon },
                ["shield"] = new[] { EquipmentType.Shield },
                ["helmet"] = new[] { EquipmentType.Helmet },
                ["armor"] = new[] { EquipmentType.Armor },
                ["gloves"] = new[] { EquipmentType.Gloves },
                ["boots"] = new[] { EquipmentType.Boots },
                ["cloak"] = new[] { EquipmentType.Cloak },
            };
            var items = ShippedMainSlotItems();

            foreach (var (slot, types) in slots)
            {
                Assert.That(items.Exists(item => System.Array.IndexOf(types, item.Equipment) >= 0 && !item.Look.Worn.IsEmpty), Is.True, $"a shipped {slot} with a look");
            }
        }

        /// <summary>The placeholder cloth set (Yura, 2026-12-07): starting-rank armor pieces modeled on leather_cap, sold by the general store.</summary>
        [Test]
        public void GeneralStore_SellsTheClothSet()
        {
            var catalog = new ShippedContent().LoadCatalog();
            var store = catalog.Assets.Find(asset => asset is ShopAsset && asset.name == "general_store") as ShopAsset;
            var cap = (ItemAsset)catalog.Assets.Find(asset => asset is ItemAsset && asset.name == "leather_cap");

            Assert.That(store, Is.Not.Null, "general_store ships");
            foreach (var (name, type) in new[] { ("cloth_armor", EquipmentType.Armor), ("cloth_gloves", EquipmentType.Gloves), ("cloth_boots", EquipmentType.Boots) })
            {
                var item = catalog.Assets.Find(asset => asset is ItemAsset && asset.name == name) as ItemAsset;
                Assert.That(item, Is.Not.Null, $"{name} is in the content catalog");
                Assert.That(store!.Items, Does.Contain(item), $"general_store sells {name}");
                Assert.That(item!.Kind, Is.EqualTo(ItemKind.Equipment), name);
                Assert.That(item.Equipment, Is.EqualTo(type), name);
                Assert.That(item.Rank, Is.EqualTo(cap.Rank), $"{name}: the starting rank, as leather_cap");
                Assert.That(item.Rarity, Is.EqualTo(cap.Rarity), name);
                Assert.That(item.MaxStack, Is.EqualTo(1), name);
                Assert.That(item.Price, Is.GreaterThan(0), name);
                Assert.That(item.Modifiers, Is.Not.Empty, $"{name}: a small stat bonus");
            }
        }

        /// <summary>A look on an item outside the seven main slots would be silently ignored: none ships one.</summary>
        [Test]
        public void ShippedItemsOutsideTheMainSlots_HaveNoLook()
        {
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is ItemAsset item && !default(EquipmentFit).IsMain(item.Equipment))
                {
                    Assert.That(item.Look.Worn.IsEmpty && item.Look.OffHand.IsEmpty && item.Look.Over.IsEmpty, Is.True, $"{item.name} is not drawn, so it has no look");
                }
            }
        }

        /// <summary>Every sprite of every shipped look (bodies, the fallback, gear) is packed by the units atlas, built into players.</summary>
        [Test]
        public void UnitSheets_InTheAtlas()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            var importer = AssetImporter.GetAtPath(AtlasPath) as SpriteAtlasImporter;
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);

            Assert.That(atlas, Is.Not.Null, "the units atlas ships");
            Assert.That(importer, Is.Not.Null, "a Sprite Atlas V2");
            Assert.That(importer!.includeInBuild, Is.True, "packed into players");
            var packed = new List<string>();
            foreach (var packable in atlas.GetPackables())
            {
                packed.Add(AssetDatabase.GetAssetPath(packable));
            }

            foreach (var sprite in Sprites(config.FallbackLook).Concat(UnitSprites()).Concat(NpcSprites()))
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                Assert.That(packed.Exists(folder => path == folder || path.StartsWith(folder + "/")), Is.True, $"{sprite.name} ({path}) is packed by the units atlas");
            }
        }

        /// <summary>
        /// People, enemies, soldiers and other NPCs are drawn from one texture: the units' atlas has them all on one page. Once they don't fit it, every
        /// change from one page to the other within the crowd is a texture change.
        /// </summary>
        [Test]
        public void UnitSprites_OnOnePage()
        {
            // A packed sprite's texture is its atlas's page, here in EditMode too.
            var sprites = UnitSprites().Concat(NpcSprites()).ToList();
            var pages = sprites.GroupBy(sprite => sprite.texture).Select(page => $"{page.Key.name} {page.Key.width}x{page.Key.height}: {page.Distinct().Count()} sprites").ToList();

            Assert.That(sprites.All(sprite => sprite.packed), Is.True);
            Assert.That(pages, Has.Count.EqualTo(1), string.Join("; ", pages));
        }

        /// <summary>
        /// The fallback is the only look still drawn from a placeholder sheet, its own (generic); no class or enemy is.
        /// </summary>
        [Test]
        public void Placeholders_OnlyTheFallbackLook()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            AssertComplete(config.FallbackLook, "FallbackLook");
            foreach (var sprite in Sprites(config.FallbackLook))
            {
                Assert.That(AssetDatabase.GetAssetPath(sprite), Is.EqualTo(PlaceholderFolder + "generic.png"), $"FallbackLook: {sprite.name}");
            }

            foreach (var (name, look, _) in ShippedLooks())
            {
                foreach (var sprite in Sprites(look))
                {
                    Assert.That(AssetDatabase.GetAssetPath(sprite), Does.Not.StartWith(PlaceholderFolder), $"{name}: {sprite.name}");
                }
            }
        }

        /// <summary>
        /// Every enemy's looks are its sheets' clips, by the numbers enemies.manifest.json gives them (a clip may show a sprite twice),
        /// with its frame rates, hit frames and frame, in their own colors.
        /// </summary>
        [Test]
        public void EnemyLooks_TheManifestsClips()
        {
            var manifest = LoadEnemiesManifest();
            var enemies = new ShippedContent().LoadCatalog().Assets.OfType<EnemyAsset>().Where(enemy => !enemy.IsDummy).ToList();
            Assert.That(enemies.Select(enemy => enemy.name), Is.EquivalentTo(_enemySheets.Keys));
            float pixelsPerUnit = (float)manifest["pixelsPerUnit"]!;
            foreach (var enemy in enemies)
            {
                var looks = enemy.AllLooks.ToList();
                string[] sheets = _enemySheets[enemy.name];
                Assert.That(looks, Has.Count.EqualTo(sheets.Length), enemy.name);
                for (int i = 0; i < sheets.Length; i++)
                {
                    var look = looks[i];
                    var sheet = manifest["sheets"]![sheets[i]]!;
                    AssertClips(sheets[i], sheet, look);
                    bool howls = sheet["clips"]!["shout"] != null;
                    Assert.That(look.Swings.Select(swing => swing.Motion), Is.EqualTo(howls ? new[] { SwingMotion.Strike, SwingMotion.Shout } : new[] { SwingMotion.Strike }), sheets[i]);
                    Assert.That(look.Swings.Select(swing => swing.HitFrames), Is.EqualTo((howls ? new[] { "attack", "shout" } : new[] { "attack" }).Select(clip => sheet["hitFrames"]![clip]!.Select(frame => (int)frame).ToArray())), sheets[i]);
                    float[] frame = sheet["frame"]!.Select(value => (float)value / pixelsPerUnit).ToArray();
                    Assert.That(look.Frame, Is.EqualTo(new Rect(frame[0], frame[1], frame[2], frame[3])), sheets[i]);
                    Assert.That(look.Tint, Is.EqualTo(Color.white), $"{sheets[i]}: drawn in its own colors");
                }
            }
        }

        /// <summary>The training dummy only stands: one picture, as it is drawn, and no clip of anything it never does.</summary>
        [Test]
        public void Dummy_OneStillPicture()
        {
            var dummy = new ShippedContent().LoadCatalog().Assets.OfType<EnemyAsset>().Single(enemy => enemy.IsDummy);
            var look = dummy.AllLooks.Single();

            Assert.That(dummy.name, Is.EqualTo("training_dummy"));
            Assert.That(look.Idle.IsComplete, Is.True);
            Assert.That(look.Idle.Frames.Select(AssetDatabase.GetAssetPath), Is.EqualTo(new[] { ArtFolder + "Outpost/dummy.png" }));
            Assert.That(look.Ready.Frames.Concat(look.Walk.Frames).Concat(look.Die.Frames), Is.Empty);
            Assert.That(look.Swings, Is.Empty);
            Assert.That((look.Tint, look.Trail), Is.EqualTo((Color.white, SwingTrail.None)));
            Assert.That(look.ShadowWidth, Is.GreaterThan(0f));
            var picture = look.Idle.Frames[0].bounds;
            Assert.That(look.Frame.width, Is.GreaterThan(0f).And.LessThanOrEqualTo(picture.size.x));
            Assert.That(look.Frame.yMin, Is.GreaterThanOrEqualTo(picture.min.y - 0.001f), "from the foot of the post");
            Assert.That(look.Frame.yMax, Is.LessThanOrEqualTo(picture.max.y + 0.001f), "to its head");
        }

        /// <summary>Every sheet of the soldiers and of the other folk has its NPC, the two across the road (Road) are the gate's once more; each stands with the sheet's idle clip and frame, in its own colors, on a person's shadow.</summary>
        [Test]
        public void NpcLooks_TheirSheetsIdleClips()
        {
            var soldiers = JObject.Parse(File.ReadAllText(SoldiersFolder + SoldiersManifest));
            var folk = JObject.Parse(File.ReadAllText(FolkFolder + FolkManifest));
            var npcs = AssetDatabase.FindAssets("t:NpcAsset").Select(guid => AssetDatabase.LoadAssetAtPath<NpcAsset>(AssetDatabase.GUIDToAssetPath(guid))).ToList();

            Assert.That(npcs.Select(npc => npc.name), Is.EquivalentTo(_soldiers.Append("soldier" + Road).Append("soldier_shield" + Road).Concat(_folk)));
            foreach (var npc in npcs)
            {
                var (folder, manifest) = _folk.Contains(npc.name) ? (FolkFolder, folk) : (SoldiersFolder, soldiers);
                float pixelsPerUnit = (float)manifest["pixelsPerUnit"]!;
                string sheetName = npc.name.EndsWith(Road) ? npc.name.Substring(0, npc.name.Length - Road.Length) : npc.name;
                var sheet = manifest["sheets"]![sheetName]!;
                var idle = npc.Look.Idle;
                Assert.That(idle.IsComplete, Is.True, npc.name);
                Assert.That(idle.Frames.Select(frame => frame.name), Is.EqualTo(sheet["clips"]!["idle"]!.Select(number => (string?)sheet["sprites"]![(int)number]!["name"])), npc.name);
                Assert.That(idle.Frames.Select(AssetDatabase.GetAssetPath), Is.All.EqualTo(folder + sheetName + ".png"), npc.name);
                Assert.That(idle.FramesPerSecond, Is.EqualTo((float)sheet["frameRates"]!["idle"]!), npc.name);
                float[] frame = sheet["frame"]!.Select(value => (float)value / pixelsPerUnit).ToArray();
                Assert.That(npc.Look.Frame, Is.EqualTo(new Rect(frame[0], frame[1], frame[2], frame[3])), npc.name);
                Assert.That((npc.Look.Tint, npc.Look.ShadowWidth), Is.EqualTo((Color.white, 30f / 64f)), npc.name);
            }
        }

        /// <summary>
        /// Every enemy sheet is sliced into the sprites its manifest names, in their places, each with its pivot between the feet, where
        /// the drawing has it (outside the sprite too), at the map's pixels per unit, its pixels as drawn.
        /// </summary>
        [Test]
        public void EnemySheets_CutAsTheManifestSays()
        {
            AssertSheetsCut(EnemiesFolder, LoadEnemiesManifest(), _enemySheets.Values.SelectMany(names => names));
        }

        /// <summary>The duke's soldiers, by their own manifest: the folder holds its sheets and no other.</summary>
        [Test]
        public void SoldierSheets_CutAsTheManifestSays()
        {
            Assert.That(Directory.GetFiles(SoldiersFolder, "*.png").Select(Path.GetFileNameWithoutExtension), Is.EquivalentTo(_soldiers));
            AssertSheetsCut(SoldiersFolder, JObject.Parse(File.ReadAllText(SoldiersFolder + SoldiersManifest)), _soldiers);
        }

        /// <summary>The NPCs who are no soldiers, by their own manifest, as the soldiers.</summary>
        [Test]
        public void FolkSheets_CutAsTheManifestSays()
        {
            Assert.That(Directory.GetFiles(FolkFolder, "*.png").Select(Path.GetFileNameWithoutExtension), Is.EquivalentTo(_folk));
            AssertSheetsCut(FolkFolder, JObject.Parse(File.ReadAllText(FolkFolder + FolkManifest)), _folk);
        }

        private void AssertSheetsCut(string folder, JObject manifest, IEnumerable<string> names)
        {
            var sheets = ((JObject)manifest["sheets"]!).Properties().ToArray();
            Assert.That((float)manifest["pixelsPerUnit"]!, Is.EqualTo(new ShippedPresentation().LoadConfig().ArtPixelsPerUnit), "the map tiles' pixels per unit");
            Assert.That(sheets.Select(sheet => sheet.Name), Is.EquivalentTo(names));
            foreach (var sheet in sheets)
            {
                string path = folder + sheet.Name + ".png";
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(sprite => sprite.name);
                var entries = sheet.Value["sprites"]!;
                Assert.That(sprites.Keys, Is.EquivalentTo(entries.Select(entry => (string?)entry["name"])), path);
                foreach (var entry in entries)
                {
                    var sprite = sprites[(string)entry["name"]!];
                    float[] rect = entry["rect"]!.Select(value => (float)value).ToArray();
                    float[] pivot = entry["pivot"]!.Select(value => (float)value).ToArray();
                    Assert.That(sprite.rect, Is.EqualTo(new Rect(rect[0], rect[1], rect[2], rect[3])), sprite.name);
                    Assert.That(Vector2.Distance(sprite.pivot, new Vector2(pivot[0], pivot[1])), Is.LessThan(1e-2f), sprite.name);
                    Assert.That(sprite.pixelsPerUnit, Is.EqualTo((float)manifest["pixelsPerUnit"]!), sprite.name);
                }

                AssertUnfiltered((TextureImporter)AssetImporter.GetAtPath(path), path);
            }
        }

        /// <summary>
        /// The projectiles (Plan 06 M5): every sprite of the folder is in their manifest and imported as it says, pivot in the
        /// middle, a point the flight turns them around; packed by the units atlas, whose sprites they are drawn among.
        /// </summary>
        [Test]
        public void Projectiles_ImportedAsTheirManifestSays_InTheAtlas()
        {
            var manifest = JObject.Parse(File.ReadAllText(ProjectilesFolder + "/projectiles.manifest.json"));
            var entries = ((JObject)manifest["sprites"]!).Properties().Select(property => property.Value).ToArray();
            var paths = Directory.GetFiles(ProjectilesFolder, "*.png").Select(path => path.Replace('\\', '/'));
            Assert.That(entries, Is.Not.Empty);
            Assert.That(entries.Select(entry => ArtFolder + (string?)entry["file"]), Is.EquivalentTo(paths), "the manifest lists every sprite");

            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            Assert.That(atlas.GetPackables().Select(AssetDatabase.GetAssetPath), Does.Contain(ProjectilesFolder));
            foreach (var entry in entries)
            {
                string path = ArtFolder + (string?)entry["file"];
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single), path);
                AssertUnfiltered(importer, path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                var size = new Vector2((float)entry["size"]![0]!, (float)entry["size"]![1]!);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo((float)manifest["pixelsPerUnit"]!), path);
                Assert.That(sprite.rect.size, Is.EqualTo(size), path);
                Assert.That(sprite.pivot, Is.EqualTo(new Vector2((float)entry["pivot"]![0]!, (float)entry["pivot"]![1]!) * size), path);
            }
        }

        /// <summary>Point filtered, twice the map's pixels per unit, pivot at the feet (bottom center).</summary>
        [Test]
        public void Fallback_PointFilteredPivotAtFeet()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            Assert.That(FallbackPixelsPerUnit, Is.EqualTo(2f * config.ArtPixelsPerUnit), "twice the map tiles' pixels per unit");
            foreach (var sprite in Sprites(config.FallbackLook))
            {
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), sprite.name);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(FallbackPixelsPerUnit), sprite.name);
                Assert.That(sprite.pivot.x, Is.EqualTo(sprite.rect.width / 2f).Within(1e-3f), sprite.name);
                Assert.That(sprite.pivot.y, Is.EqualTo(0f).Within(1e-3f), sprite.name);
            }
        }

        /// <summary>
        /// A body is drawn larger than its physical body (Yura, 2026-12-08): about 1.5 times as wide as its footprint
        /// projects (a ground diameter is √2/2 as wide on screen on the 2:1 grid, so 2·r·√2/2 = r·√2), and never narrower. The
        /// sprites are cut to what is drawn, a tail or a club too, so it is the look's frame that says how wide a body is.
        /// </summary>
        [Test]
        public void ShippedBodies_DrawnLargerThanTheirFootprint()
        {
            var looks = ShippedLooks();
            var appearance = ShippedAppearance();
            float warriorRadius = looks.Find(shipped => shipped.Name == "warrior").Radius;
            looks.AddRange(Bodies(appearance).Select(body => ("a person's body", body, warriorRadius)));
            foreach (var (name, look, radius) in looks)
            {
                float footprint = radius * Mathf.Sqrt(2f);
                Assert.That(look.MeasuredFrame.width / footprint, Is.EqualTo(1.5f).Within(0.1f), name);
            }
        }

        /// <summary>
        /// The wolf and the bandit (Large maps Task 9) have complete looks (their sheets: <see cref="EnemyLooks_TheManifestsClips"/>):
        /// the wolf drawn about 1.3 times as wide as a rat, the bandit as wide as a person's frame.
        /// </summary>
        [Test]
        public void ShippedLooks_WolfAndBandit_Complete()
        {
            var looks = ShippedLooks();
            float ratWidth = looks.Find(shipped => shipped.Name == "rat").Look.MeasuredFrame.width;
            float warriorWidth = looks.Find(shipped => shipped.Name == "warrior").Look.MeasuredFrame.width;

            foreach (var (name, width) in new[] { ("wolf", 1.3f * ratWidth), ("bandit", warriorWidth) })
            {
                var (_, look, _) = looks.Find(shipped => shipped.Name == name);
                Assert.That(look, Is.Not.Null, $"{name} ships with a look");
                AssertComplete(look, name);
                Assert.That(look.MeasuredFrame.width, Is.EqualTo(width).Within(0.05f * width), name);
            }
        }

        /// <summary>
        /// An enemy that stands in its zone with others has a radius under half a cell, so two of them on neighboring cells
        /// (1.0 apart) don't touch. One that has its zone alone (the rat king, a bear) may be wider.
        /// </summary>
        [Test]
        public void ShippedEnemies_OnNeighboringZoneCells_DontTouch()
        {
            var definitions = new ContentAssetConverter(new MapReader()).Convert(new ShippedContent().LoadCatalog().Assets);
            var zones = definitions.Locations.SelectMany(location => location.SpawnZones).Where(zone => zone.Count > 1).ToList();

            Assert.That(zones, Is.Not.Empty);
            foreach (var zone in zones)
            {
                Assert.That(definitions.Enemies.Find(enemy => enemy.Key == zone.Enemy).BodyRadius, Is.LessThan(0.5f), zone.Enemy);
            }
        }

        /// <summary>The rat king is drawn about twice as wide as a rat (Yura, 2026-12-08).</summary>
        [Test]
        public void RatKing_DrawnAboutTwiceARat()
        {
            var looks = ShippedLooks();
            var rat = looks.Find(shipped => shipped.Name == "rat").Look;
            var king = looks.Find(shipped => shipped.Name == "rat_king").Look;

            Assert.That(king.MeasuredFrame.width / rat.MeasuredFrame.width, Is.EqualTo(2f).Within(0.15f));
        }

        /// <summary>The rat king's body radius is larger than a rat's, sized to its drawing (Yura, 2026-12-09).</summary>
        [Test]
        public void RatKing_BodyRadiusLargerThanRat()
        {
            var looks = ShippedLooks();
            var rat = looks.Find(shipped => shipped.Name == "rat");
            var king = looks.Find(shipped => shipped.Name == "rat_king");

            Assert.That(king.Radius, Is.GreaterThan(rat.Radius));
        }

        /// <summary>
        /// A beast's frame goes from the lowest paw of its first idle frame to its body's top, with no transparent rows there, so a click on
        /// a paw hits and the health bar sits right above the body. A person's frame keeps room above the head for a helmet
        /// (<see cref="PeopleLooksTests"/>).
        /// </summary>
        [Test]
        public void Beasts_FrameFromThePawsToTheBodyTop()
        {
            foreach (var name in _beasts)
            {
                var look = ShippedLooks().Find(shipped => shipped.Name == name).Look;
                var standing = look.Idle.Frames[0];
                Assert.That(new[] { look.Frame.yMin, look.Frame.yMax }, Is.EqualTo(new[] { standing.bounds.min.y, standing.bounds.max.y }).Within(1e-4f), name);
                var pixels = LoadSheet(EnemiesFolder + name + ".png");
                try
                {
                    Assert.That(RowsAboveTheTop(pixels, standing.rect), Is.Zero, $"{name} has transparent rows above the body");
                }
                finally
                {
                    Object.DestroyImmediate(pixels);
                }
            }
        }

        /// <summary>
        /// Every bandit and looter, whatever its look, and the archer are as wide as a person's frame and about as high, so the bars of a fight are at
        /// about one height.
        /// </summary>
        [Test]
        public void Bandits_AsWideAsAPerson_AboutAsHigh()
        {
            var bandits = EnemyLooks().FindAll(enemy => enemy.Name.StartsWith("bandit") || enemy.Name.StartsWith("looter"));
            Assert.That(bandits, Has.Count.EqualTo(7));
            foreach (var (name, bandit, _) in bandits)
            {
                foreach (var body in Bodies(ShippedAppearance()))
                {
                    var person = body.MeasuredFrame;
                    Assert.That(new[] { person.x, person.width }, Is.EqualTo(new[] { bandit.MeasuredFrame.x, bandit.MeasuredFrame.width }).Within(1e-5f), name);
                    Assert.That(bandit.MeasuredFrame.yMax - person.yMax, Is.InRange(-0.035f, 0.07f), $"{name}: the top");
                }
            }
        }

        /// <summary>
        /// The fit of gear clips to a body names the clips that don't fit: missing frames or another frame count.
        /// </summary>
        [Test]
        public void GearClips_Misfits_NameTheClipsThatDontFitTheBody()
        {
            using var rig = new PresentationRig();
            var body = rig.Config.FallbackLook;
            var gear = rig.CreateGearFor(body);
            gear.Walk = rig.CreateClip(body.Walk.Frames.Length - 1);
            gear.Die = new SpriteClip();
            gear.Swings.Clear();

            Assert.That(gear.Misfits(body), Is.EqualTo(new[] { "Walk", "Die", "Strike" }));

            gear = rig.CreateGearFor(body);

            Assert.That(gear.Misfits(body), Is.Empty);
        }

        /// <summary>
        /// The fight stance, the block or a motion other than the strike may be missing, but one that is there has the body's length; what a body
        /// lacks it never plays, so the gear's doesn't matter.
        /// </summary>
        [Test]
        public void GearClips_Misfits_OtherMotionsOptional()
        {
            using var rig = new PresentationRig();
            var body = rig.CreateCastingLook();
            body.Ready = rig.CreateClip(4);
            body.Block = rig.CreateClip(3);
            var plain = rig.Config.FallbackLook;
            var gear = new GearClips { Idle = body.Idle, Walk = body.Walk, Die = body.Die, Swings = { body.Swings[0] } };
            Assert.That(gear.Misfits(body), Is.Empty, "none of them");

            int length = body.SwingOf(SwingMotion.Cast)!.Clip.Frames.Length;
            gear.Ready = rig.CreateClip(3);
            gear.Block = rig.CreateClip(2);
            gear.Swings.Add(rig.CreateSwing(SwingMotion.Cast, length - 1));
            Assert.That(gear.Misfits(body), Is.EqualTo(new[] { "Ready", "Block", "Cast" }));
            Assert.That(gear.Misfits(plain), Is.Empty, "a body that has none of them");

            gear.Ready = rig.CreateClip(4);
            gear.Block = rig.CreateClip(3);
            gear.Swings[1] = rig.CreateSwing(SwingMotion.Cast, length);
            Assert.That(gear.Misfits(body), Is.Empty);
        }

        [Test]
        public void GearClips_BlockAlone_NotEmpty()
        {
            using var rig = new PresentationRig();

            Assert.That(new GearClips().IsEmpty, Is.True, "precondition");
            Assert.That(new GearClips { Block = rig.CreateClip(3) }.IsEmpty, Is.False);
        }

        /// <summary>
        /// A character's projectile leaves a bow in one of its two motions, the strike or the longer shot (the bow's own attack, a
        /// skill tied to bows), and any other weapon in a cast. An enemy's strikes. What an effect launches nobody uses.
        /// </summary>
        [Test]
        public void EverySkillThatFlies_NamesItsMotion()
        {
            const WeaponType bows = WeaponType.PhysicalBow | WeaponType.MagicBow;
            var assets = new ShippedContent().LoadCatalog().Assets;
            var ofEnemies = assets.OfType<EnemyAsset>().SelectMany(enemy => enemy.Skills.Append(enemy.BasicAttack)).ToHashSet();
            var ofBows = assets.OfType<ItemAsset>().Where(IsBow).Select(item => item.BasicAttack).ToHashSet();
            var launched = assets.OfType<EffectAsset>().Select(effect => effect.LaunchedSkill).ToHashSet();
            var flying = assets.OfType<SkillAsset>().Where(skill => skill.ProjectileSpeed > 0f && !launched.Contains(skill)).ToList();
            Assert.That(flying, Is.Not.Empty);
            foreach (var skill in flying)
            {
                bool isShot = ofBows.Contains(skill) || (skill.Weapons != WeaponType.None && (skill.Weapons & ~bows) == WeaponType.None);
                var motions = ofEnemies.Contains(skill) ? new[] { SwingMotion.Strike }
                    : isShot ? new[] { SwingMotion.Strike, SwingMotion.PowerShot }
                    : new[] { SwingMotion.Cast };
                Assert.That(motions, Has.Member(skill.Motion), skill.name);
            }
        }

        [Test]
        public void EverySkill_NamesAMotionThereIs()
        {
            foreach (var skill in new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>())
            {
                Assert.That(System.Enum.IsDefined(typeof(SwingMotion), skill.Motion), Is.True, $"{skill.name}: {(int)skill.Motion}");
            }
        }

        /// <summary>
        /// The skills that don't simply strike. The shots and casts among them that no projectile gives away, too, and some that strike.
        /// </summary>
        [TestCase("cleave", SwingMotion.Sweep)]
        [TestCase("blade_storm", SwingMotion.Spin)]
        [TestCase("whirlwind", SwingMotion.Heavy)]
        [TestCase("rend", SwingMotion.Heavy)]
        [TestCase("charge", SwingMotion.Heavy)]
        [TestCase("double_strike", SwingMotion.Double)]
        [TestCase("power_shot", SwingMotion.PowerShot)]
        [TestCase("battle_cry", SwingMotion.Shout)]
        [TestCase("taunt", SwingMotion.Shout)]
        [TestCase("spear_thrust", SwingMotion.Thrust)]
        [TestCase("shield_bash", SwingMotion.Bash)]
        [TestCase("wide_sweep", SwingMotion.Sweep)]
        [TestCase("shield_wall", SwingMotion.Shout)]
        [TestCase("second_wind", SwingMotion.Shout)]
        [TestCase("hunters_zeal", SwingMotion.Shout)]
        [TestCase("rain_of_arrows", SwingMotion.Strike)]
        [TestCase("hobbling_shot", SwingMotion.Strike)]
        [TestCase("force_wave", SwingMotion.Cast)]
        [TestCase("ring_of_frost", SwingMotion.Cast)]
        [TestCase("meteor", SwingMotion.Cast)]
        [TestCase("ice_spikes", SwingMotion.Shout)]
        [TestCase("heal", SwingMotion.Cast)]
        [TestCase("resurrection", SwingMotion.Cast)]
        [TestCase("slash", SwingMotion.Strike)]
        [TestCase("spear_jab", SwingMotion.Strike)]
        [TestCase("spark_strike", SwingMotion.Strike)]
        [TestCase("bandit_shot", SwingMotion.Strike)]
        [TestCase("pack_howl", SwingMotion.Shout)]
        public void Skill_NamesItsMotion(string key, SwingMotion motion)
        {
            var skill = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(asset => asset.name == key);
            Assert.That(skill.Motion, Is.EqualTo(motion));
        }

        /// <summary>But a howl, for which its enemy has a clip (<see cref="EnemyLooks_TheManifestsClips"/>).</summary>
        [Test]
        public void EnemysSkill_Strikes()
        {
            var skills = new ShippedContent().LoadCatalog().Assets.OfType<EnemyAsset>().SelectMany(enemy => enemy.Skills.Append(enemy.BasicAttack)).Distinct().ToList();

            Assert.That(skills, Is.Not.Empty);
            Assert.That(skills.Where(skill => skill!.Motion != SwingMotion.Strike).Select(skill => skill!.name), Is.EqualTo(new[] { "pack_howl" }));
        }

        /// <summary>
        /// Whoever can use a skill has its motion: with each shipped weapon alone, with two of it and beside a shield where the hands
        /// allow them, whenever what is held is what the skill needs, both bodies of that
        /// set, what the hands hold and all else that can be worn over them have the clip, so nobody strikes in its place. But for a cast that
        /// needs no weapon with a bow, which has none: the mage and the healer cast with any, and shoot it then. And but for a bash
        /// beside a one-handed weapon, which looks like a strike: only a spear's set has it drawn.
        /// </summary>
        [Test]
        public void EverySkillsMotion_InEverySetThatCanUseIt()
        {
            var catalog = new ShippedContent().LoadCatalog();
            var held = new HeldSet(new ContentAssetIndex(catalog));
            var appearance = ShippedAppearance();
            var weapons = catalog.Assets.OfType<ItemAsset>().Where(item => item.Weapon != WeaponType.None && item.Weapon != WeaponType.Shield).ToList();
            var worn = appearance.MaleHairstyles.Concat(appearance.FemaleHairstyles).Concat(appearance.Beards).Select(option => (Name: option.Key, Sets: option.Look))
                .Concat(ShippedMainSlotItems().SelectMany(item => new[] { (item.name, item.Look.Worn), (item.name, item.Look.OffHand), (item.name, item.Look.Over) })).ToList();
            var shield = catalog.Assets.OfType<ItemAsset>().First(item => item.Weapon == WeaponType.Shield);
            var fit = default(EquipmentFit);
            var rights = catalog.Assets.OfType<SkillAsset>().Aggregate(default(HandRights), (all, skill) => new HandRights { Paired = all.Paired | skill.PairedWeapons, ShieldBeside = all.ShieldBeside | skill.ShieldBeside });
            var played = new HashSet<(SwingMotion, WeaponSet)>();
            foreach (var skill in catalog.Assets.OfType<SkillAsset>().Where(skill => skill.Motion != SwingMotion.Strike))
            {
                foreach (var weapon in weapons)
                {
                    var main = new EquipmentSlot { Kind = EquipmentSlotKind.MainHand, ItemId = new ContentId(weapon.name) };
                    var twin = new EquipmentSlot { Kind = EquipmentSlotKind.OffHand, ItemId = main.ItemId };
                    var hands = new List<(WeaponType Types, WeaponSet Set, GearSets[] Drawn)> { (weapon.Weapon, held.Of(new[] { main }), new[] { weapon.Look.Worn }) };
                    if (fit.AreHandsValid(weapon.Weapon, weapon.Weapon, rights))
                    {
                        hands.Add((weapon.Weapon, held.Of(new[] { main, twin }), new[] { weapon.Look.Worn, weapon.Look.OffHand }));
                    }

                    if (fit.AreHandsValid(weapon.Weapon, WeaponType.Shield, rights))
                    {
                        hands.Add((weapon.Weapon | WeaponType.Shield, held.Of(new[] { main, new EquipmentSlot { Kind = EquipmentSlotKind.OffHand, ItemId = new ContentId(shield.name) } }), new[] { weapon.Look.Worn, shield.Look.Worn }));
                    }

                    foreach (var (_, set, drawn) in hands.Where(hold => skill.Weapons == WeaponType.None || (skill.Weapons & hold.Types) != WeaponType.None))
                    {
                        played.Add((skill.Motion, set));
                        if (skill.Motion == SwingMotion.Bash && set == WeaponSet.OneHanded)
                        {
                            foreach (var body in new[] { appearance.MaleBody, appearance.FemaleBody })
                            {
                                var look = body.Of(set)!;
                                Assert.That((look.SwingOf(SwingMotion.Bash) == null, look.SwingOf(SwingMotion.Strike) != null), Is.EqualTo((true, true)), $"{skill.name} with {weapon.name}: a strike instead");
                            }

                            continue;
                        }

                        if (skill.Motion == SwingMotion.Cast && skill.Weapons == WeaponType.None && set == WeaponSet.Bow)
                        {
                            continue;
                        }

                        foreach (var body in new[] { appearance.MaleBody, appearance.FemaleBody })
                        {
                            Assert.That(body.Of(set)!.SwingOf(skill.Motion), Is.Not.Null, $"{skill.name} with {weapon.name}: a body's {set}");
                        }

                        Assert.That(drawn.Select(sets => sets.Of(set)?.SwingOf(skill.Motion)), Has.None.Null, $"{skill.name} with {weapon.name}: what the hands hold in {set}");
                        foreach (var (name, sets) in worn)
                        {
                            Assert.That(sets.Of(set) is { } clips && clips.SwingOf(skill.Motion) == null, Is.False, $"{skill.name} with {weapon.name}: {name}'s {set}");
                        }
                    }
                }
            }

            Assert.That(played, Has.Member((SwingMotion.Double, WeaponSet.Dual)).And.Member((SwingMotion.Heavy, WeaponSet.TwoHanded)).And.Member((SwingMotion.PowerShot, WeaponSet.Bow)).And.Member((SwingMotion.Shout, WeaponSet.Bow)).And.Member((SwingMotion.Cast, WeaponSet.OneHanded)).And.Member((SwingMotion.Cast, WeaponSet.Dual)).And.Member((SwingMotion.Cast, WeaponSet.TwoHanded)).And.Member((SwingMotion.Cast, WeaponSet.Staff)).And.Member((SwingMotion.Thrust, WeaponSet.Spear)).And.Member((SwingMotion.Thrust, WeaponSet.SpearShield)).And.Member((SwingMotion.Bash, WeaponSet.SpearShield)).And.Member((SwingMotion.Bash, WeaponSet.OneHanded)), "precondition: sets of every kind were asked");
        }

        /// <summary>The import of pixel art: its pixels as drawn.</summary>
        private void AssertUnfiltered(TextureImporter importer, string path)
        {
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
            Assert.That(importer.mipmapEnabled, Is.False, path);
        }

        private JObject LoadEnemiesManifest() => JObject.Parse(File.ReadAllText(EnemiesFolder + EnemiesManifest));

        /// <summary>The clips are the sheet's sprites that the manifest numbers for them, at its frame rates; one it doesn't have is empty.</summary>
        private void AssertClips(string name, JToken sheet, BodyLook look)
        {
            foreach (var (clip, sprites) in new[] { ("idle", look.Idle), ("ready", look.Ready), ("walk", look.Walk), ("attack", look.SwingOf(SwingMotion.Strike)!.Clip), ("shout", look.SwingOf(SwingMotion.Shout)?.Clip ?? new SpriteClip()), ("die", look.Die) })
            {
                string label = $"{name} {clip}";
                var numbers = sheet["clips"]![clip];
                if (numbers == null)
                {
                    Assert.That(sprites.Frames, Is.Empty, label);
                    continue;
                }

                Assert.That(sprites.Frames.Select(frame => frame.name), Is.EqualTo(numbers.Select(number => (string?)sheet["sprites"]![(int)number]!["name"])), label);
                Assert.That(sprites.Frames.Select(AssetDatabase.GetAssetPath), Is.All.EqualTo(EnemiesFolder + name + ".png"), label);
                Assert.That(sprites.FramesPerSecond, Is.EqualTo((float)sheet["frameRates"]![clip]!), label);
            }
        }

        private bool IsBow(ItemAsset item) => item.Weapon is WeaponType.PhysicalBow or WeaponType.MagicBow;

        /// <summary>A sheet's pixels, read from its PNG (the imported textures are not readable).</summary>
        private Texture2D LoadSheet(string path)
        {
            var pixels = new Texture2D(2, 2);
            if (!pixels.LoadImage(File.ReadAllBytes(path)))
            {
                Object.DestroyImmediate(pixels);
                Assert.Fail($"{path} does not load as an image");
            }

            return pixels;
        }

        /// <summary>How many fully transparent rows a frame has above its top opaque pixel.</summary>
        private int RowsAboveTheTop(Texture2D pixels, Rect rect)
        {
            int rows = 0;
            for (int y = (int)rect.yMax - 1; y >= (int)rect.yMin; y--, rows++)
            {
                for (int x = (int)rect.xMin; x < (int)rect.xMax; x++)
                {
                    if (pixels.GetPixel(x, y).a > 0f)
                    {
                        return rows;
                    }
                }
            }

            return rows;
        }

        /// <summary>The shipped appearance asset, the one in the catalog.</summary>
        private AppearanceAsset ShippedAppearance()
        {
            var appearance = new ShippedContent().LoadCatalog().Assets.Find(asset => asset is AppearanceAsset) as AppearanceAsset;
            Assert.That(appearance, Is.Not.Null, "the appearance asset ships in the catalog");
            return appearance!;
        }

        /// <summary>Every sprite of the shipped appearance: both bodies, both bodies' hairstyles and every beard.</summary>
        private List<Sprite> AppearanceSprites()
        {
            var appearance = ShippedAppearance();
            var sprites = Bodies(appearance).SelectMany(Sprites).ToList();
            foreach (var option in appearance.MaleHairstyles.Concat(appearance.FemaleHairstyles))
            {
                sprites.AddRange(Sprites(option.Look));
            }

            foreach (var option in appearance.Beards)
            {
                sprites.AddRange(Sprites(option.Look));
            }

            return sprites;
        }

        /// <summary>Both bodies with every set.</summary>
        private List<BodyLook> Bodies(AppearanceAsset appearance)
        {
            return appearance.MaleBody.Sets.Concat(appearance.FemaleBody.Sets).Select(body => body.Look).ToList();
        }

        private List<(string Name, BodyLook Look, float Radius)> EnemyLooks()
        {
            var enemies = new ShippedContent().LoadCatalog().Assets.OfType<EnemyAsset>().Select(enemy => enemy.name).ToHashSet();
            return ShippedLooks().FindAll(look => enemies.Contains(look.Name));
        }

        /// <summary>Every sprite people and enemies are drawn from: the shipped looks, the sheets ahead of theirs, gear, hair and beards, and the villagers' clothes.</summary>
        private List<Sprite> UnitSprites()
        {
            var sprites = ShippedLooks().SelectMany(shipped => Sprites(shipped.Look)).ToList();
            foreach (var item in ShippedMainSlotItems())
            {
                sprites.AddRange(Sprites(item.Look.Worn));
                sprites.AddRange(Sprites(item.Look.OffHand));
                sprites.AddRange(Sprites(item.Look.Over));
            }

            foreach (var piece in new ShippedHub().Asset().Villagers.SelectMany(villager => villager.Outfit))
            {
                sprites.AddRange(Sprites(piece.Look.Worn));
                sprites.AddRange(Sprites(piece.Look.Over));
            }

            sprites.AddRange(AppearanceSprites());
            return sprites;
        }

        private IEnumerable<Sprite> NpcSprites() => SheetSprites(SoldiersFolder, _soldiers).Concat(SheetSprites(FolkFolder, _folk));

        private IEnumerable<Sprite> SheetSprites(string folder, string[] names)
        {
            return names.SelectMany(name => AssetDatabase.LoadAllAssetsAtPath(folder + name + ".png").OfType<Sprite>());
        }

        /// <summary>Every shipped item of a main equipment slot (weapons, shield, helmet, armor, gloves, boots, cloak).</summary>
        private List<ItemAsset> ShippedMainSlotItems()
        {
            var items = new List<ItemAsset>();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is ItemAsset item && default(EquipmentFit).IsMain(item.Equipment))
                {
                    items.Add(item);
                }
            }

            Assert.That(items, Is.Not.Empty);
            return items;
        }

        private IEnumerable<Sprite> Sprites(GearSets gear)
        {
            return gear.Sets.Select(entry => entry.Clips).SelectMany(clips => clips.Swings.Select(swing => swing.Clip).Prepend(clips.Block).Prepend(clips.Die).Prepend(clips.Walk).Prepend(clips.Ready).Prepend(clips.Idle)).SelectMany(clip => clip.Frames);
        }

        private float SecondsOf(SpriteClip clip) => clip.Frames.Length / clip.FramesPerSecond;

        /// <summary>Each look of each shipped class and enemy that acts: its key, the look and its body radius; an enemy's other looks after its first.</summary>
        private List<(string Name, BodyLook Look, float Radius)> ShippedLooks()
        {
            var looks = new List<(string, BodyLook, float)>();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                switch (asset)
                {
                    case ClassAsset characterClass:
                        looks.Add((characterClass.name, characterClass.Look, characterClass.BodyRadius));
                        break;
                    case EnemyAsset { IsDummy: false } enemy:
                        looks.AddRange(enemy.AllLooks.Select(look => (enemy.name, look, enemy.BodyRadius)));
                        break;
                }
            }

            return looks;
        }

        private IEnumerable<Sprite> Sprites(BodyLook look)
        {
            return look.Swings.Select(swing => swing.Clip).Prepend(look.Block).Prepend(look.Die).Prepend(look.Walk).Prepend(look.Ready).Prepend(look.Idle).SelectMany(clip => clip.Frames);
        }

        private void AssertComplete(BodyLook look, string name)
        {
            Assert.That(look, Is.Not.Null, name);
            Assert.That(look.Idle.IsComplete, Is.True, $"{name}: idle");
            Assert.That(look.Walk.IsComplete, Is.True, $"{name}: walk");
            Assert.That(look.Die.IsComplete, Is.True, $"{name}: die");
            Assert.That(look.Swings.Select(swing => swing.Motion), Is.Unique.And.Member(SwingMotion.Strike), $"{name}: each motion once, the strike among them");
            foreach (var swing in look.Swings)
            {
                Assert.That(swing.IsComplete, Is.True, $"{name}: {swing.Motion}, its hit frames rising inside it");
            }

            Assert.That(look.Tint.a, Is.GreaterThan(0f), $"{name}: tint");
        }
    }
}
