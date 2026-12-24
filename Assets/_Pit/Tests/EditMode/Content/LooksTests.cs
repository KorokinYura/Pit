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
    /// The shipped looks: complete for every class and enemy, the humanoid set (bodies, hair, beards, gear) cut from the
    /// new art's sheets, the redrawn enemies (rat, rat king, wolf, bandit, bandit archer) cut from theirs; only the fallback stays a
    /// placeholder.
    /// </summary>
    public sealed class LooksTests
    {
        private const string PresentationConfigPath = ShippedPresentation.ConfigPath;
        private const string TileSpritePath = "Assets/_Pit/Art/Placeholders/floor.png";
        private const string PlaceholderFolder = "Assets/_Pit/Art/Placeholders/Units/";
        private const string UnitsFolder = "Assets/_Pit/Art/Units/";
        private const string AtlasPath = "Assets/_Pit/Art/Placeholders/UnitsAtlas.spriteatlasv2";
        private const string ArtFolder = "Assets/_Pit/Art/";
        private const string ProjectilesFolder = ArtFolder + "Projectiles";
        private const float UnitPixelsPerUnit = 128f;
        private readonly string[] _beasts = { "rat", "rat_king", "wolf" };
        // Each redrawn enemy's sheet and the art manifest that names its clips, frame rates and hit frame.
        private readonly (string Name, string Manifest)[] _redrawnEnemies =
        {
            ("rat", "beasts.manifest.json"), ("rat_king", "beasts.manifest.json"), ("wolf", "beasts.manifest.json"), ("bandit", "bandit.manifest.json"),
            ("bandit_archer", "bandit_archer.manifest.json"),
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
            var bodies = new List<BodyLook> { appearance.MaleBody, appearance.FemaleBody };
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
                ["warrior"] = 30f, ["male body"] = 30f, ["female body"] = 30f, ["bandit"] = 30f, ["bandit_archer"] = 30f, ["rat"] = 34f, ["wolf"] = 46f, ["rat_king"] = 65f,
            };
            var appearance = ShippedAppearance();
            var looks = ShippedLooks();
            looks.Add(("male body", appearance.MaleBody, -1f));
            looks.Add(("female body", appearance.FemaleBody, -1f));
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

        /// <summary>The bandit swings a blade, its archer shoots, a beast bites; a class's look has none, since a character's is its weapon's.</summary>
        [Test]
        public void ShippedLooks_OnlyTheBanditHasATrail()
        {
            foreach (var (name, look, _) in ShippedLooks())
            {
                Assert.That(look.Trail, Is.EqualTo(name == "bandit" ? SwingTrail.Blade : SwingTrail.None), name);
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
        /// Both bodies share one rig (Yura, 2026-12-08): the female body's clips have the male body's frame counts and hit
        /// frame, and both are the warrior's rig, so every piece of gear, hairstyle and beard is drawn once and fits both.
        /// </summary>
        [Test]
        public void Bodies_ShareRig_SameFrameCounts()
        {
            var appearance = ShippedAppearance();
            var male = appearance.MaleBody;
            var female = appearance.FemaleBody;
            var warrior = WarriorLook();

            AssertComplete(male, "MaleBody");
            AssertComplete(female, "FemaleBody");
            foreach (var (name, maleClip, femaleClip, rigClip) in new[] { ("idle", male.Idle, female.Idle, warrior.Idle), ("walk", male.Walk, female.Walk, warrior.Walk), ("attack", male.Attack, female.Attack, warrior.Attack), ("die", male.Die, female.Die, warrior.Die), ("shoot", male.Shoot, female.Shoot, warrior.Shoot), ("cast", male.Cast, female.Cast, warrior.Cast) })
            {
                Assert.That(femaleClip.Frames, Has.Length.EqualTo(maleClip.Frames.Length), $"{name}: the female body's frames");
                Assert.That(maleClip.Frames, Has.Length.EqualTo(rigClip.Frames.Length), $"{name}: the humanoid rig's frames");
            }

            Assert.That(HitFrames(female), Is.EqualTo(HitFrames(male)), "one hit frame of each swing");
            foreach (var (body, sheet) in new[] { (male, "body_male"), (female, "body_female") })
            {
                foreach (var sprite in Sprites(body))
                {
                    Assert.That(AssetDatabase.GetAssetPath(sprite), Is.EqualTo(UnitsFolder + sheet + ".png"), sprite.name);
                    Assert.That(sprite.rect.size, Is.EqualTo(male.Idle.Frames[0].rect.size), $"{sprite.name}: one frame size on the rig");
                    Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), sprite.name);
                    Assert.That(sprite.pixelsPerUnit, Is.EqualTo(UnitPixelsPerUnit), sprite.name);
                    Assert.That(sprite.pivot.x, Is.EqualTo(sprite.rect.width / 2f).Within(1e-3f), sprite.name);
                    Assert.That(sprite.pivot.y, Is.EqualTo(0f).Within(1e-3f), sprite.name);
                }
            }
        }

        /// <summary>
        /// A character without an appearance (an old save's) is drawn with its class look: the warrior's is the male body,
        /// the same sprites, frame rates and hit frame, so it looks like a default character and its gear fits.
        /// </summary>
        [Test]
        public void WarriorClass_DrawnWithTheMaleBody()
        {
            var male = ShippedAppearance().MaleBody;
            var warrior = WarriorLook();

            foreach (var (name, classClip, bodyClip) in new[] { ("idle", warrior.Idle, male.Idle), ("walk", warrior.Walk, male.Walk), ("attack", warrior.Attack, male.Attack), ("die", warrior.Die, male.Die), ("shoot", warrior.Shoot, male.Shoot), ("cast", warrior.Cast, male.Cast) })
            {
                Assert.That(classClip.Frames, Is.EqualTo(bodyClip.Frames), $"{name}: the male body's frames");
                Assert.That(classClip.FramesPerSecond, Is.EqualTo(bodyClip.FramesPerSecond), $"{name}: the male body's frame rate");
            }

            Assert.That(HitFrames(warrior), Is.EqualTo(HitFrames(male)));
        }

        /// <summary>
        /// The new art replaced the humanoid placeholders (New look Task 10): the warrior, gear and appearance placeholder
        /// sheets are gone, so the atlas packs no unused sheet; so are the rat, rat king and wolf placeholders (New look
        /// Task 11) and the bandit's (New look Task 12). Only the fallback's sheet stays.
        /// </summary>
        [Test]
        public void ReplacedPlaceholderSheets_Removed()
        {
            Assert.That(AssetDatabase.LoadMainAssetAtPath(PlaceholderFolder + "warrior.png"), Is.Null, "the warrior placeholder");
            Assert.That(AssetDatabase.IsValidFolder("Assets/_Pit/Art/Placeholders/Gear"), Is.False, "the gear placeholders");
            Assert.That(AssetDatabase.IsValidFolder("Assets/_Pit/Art/Placeholders/Appearance"), Is.False, "the hair and beard placeholders");
            foreach (var (name, _) in _redrawnEnemies)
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

        /// <summary>
        /// Every shipped hairstyle (both bodies' lists) and beard has complete clips that fit both bodies (one shared rig,
        /// though a hairstyle is worn only by its body, decision 56), cut from the sheet named like its key with each frame
        /// as big as the body's matching frame and the same pivot, so it lies exactly over the body.
        /// </summary>
        [Test]
        public void ShippedHairAndBeards_FitBothBodies()
        {
            var appearance = ShippedAppearance();
            var options = new List<AppearanceOption>(appearance.MaleHairstyles);
            options.AddRange(appearance.FemaleHairstyles);
            options.AddRange(appearance.Beards);

            Assert.That(appearance.MaleHairstyles, Is.Not.Empty);
            Assert.That(appearance.FemaleHairstyles, Is.Not.Empty);
            Assert.That(appearance.Beards, Is.Not.Empty);
            foreach (var option in options)
            {
                Assert.That(option.Look.IsEmpty, Is.False, $"{option.Key}: drawn");
                AssertFitsRig(option.Look, appearance.MaleBody, $"{option.Key}: male");
                AssertFitsRig(option.Look, appearance.FemaleBody, $"{option.Key}: female");
                foreach (var (clip, body) in new[] { (option.Look.Idle, appearance.MaleBody.Idle), (option.Look.Walk, appearance.MaleBody.Walk), (option.Look.Attack, appearance.MaleBody.Attack), (option.Look.Die, appearance.MaleBody.Die), (option.Look.Shoot, appearance.MaleBody.Shoot), (option.Look.Cast, appearance.MaleBody.Cast) })
                {
                    for (int i = 0; i < body.Frames.Length; i++)
                    {
                        var sprite = clip.Frames[i];
                        string label = $"{option.Key}: {sprite.name}";
                        Assert.That(AssetDatabase.GetAssetPath(sprite), Is.EqualTo(UnitsFolder + option.Key + ".png"), label);
                        Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), label);
                        Assert.That(sprite.rect.size, Is.EqualTo(body.Frames[i].rect.size), label);
                        Assert.That(sprite.pivot, Is.EqualTo(body.Frames[i].pivot), label);
                    }
                }
            }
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

        /// <summary>
        /// Every shipped main-slot item has a look: complete worn clips (and off-hand clips for a one-handed weapon, over
        /// clips for a cloak) that fit the warrior's rig, each cut from a sheet of its own in the new art (drawn in its
        /// colors, so its tint is white: the sprites as drawn). This checks what ships, not a rule.
        /// </summary>
        [Test]
        public void EveryShippedMainSlotItem_HasCompleteGearLook()
        {
            var warrior = WarriorLook();
            foreach (var item in ShippedMainSlotItems())
            {
                Assert.That(item.Look.Worn.IsEmpty, Is.False, $"{item.name}: worn look");
                AssertFitsRig(item.Look.Worn, warrior, $"{item.name}: worn");
                bool isOneHanded = item.Equipment == EquipmentType.OneHandedWeapon;
                Assert.That(item.Look.OffHand.IsEmpty, Is.EqualTo(!isOneHanded), $"{item.name}: off-hand clips only for a one-handed weapon");
                if (isOneHanded)
                {
                    AssertFitsRig(item.Look.OffHand, warrior, $"{item.name}: off hand");
                }

                bool isCloak = item.Equipment == EquipmentType.Cloak;
                Assert.That(item.Look.Over.IsEmpty, Is.EqualTo(!isCloak), $"{item.name}: over clips only for a cloak");
                if (isCloak)
                {
                    AssertFitsRig(item.Look.Over, warrior, $"{item.name}: over");
                    Assert.That(Sprites(item.Look.Over).Select(AssetDatabase.GetAssetPath), Is.All.EqualTo($"{UnitsFolder}{item.name}_over.png"), $"{item.name}: over, its own sheet");
                }

                if (isOneHanded)
                {
                    Assert.That(Sprites(item.Look.OffHand).Select(AssetDatabase.GetAssetPath), Is.All.EqualTo($"{UnitsFolder}{item.name}_offhand.png"), $"{item.name}: off hand, its own sheet");
                }

                Assert.That(Sprites(item.Look.Worn).Select(AssetDatabase.GetAssetPath), Is.All.EqualTo($"{UnitsFolder}{item.name}.png"), $"{item.name}: a sheet of its own");
                Assert.That(item.Look.Tint, Is.EqualTo(Color.white), $"{item.name}: drawn in its own colors");
            }
        }

        /// <summary>
        /// Every shipped main-slot item's clips (worn, off hand, over) are the frames units.manifest.json names for its
        /// sheets, in index order, at the manifest's frame rates; a kind of clips the manifest gives no sheet is empty.
        /// </summary>
        [Test]
        public void EveryShippedMainSlotItem_CutAsTheManifestSays()
        {
            const string manifestFile = "units.manifest.json";
            var manifest = JObject.Parse(File.ReadAllText(UnitsFolder + manifestFile));
            foreach (var item in ShippedMainSlotItems())
            {
                var itemSheets = manifest["items"]?[item.name];
                Assert.That(itemSheets, Is.Not.Null, $"{manifestFile} names {item.name}'s sheets");
                foreach (var (kind, clips) in new[] { ("Worn", item.Look.Worn), ("OffHand", item.Look.OffHand), ("Over", item.Look.Over) })
                {
                    string? sheet = (string?)itemSheets![kind];
                    Assert.That(clips.IsEmpty, Is.EqualTo(sheet == null), $"{item.name}: {kind} clips only with a sheet in {manifestFile}");
                    if (sheet != null)
                    {
                        AssertCutFromSheet(manifest, manifestFile, sheet, clips.Idle, clips.Walk, clips.Attack, clips.Die, clips.Shoot, clips.Cast);
                    }
                }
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

        /// <summary>
        /// The gear sheets are cut like the warrior's: point filtered, 128 pixels per unit, every frame as big as the body's
        /// matching frame with the same pivot at the feet, so a gear frame lies exactly over its body frame.
        /// </summary>
        [Test]
        public void GearSheets_AlignedWithTheWarriorFrames()
        {
            var warrior = WarriorLook();
            foreach (var item in ShippedMainSlotItems())
            {
                foreach (var clips in new[] { item.Look.Worn, item.Look.OffHand, item.Look.Over })
                {
                    if (clips.IsEmpty)
                    {
                        continue;
                    }

                    foreach (var (gear, body) in new[] { (clips.Idle, warrior.Idle), (clips.Walk, warrior.Walk), (clips.Attack, warrior.Attack), (clips.Die, warrior.Die), (clips.Shoot, warrior.Shoot), (clips.Cast, warrior.Cast) })
                    {
                        // A piece may have no shooting or casting clip.
                        for (int i = 0; i < gear.Frames.Length; i++)
                        {
                            var sprite = gear.Frames[i];
                            var bodySprite = body.Frames[i];
                            string label = $"{item.name}: {sprite.name}";
                            Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), label);
                            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(UnitPixelsPerUnit), label);
                            Assert.That(sprite.rect.size, Is.EqualTo(bodySprite.rect.size), label);
                            Assert.That(sprite.pivot, Is.EqualTo(bodySprite.pivot), label);
                        }
                    }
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

            var sprites = new List<Sprite>(Sprites(config.FallbackLook));
            foreach (var (_, look, _) in ShippedLooks())
            {
                sprites.AddRange(Sprites(look));
            }

            foreach (var item in ShippedMainSlotItems())
            {
                sprites.AddRange(Sprites(item.Look.Worn));
                sprites.AddRange(Sprites(item.Look.OffHand));
                sprites.AddRange(Sprites(item.Look.Over));
            }

            sprites.AddRange(AppearanceSprites());
            foreach (var sprite in sprites)
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                Assert.That(packed.Exists(folder => path == folder || path.StartsWith(folder + "/")), Is.True, $"{sprite.name} ({path}) is packed by the units atlas");
            }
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
        /// The rat, the rat king and the wolf (New look Task 11), the bandit (New look Task 12) and its archer (Plan 06 M5) are redrawn in the new
        /// art: each cut from its own sheet in Art/Units, the frames in index order as their manifests (beasts.manifest.json,
        /// bandit.manifest.json, bandit_archer.manifest.json) name them, with the manifests' clip lengths, frame rates and hit frame, drawn in their own colors.
        /// </summary>
        [Test]
        public void RedrawnEnemies_CutFromTheNewArt()
        {
            var looks = ShippedLooks();
            foreach (var (name, manifestFile) in _redrawnEnemies)
            {
                var (_, look, _) = looks.Find(shipped => shipped.Name == name);
                Assert.That(look, Is.Not.Null, $"{name} ships with a look");
                var manifest = JObject.Parse(File.ReadAllText(UnitsFolder + manifestFile));
                AssertCutFromSheet(manifest, manifestFile, name, look.Idle, look.Walk, look.Attack, look.Die, look.Shoot, look.Cast);
                Assert.That(look.AttackHitFrame, Is.EqualTo((int)manifest["attackHitFrame"]!), name);
                Assert.That(look.Tint, Is.EqualTo(Color.white), $"{name}: drawn in its own colors");
            }
        }

        /// <summary>
        /// Every sheet of the units' manifest, the shooting and casting rows among them (Plan 07 M1), and the bandit archer's own
        /// are sliced into the frames their manifests name, in their places, with the pivot at the feet.
        /// </summary>
        [TestCase("units.manifest.json")]
        [TestCase("bandit_archer.manifest.json")]
        public void Sheets_CutAsTheirManifestsSay(string manifestFile)
        {
            var sheets = ((JObject)JObject.Parse(File.ReadAllText(UnitsFolder + manifestFile))["sheets"]!).Properties().ToArray();
            Assert.That(sheets, Is.Not.Empty);
            foreach (var sheet in sheets)
            {
                AssertCut(UnitsFolder + sheet.Name + ".png", (JArray)sheet.Value["frames"]!);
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

        /// <summary>Point filtered, the unit sheets' pixels per unit, pivot at the feet (bottom center).</summary>
        [Test]
        public void ShippedLooks_PointFilteredPivotAtFeet()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            var looks = ShippedLooks();
            looks.Add(("fallback", config.FallbackLook, -1f));
            foreach (var (name, look, _) in looks)
            {
                foreach (var sprite in Sprites(look))
                {
                    string label = $"{name}: {sprite.name}";
                    Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), label);
                    Assert.That(sprite.pixelsPerUnit, Is.EqualTo(UnitPixelsPerUnit), label);
                    Assert.That(sprite.pivot.x, Is.EqualTo(sprite.rect.width / 2f).Within(1e-3f), label);
                    Assert.That(sprite.pivot.y, Is.EqualTo(0f).Within(1e-3f), label);
                }
            }
        }

        /// <summary>
        /// A body is drawn larger than its physical body (Yura, 2026-12-08): about 1.5 times as wide as its footprint
        /// projects (a ground diameter is √2/2 as wide on screen on the 2:1 grid, so 2·r·√2/2 = r·√2), and never narrower.
        /// Both appearance bodies (and so every humanoid sheet, cut at their frame size) are about 1.5 times the warrior's
        /// footprint.
        /// </summary>
        [Test]
        public void ShippedBodies_DrawnLargerThanTheirFootprint()
        {
            foreach (var (name, look, radius) in ShippedLooks())
            {
                float footprint = radius * Mathf.Sqrt(2f);
                foreach (var sprite in Sprites(look))
                {
                    Assert.That(sprite.bounds.size.x / footprint, Is.GreaterThanOrEqualTo(1.4f), $"{name}: {sprite.name}");
                }
            }

            // The appearance bodies (the humanoid set's every sheet is cut at their frame size) on the warrior's footprint.
            var looks = ShippedLooks();
            var appearance = ShippedAppearance();
            float warriorRadius = looks.Find(shipped => shipped.Name == "warrior").Radius;
            looks.Add(("male body", appearance.MaleBody, warriorRadius));
            looks.Add(("female body", appearance.FemaleBody, warriorRadius));
            foreach (var name in new[] { "warrior", "male body", "female body", "rat", "rat_king", "wolf", "bandit", "bandit_archer" })
            {
                var (_, look, radius) = looks.Find(shipped => shipped.Name == name);
                foreach (var sprite in Sprites(look))
                {
                    Assert.That(sprite.bounds.size.x / (radius * Mathf.Sqrt(2f)), Is.EqualTo(1.5f).Within(0.1f), $"{name}: {sprite.name}");
                }
            }
        }

        /// <summary>
        /// The wolf and the bandit (Large maps Task 9) have complete looks (their sheets: <see cref="RedrawnEnemies_CutFromTheNewArt"/>):
        /// the wolf drawn about 1.3 times as wide as a rat, the bandit as wide as the humanoid rig (the warrior).
        /// </summary>
        [Test]
        public void ShippedLooks_WolfAndBandit_Complete()
        {
            var looks = ShippedLooks();
            float ratWidth = looks.Find(shipped => shipped.Name == "rat").Look.Idle.Frames[0].bounds.size.x;
            float warriorWidth = looks.Find(shipped => shipped.Name == "warrior").Look.Idle.Frames[0].bounds.size.x;

            foreach (var (name, width) in new[] { ("wolf", 1.3f * ratWidth), ("bandit", warriorWidth) })
            {
                var (_, look, _) = looks.Find(shipped => shipped.Name == name);
                Assert.That(look, Is.Not.Null, $"{name} ships with a look");
                AssertComplete(look, name);
                foreach (var sprite in Sprites(look))
                {
                    Assert.That(sprite.bounds.size.x, Is.EqualTo(width).Within(0.05f * width), $"{name}: {sprite.name}");
                }
            }
        }

        /// <summary>
        /// An enemy whose zone has more than one cell has a radius under half a cell, so two of them on neighboring cells
        /// (1.0 apart) don't touch. A one-cell zone has no neighboring cells.
        /// </summary>
        [Test]
        public void ShippedEnemies_OnNeighboringZoneCells_DontTouch()
        {
            var definitions = new ContentAssetConverter(new MapReader()).Convert(new ShippedContent().LoadCatalog().Assets);
            var zones = definitions.Locations.SelectMany(location => location.SpawnZones).Where(zone => zone.Cells.Count > 1).ToList();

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
            float ratWidth = rat.Idle.Frames[0].bounds.size.x;

            foreach (var sprite in Sprites(king))
            {
                Assert.That(sprite.bounds.size.x / ratWidth, Is.EqualTo(2f).Within(0.15f), sprite.name);
            }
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
        /// Every sheet a shipped look (a body, the fallback, an item) is cut from has the unit sheets' pixels per unit,
        /// twice the map tiles' (one art cell keeps its world size, with twice the detail).
        /// </summary>
        [Test]
        public void UnitAndGearSheets_At128PixelsPerUnit()
        {
            var tile = AssetDatabase.LoadAssetAtPath<Sprite>(TileSpritePath);
            Assert.That(tile, Is.Not.Null, "a placeholder map tile");
            Assert.That(UnitPixelsPerUnit, Is.EqualTo(2f * tile.pixelsPerUnit), "twice the map tiles' pixels per unit");
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            var sprites = new List<Sprite>(Sprites(config.FallbackLook));
            foreach (var (_, look, _) in ShippedLooks())
            {
                sprites.AddRange(Sprites(look));
            }

            foreach (var item in ShippedMainSlotItems())
            {
                sprites.AddRange(Sprites(item.Look.Worn));
                sprites.AddRange(Sprites(item.Look.OffHand));
                sprites.AddRange(Sprites(item.Look.Over));
            }

            sprites.AddRange(AppearanceSprites());
            var sheets = new HashSet<string>();
            foreach (var sprite in sprites)
            {
                sheets.Add(AssetDatabase.GetAssetPath(sprite));
            }

            Assert.That(sheets, Is.Not.Empty);
            foreach (var path in sheets)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(UnitPixelsPerUnit), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is Sprite sprite)
                    {
                        Assert.That(sprite.pixelsPerUnit, Is.EqualTo(UnitPixelsPerUnit), $"{path}: {sprite.name}");
                    }
                }
            }
        }

        /// <summary>
        /// The beasts' frames are cut at the body's top (no transparent rows above it), so the health bar, placed above the
        /// first idle frame's top, sits right above the body. The humanoid frames keep room above the head for the helmet
        /// layer (<see cref="Bandit_CutJustAboveAHelmetsTop"/>).
        /// </summary>
        [Test]
        public void Beasts_CutAtTheBodyTop()
        {
            foreach (var name in _beasts)
            {
                var look = ShippedLooks().Find(shipped => shipped.Name == name).Look;
                var pixels = LoadSheet(UnitsFolder + name + ".png");
                try
                {
                    foreach (var sprite in Sprites(look))
                    {
                        Assert.That(RowsAboveTheTop(pixels, sprite.rect), Is.Zero, $"{name}: {sprite.name} has transparent rows above the body");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(pixels);
                }
            }
        }

        /// <summary>
        /// The bandit shares the humanoid frame (every frame the rig's size, the male body's), so it is cut like the humanoid
        /// set: just above a helmet's top. Its hood
        /// never rises above the tallest shipped helmet's top in the same frame, and on the first idle frame (where the
        /// health bar sits) it reaches exactly that top, so the bar sits right above the hood as above a helmet.
        /// </summary>
        [Test]
        public void Bandit_CutJustAboveAHelmetsTop()
        {
            var bandit = ShippedLooks().Find(shipped => shipped.Name == "bandit").Look;
            var helmets = ShippedMainSlotItems().FindAll(item => item.Equipment == EquipmentType.Helmet);
            Assert.That(helmets, Is.Not.Empty, "a shipped helmet");
            var sheets = new Dictionary<string, Texture2D>();
            try
            {
                var banditFrames = new List<Sprite>(Sprites(bandit));
                var rigFrame = ShippedAppearance().MaleBody.Idle.Frames[0].rect.size;
                foreach (var sprite in banditFrames)
                {
                    Assert.That(sprite.rect.size, Is.EqualTo(rigFrame), $"{sprite.name}: the humanoid rig's frame size");
                }

                var helmetTops = new int[banditFrames.Count];
                for (int i = 0; i < helmetTops.Length; i++)
                {
                    helmetTops[i] = int.MaxValue;
                }

                foreach (var helmet in helmets)
                {
                    // The bandit neither shoots nor casts: a helmet's clips for those come after the ones it has too.
                    var frames = Sprites(helmet.Look.Worn).Take(banditFrames.Count).ToList();
                    Assert.That(frames, Has.Count.EqualTo(banditFrames.Count), $"{helmet.name}: the humanoid rig's frames");
                    for (int i = 0; i < frames.Count; i++)
                    {
                        helmetTops[i] = Mathf.Min(helmetTops[i], RowsAboveTheTop(Sheet(sheets, frames[i]), frames[i].rect));
                    }
                }

                for (int i = 0; i < banditFrames.Count; i++)
                {
                    var sprite = banditFrames[i];
                    Assert.That(RowsAboveTheTop(Sheet(sheets, sprite), sprite.rect), Is.GreaterThanOrEqualTo(helmetTops[i]), $"{sprite.name} rises above a helmet's top");
                }

                Assert.That(RowsAboveTheTop(Sheet(sheets, banditFrames[0]), banditFrames[0].rect), Is.EqualTo(helmetTops[0]), "the first idle frame is cut just above a helmet's top");
            }
            finally
            {
                foreach (var pixels in sheets.Values)
                {
                    Object.DestroyImmediate(pixels);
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
            var gear = new GearClips
            {
                Idle = rig.CreateClip(body.Idle.Frames.Length),
                Walk = rig.CreateClip(body.Walk.Frames.Length - 1),
                Attack = rig.CreateClip(body.Attack.Frames.Length),
                Die = new SpriteClip(),
            };

            Assert.That(gear.Misfits(body), Is.EqualTo(new[] { "Walk", "Die" }));
            Assert.That(gear.Fits(body), Is.False);

            gear.Walk = rig.CreateClip(body.Walk.Frames.Length);
            gear.Die = rig.CreateClip(body.Die.Frames.Length);

            Assert.That(gear.Misfits(body), Is.Empty);
            Assert.That(gear.Fits(body), Is.True);
        }

        /// <summary>
        /// A shooting or casting clip may be missing, but one that is there has the body's length; a body without such a clip never
        /// plays it, so the gear's doesn't matter.
        /// </summary>
        [Test]
        public void GearClips_Misfits_ShootAndCastOptional()
        {
            using var rig = new PresentationRig();
            var body = rig.CreateShootingLook();
            var gear = new GearClips { Idle = body.Idle, Walk = body.Walk, Attack = body.Attack, Die = body.Die };
            Assert.That(gear.Misfits(body), Is.Empty, "neither clip");

            gear.Shoot = rig.CreateClip(body.Shoot.Frames.Length - 1);
            gear.Cast = rig.CreateClip(body.Cast.Frames.Length);
            gear.Cast.Frames[0] = null!;
            Assert.That(gear.Misfits(body), Is.EqualTo(new[] { "Shoot", "Cast" }));
            Assert.That(gear.Misfits(rig.Config.FallbackLook), Is.Empty, "a body that has neither");

            gear.Shoot = rig.CreateClip(body.Shoot.Frames.Length);
            gear.Cast = rig.CreateClip(body.Cast.Frames.Length);
            Assert.That(gear.Misfits(body), Is.Empty);
        }

        /// <summary>
        /// Whatever a character of any class looks like and wears besides what it holds, it can shoot and cast in it: both clips are
        /// there and as long as the body's, and the bodies' hits land on the manifest's frames.
        /// </summary>
        [Test]
        public void EveryBodyHairBeardAndGarment_HasShootAndCast()
        {
            var manifest = JObject.Parse(File.ReadAllText(UnitsFolder + "units.manifest.json"));
            var appearance = ShippedAppearance();
            var bodies = new List<(string Name, BodyLook Look)> { ("male body", appearance.MaleBody), ("female body", appearance.FemaleBody) };
            bodies.AddRange(new ShippedContent().LoadCatalog().Assets.OfType<ClassAsset>().Select(characterClass => (characterClass.name, characterClass.Look)));
            foreach (var (name, look) in bodies)
            {
                Assert.That(look.IsShootComplete, Is.True, $"{name}: shoot");
                Assert.That(look.IsCastComplete, Is.True, $"{name}: cast");
                Assert.That(look.ShootHitFrame, Is.EqualTo((int)manifest["hitFrames"]!["shoot"]!), name);
                Assert.That(look.CastHitFrame, Is.EqualTo((int)manifest["hitFrames"]!["cast"]!), name);
            }

            foreach (var option in appearance.MaleHairstyles.Concat(appearance.FemaleHairstyles).Concat(appearance.Beards))
            {
                AssertShootsAndCasts(option.Look, option.Key);
            }

            foreach (var item in ShippedMainSlotItems().Where(item => !IsHeld(item)))
            {
                AssertShootsAndCasts(item.Look.Worn, item.name);
                if (item.Equipment == EquipmentType.Cloak)
                {
                    AssertShootsAndCasts(item.Look.Over, $"{item.name}: over");
                }
            }
        }

        [Test]
        public void EveryBow_HasBoth()
        {
            var bows = ShippedMainSlotItems().FindAll(IsBow);
            Assert.That(bows, Is.Not.Empty);
            foreach (var bow in bows)
            {
                AssertShootsAndCasts(bow.Look.Worn, bow.name);
            }
        }

        /// <summary>What no arrow is shot from is only cast with, in either hand.</summary>
        [Test]
        public void EveryOtherHeldItem_HasCast()
        {
            var body = ShippedAppearance().MaleBody;
            var held = ShippedMainSlotItems().FindAll(item => IsHeld(item) && !IsBow(item));
            Assert.That(held.Select(item => item.Equipment), Is.SupersetOf(new[] { EquipmentType.OneHandedWeapon, EquipmentType.TwoHandedWeapon, EquipmentType.Shield }), "precondition");
            foreach (var item in held)
            {
                Assert.That(item.Look.Worn.Cast.Frames, Has.Length.EqualTo(body.Cast.Frames.Length), item.name);
                if (item.Equipment == EquipmentType.OneHandedWeapon)
                {
                    Assert.That(item.Look.OffHand.Cast.Frames, Has.Length.EqualTo(body.Cast.Frames.Length), $"{item.name}: off hand");
                }
            }
        }

        /// <summary>
        /// A character's projectile leaves a bow in a shot (the bow's own attack, a skill tied to bows) and any other weapon in a
        /// cast. An enemy's has no clip of its own, so it strikes.
        /// </summary>
        [Test]
        public void EverySkillThatFlies_NamesItsMotion()
        {
            const WeaponType bows = WeaponType.PhysicalBow | WeaponType.MagicBow;
            var assets = new ShippedContent().LoadCatalog().Assets;
            var ofEnemies = assets.OfType<EnemyAsset>().SelectMany(enemy => enemy.Skills.Append(enemy.BasicAttack)).ToHashSet();
            var ofBows = assets.OfType<ItemAsset>().Where(IsBow).Select(item => item.BasicAttack).ToHashSet();
            var flying = assets.OfType<SkillAsset>().Where(skill => skill.ProjectileSpeed > 0f).ToList();
            Assert.That(flying, Is.Not.Empty);
            foreach (var skill in flying)
            {
                bool isShot = ofBows.Contains(skill) || (skill.Weapons != WeaponType.None && (skill.Weapons & ~bows) == WeaponType.None);
                var motion = ofEnemies.Contains(skill) ? SwingMotion.Strike : isShot ? SwingMotion.Shoot : SwingMotion.Cast;
                Assert.That(skill.Motion, Is.EqualTo(motion), skill.name);
            }
        }

        /// <summary>The shots and casts that no projectile gives away, and some skills that strike.</summary>
        [TestCase("rain_of_arrows", SwingMotion.Shoot)]
        [TestCase("force_wave", SwingMotion.Cast)]
        [TestCase("heal", SwingMotion.Cast)]
        [TestCase("resurrection", SwingMotion.Cast)]
        [TestCase("slash", SwingMotion.Strike)]
        [TestCase("spark_strike", SwingMotion.Strike)]
        [TestCase("hunters_zeal", SwingMotion.Strike)]
        [TestCase("bandit_shot", SwingMotion.Strike)]
        public void Skill_NamesItsMotion(string key, SwingMotion motion)
        {
            var skill = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(asset => asset.name == key);
            Assert.That(skill.Motion, Is.EqualTo(motion));
        }

        /// <summary>
        /// Every shipped main-slot item's look fits the humanoid rig: its worn clips (and the off-hand clips of every
        /// one-handed weapon) have as many frames per clip as the warrior's body. An item with no frames at
        /// all in a clip set has no look of that kind and is not drawn, which is no rig mismatch (whether every item has a
        /// look is checked apart).
        /// </summary>
        [Test]
        public void EveryShippedGearLook_MatchesTheHumanoidRig()
        {
            BodyLook? warrior = null;
            var items = new List<ItemAsset>();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is ClassAsset { name: "warrior" } characterClass)
                {
                    warrior = characterClass.Look;
                }
                else if (asset is ItemAsset item && default(EquipmentFit).IsMain(item.Equipment))
                {
                    items.Add(item);
                }
            }

            Assert.That(warrior, Is.Not.Null, "the warrior is the humanoid rig");
            Assert.That(items, Is.Not.Empty);
            foreach (var item in items)
            {
                Assert.That(item.Look, Is.Not.Null, item.name);
                AssertFitsRig(item.Look.Worn, warrior!, $"{item.name}: worn");
                if (item.Equipment == EquipmentType.OneHandedWeapon)
                {
                    AssertFitsRig(item.Look.OffHand, warrior!, $"{item.name}: off hand");
                }

                AssertFitsRig(item.Look.Over, warrior!, $"{item.name}: over");
            }
        }

        /// <summary>The sheet's sprites are these frames and no others, unfiltered, each with its pivot at the feet.</summary>
        private void AssertCut(string path, JArray frames)
        {
            var expected = frames.Select(frame => ((string?)frame["name"], new Rect((float)frame["x"]!, (float)frame["y"]!, (float)frame["width"]!, (float)frame["height"]!))).ToArray();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();

            Assert.That(expected, Is.Not.Empty, path);
            Assert.That(sprites.Select(sprite => (sprite.name, sprite.rect)), Is.EquivalentTo(expected), path);
            foreach (var sprite in sprites)
            {
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(UnitPixelsPerUnit), sprite.name);
                Assert.That(sprite.pivot, Is.EqualTo(new Vector2(sprite.rect.width / 2f, 0f)), sprite.name);
            }

            AssertUnfiltered((TextureImporter)AssetImporter.GetAtPath(path), path);
        }

        /// <summary>The import of pixel art: its pixels as drawn.</summary>
        private void AssertUnfiltered(TextureImporter importer, string path)
        {
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
            Assert.That(importer.mipmapEnabled, Is.False, path);
        }

        private void AssertFitsRig(GearClips clips, BodyLook rig, string name)
        {
            if (clips.IsEmpty)
            {
                return;
            }

            foreach (var (gear, body, clip) in new[] { (clips.Idle, rig.Idle, "idle"), (clips.Walk, rig.Walk, "walk"), (clips.Attack, rig.Attack, "attack"), (clips.Die, rig.Die, "die") })
            {
                Assert.That(gear.Frames, Has.Length.EqualTo(body.Frames.Length), $"{name} {clip} frames");
                Assert.That(gear.IsComplete, Is.True, $"{name} {clip}: no missing sprite");
            }

            Assert.That(clips.Fits(rig), Is.True, name);
        }

        /// <summary>
        /// The clips are the sheet's frames as its manifest names them: in index order, of its clip lengths and frame rates; the
        /// shooting and casting ones are empty when the sheet has no such rows.
        /// </summary>
        private void AssertCutFromSheet(JObject manifest, string manifestFile, string name, SpriteClip idle, SpriteClip walk, SpriteClip attack, SpriteClip die, SpriteClip shoot, SpriteClip cast)
        {
            var sheet = manifest["sheets"]?[name];
            Assert.That(sheet, Is.Not.Null, $"{manifestFile} names the {name} sheet");
            foreach (var (clip, sprites) in new[] { ("idle", idle), ("walk", walk), ("attack", attack), ("die", die), ("shoot", shoot), ("cast", cast) })
            {
                var frameNames = sheet!["frames"]!.Where(frame => (string?)frame["clip"] == clip).OrderBy(frame => (int)frame["index"]!).Select(frame => (string?)frame["name"]).ToArray();
                if (frameNames.Length == 0 && (clip == "shoot" || clip == "cast"))
                {
                    Assert.That(sprites.Frames, Is.Empty, $"{name} {clip}: not in {manifestFile}");
                    continue;
                }

                Assert.That(frameNames, Has.Length.EqualTo((int)manifest["clips"]![clip]!), $"{manifestFile}: {name} {clip} frames as its clip length");
                Assert.That(sprites.Frames.Select(frame => frame.name), Is.EqualTo(frameNames), $"{name} {clip}: the manifest's frames in index order");
                Assert.That(sprites.FramesPerSecond, Is.EqualTo((float)manifest["frameRates"]![clip]!), $"{name} {clip} frame rate");
                foreach (var frame in sprites.Frames)
                {
                    Assert.That(AssetDatabase.GetAssetPath(frame), Is.EqualTo(UnitsFolder + name + ".png"), frame.name);
                }
            }
        }

        private bool IsHeld(ItemAsset item) => item.Equipment is EquipmentType.OneHandedWeapon or EquipmentType.TwoHandedWeapon or EquipmentType.Shield;

        private bool IsBow(ItemAsset item) => item.Weapon is WeaponType.PhysicalBow or WeaponType.MagicBow;

        /// <summary>The frames on which the look's strike, shot and cast land.</summary>
        private (int Attack, int Shoot, int Cast) HitFrames(BodyLook look) => (look.AttackHitFrame, look.ShootHitFrame, look.CastHitFrame);

        private void AssertShootsAndCasts(GearClips clips, string name)
        {
            var body = ShippedAppearance().MaleBody;
            Assert.That(clips.Shoot.Frames, Has.Length.EqualTo(body.Shoot.Frames.Length), $"{name}: shoot");
            Assert.That(clips.Cast.Frames, Has.Length.EqualTo(body.Cast.Frames.Length), $"{name}: cast");
            Assert.That(clips.Fits(body), Is.True, name);
        }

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

        /// <summary>The sprite's sheet, loaded once per test into <paramref name="sheets"/>.</summary>
        private Texture2D Sheet(Dictionary<string, Texture2D> sheets, Sprite sprite)
        {
            string path = AssetDatabase.GetAssetPath(sprite);
            if (!sheets.TryGetValue(path, out var pixels))
            {
                pixels = LoadSheet(path);
                sheets.Add(path, pixels);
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
            var sprites = new List<Sprite>(Sprites(appearance.MaleBody));
            sprites.AddRange(Sprites(appearance.FemaleBody));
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

        private BodyLook WarriorLook()
        {
            var warrior = ShippedLooks().Find(look => look.Name == "warrior");
            Assert.That(warrior.Look, Is.Not.Null, "the warrior is the humanoid rig");
            return warrior.Look;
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

        private IEnumerable<Sprite> Sprites(GearClips clips)
        {
            foreach (var clip in new[] { clips.Idle, clips.Walk, clips.Attack, clips.Die, clips.Shoot, clips.Cast })
            {
                foreach (var sprite in clip.Frames)
                {
                    yield return sprite;
                }
            }
        }

        private float SecondsOf(SpriteClip clip) => clip.Frames.Length / clip.FramesPerSecond;

        /// <summary>Each shipped class and enemy: its key, its look and its body radius.</summary>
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
                    case EnemyAsset enemy:
                        looks.Add((enemy.name, enemy.Look, enemy.BodyRadius));
                        break;
                }
            }

            return looks;
        }

        private IEnumerable<Sprite> Sprites(BodyLook look)
        {
            foreach (var clip in new[] { look.Idle, look.Walk, look.Attack, look.Die, look.Shoot, look.Cast })
            {
                foreach (var sprite in clip.Frames)
                {
                    yield return sprite;
                }
            }
        }

        private void AssertComplete(BodyLook look, string name)
        {
            Assert.That(look, Is.Not.Null, name);
            Assert.That(look.Idle.IsComplete, Is.True, $"{name}: idle");
            Assert.That(look.Walk.IsComplete, Is.True, $"{name}: walk");
            Assert.That(look.Attack.IsComplete, Is.True, $"{name}: attack");
            Assert.That(look.Die.IsComplete, Is.True, $"{name}: die");
            Assert.That(look.IsAttackComplete, Is.True, $"{name}: the hit frame is inside the attack clip");
            Assert.That(look.Tint.a, Is.GreaterThan(0f), $"{name}: tint");
        }
    }
}
