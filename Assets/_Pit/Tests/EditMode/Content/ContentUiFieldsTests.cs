using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;
using Hash128 = Unity.Entities.Hash128;
using Object = UnityEngine.Object;

namespace Pit.Tests.Content
{
    /// <summary>The interface's content fields: every item, character skill and effect has its icon, display name and description, every location and class its display name, every class its icon, and the simulation never sees them.</summary>
    public sealed class ContentUiFieldsTests
    {
        private const string AtlasPath = "Assets/_Pit/Art/UI/UiAtlas.spriteatlasv2";
        private const string UnitsManifestPath = "Assets/_Pit/Art/People/people.manifest.json";
        private const float IconSize = 32f;
        private const string Digit = "[0-9]";
        private readonly List<ScriptableObject> _created = new List<ScriptableObject>();

        [TearDown]
        public void DestroyAssets()
        {
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
        }

        [Test]
        public void EveryShippedItem_HasIconNameAndDescription()
        {
            var items = Items();

            Assert.That(items, Is.Not.Empty);
            foreach (var item in items)
            {
                AssertShown(item.name, item.Icon, item.DisplayName, item.Description, item.name);
            }
        }

        /// <summary>The item card wraps a description in noparse, which a closing noparse tag ("&lt;/noparse", any case, any end) would end early.</summary>
        [Test]
        public void EveryShippedItem_DescriptionHasNoNoparseEnd()
        {
            foreach (var item in Items())
            {
                Assert.That(item.Description, Does.Not.Contain("</noparse").IgnoreCase, item.name);
            }
        }

        /// <summary>
        /// The tooltip's body reads markup too (Plan 06 M2 Task 3) and wraps the content's words in noparse: a skill's or an
        /// effect's description, a book's name among a skill's needs, a class's name in a member's tooltip. None of the
        /// content's names and descriptions may end it early.
        /// </summary>
        [Test]
        public void ContentWords_HaveNoNoparseEnd()
        {
            var words = new List<(string Where, string Text)>();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                switch (asset)
                {
                    case ItemAsset item:
                        words.Add((item.name, item.DisplayName));
                        words.Add((item.name, item.Description));
                        break;
                    case SkillAsset skill:
                        words.Add((skill.name, skill.DisplayName));
                        words.Add((skill.name, skill.Description));
                        words.Add((skill.name, skill.UpgradedName));
                        break;
                    case EffectAsset effect:
                        words.Add((effect.name, effect.DisplayName));
                        words.Add((effect.name, effect.Description));
                        break;
                    case ClassAsset characterClass:
                        words.Add((characterClass.name, characterClass.DisplayName));
                        break;
                    case SetAsset set:
                        words.Add((set.name, set.DisplayName));
                        break;
                }
            }

            Assert.That(words, Is.Not.Empty);
            foreach (var (where, text) in words)
            {
                Assert.That(text, Does.Not.Contain("</noparse").IgnoreCase, where);
            }
        }

        [Test]
        public void EveryStatType_InShippedStatLines()
        {
            var lines = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath).StatLines;
            var tooltipOnlyPercents = new[] { StatType.DamageDealt, StatType.Resistance, StatType.ShotMagic, StatType.HealDealt };
            var tooltipOnly = tooltipOnlyPercents.Concat(new[] { StatType.HpRegen, StatType.ManaRegen, StatType.ShotRange }).ToArray();

            Assert.That(lines.Select(line => line.Stat), Is.EquivalentTo(Enum.GetValues(typeof(StatType)).Cast<StatType>()));
            Assert.That(lines.Take(6).Select(line => line.Stat), Is.EqualTo(new[] { StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence, StatType.Wisdom, StatType.Willpower }), "the base stats first");
            foreach (var line in lines)
            {
                Assert.That(line.Name, Is.Not.Empty, line.Stat.ToString());
                Assert.That(line.Description, Is.Not.Empty, line.Stat.ToString());
                bool isPermille = line.Stat == StatType.BasicCritChance || line.Stat == StatType.PhysicalCritChance || line.Stat == StatType.MagicCritChance || line.Stat == StatType.BlockChance;
                Assert.That(line.Format == StatFormat.PermilleAsPercent, Is.EqualTo(isPermille), line.Stat.ToString());
                bool isRegeneration = line.Stat == StatType.HpRegen || line.Stat == StatType.ManaRegen;
                Assert.That(line.Format == StatFormat.PerInterval, Is.EqualTo(isRegeneration), line.Stat.ToString());
                bool isPercent = line.Stat.ToString().EndsWith("Speed") || line.Stat.ToString().EndsWith("Power") || tooltipOnlyPercents.Contains(line.Stat);
                Assert.That(line.Format == StatFormat.Percent, Is.EqualTo(isPercent), line.Stat.ToString());
                Assert.That(line.Format == StatFormat.Tiles, Is.EqualTo(line.Stat == StatType.ShotRange), line.Stat.ToString());
                Assert.That(line.IsInTooltipsOnly, Is.EqualTo(tooltipOnly.Contains(line.Stat)), line.Stat.ToString());
            }
        }

        /// <summary>The stats window's groups (Yura, 2026-12-27), and with them the order in which an item's texts name its stats.</summary>
        [Test]
        public void ShippedStatLines_InGroups()
        {
            var groups = new List<List<StatType>> { new List<StatType>() };
            foreach (var line in AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath).StatLines.Where(line => !line.IsInTooltipsOnly))
            {
                if (line.StartsGroup)
                {
                    groups.Add(new List<StatType>());
                }

                groups[^1].Add(line.Stat);
            }

            Assert.That(groups, Is.EqualTo(new[]
            {
                new[] { StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence, StatType.Wisdom, StatType.Willpower },
                new[] { StatType.MaxHp, StatType.MaxMana },
                new[] { StatType.Attack, StatType.MagicAttack },
                new[] { StatType.Defense, StatType.MagicDefense, StatType.BlockChance, StatType.BlockDefense, StatType.DebuffResist },
                new[] { StatType.AttackSpeed, StatType.CastSpeed, StatType.MoveSpeed },
                new[] { StatType.BasicCritChance, StatType.BasicCritPower, StatType.PhysicalCritChance, StatType.PhysicalCritPower, StatType.MagicCritChance, StatType.MagicCritPower },
            }));
        }

        [Test]
        public void EveryCharacterSkill_HasIconNameAndDescription()
        {
            var skills = CharacterSkills();

            Assert.That(skills, Is.Not.Empty);
            foreach (var skill in skills)
            {
                AssertShown(skill.name, skill.Icon, skill.DisplayName, skill.Description);
            }
        }

        /// <summary>What the shipped upgrades make their skills be called (Yura, 2026-12-23), written as a display name is.</summary>
        [Test]
        public void EveryUpgradedName_Shipped()
        {
            var names = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>()
                .Where(skill => skill.UpgradedSkill != null || skill.UpgradedName.Length > 0)
                .Select(skill => (skill.name, skill.UpgradedName));

            Assert.That(names, Is.EquivalentTo(new[] { ("second_spin", "Double blade storm"), ("bursting_shot", "Bursting power shot"), ("ignite", "") }));
        }

        /// <summary>The skills window lists a class's skills but its basic attack under their category's header, in the tab of their kind.</summary>
        [Test]
        public void Content_ClassAndLearnableSkills_HaveCategoryOfTheirKind()
        {
            var categories = new SkillCategories();
            var classes = new ShippedContent().LoadCatalog().Assets.OfType<ClassAsset>().ToList();
            int count = 0;
            foreach (var characterClass in classes)
            {
                var listed = characterClass.Skills.Where(skill => skill != characterClass.BasicAttack).Concat(characterClass.Learnable.Select(learnable => learnable.Skill!));
                foreach (var skill in listed)
                {
                    Assert.That(categories.Of(skill.IsPassive), Does.Contain(skill.Category), $"{characterClass.name}: {skill.name}");
                    count++;
                }

                Assert.That(characterClass.BasicAttack!.Category, Is.EqualTo(SkillCategory.None), $"{characterClass.name}: the basic attack is listed nowhere");
            }

            Assert.That(count, Is.GreaterThan(0));
        }

        /// <summary>Dual wield (decision 7 of Plan 05's M3c): a Weapon passive the warrior learns without a book; its other needs are the content's.</summary>
        [Test]
        public void Shipped_DualWield_WarriorLearnsThePassive()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var dualWield = assets.OfType<SkillAsset>().Single(skill => skill.name == "dual_wield");
            var learnable = assets.OfType<ClassAsset>().Single(characterClass => characterClass.name == "warrior").Learnable.Single(entry => entry.Skill == dualWield);

            Assert.That((dualWield.IsPassive, dualWield.PairedWeapons, dualWield.Category), Is.EqualTo((true, WeaponType.OneHandedSword, SkillCategory.Weapon)));
            Assert.That((dualWield.DisplayName, dualWield.Description), Is.EqualTo(("Dual wield", "Fights with a sword in each hand. Basic attacks use both, a little slower.")));
            Assert.That(dualWield.Icon, Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Icons/Skills/dual_wield.png")));
            Assert.That(learnable.Book == null, Is.True, "no book");
        }

        /// <summary>What the interface shows of the warrior's skills that came with its weapons; Crushing blow keeps the key of Whirlwind.</summary>
        [TestCase("rend", "Rend", "A jagged cut that leaves the enemy bleeding.", SkillCategory.Physical)]
        [TestCase("whirlwind", "Crushing blow", "Brings a two-handed weapon down on one enemy with all its weight.", SkillCategory.Physical)]
        [TestCase("parry", "Parry", "Catches blows between two swords, and sometimes strikes back at once.", SkillCategory.Weapon)]
        public void Shipped_WarriorByWeapon_NamesAndIcons(string key, string displayName, string description, SkillCategory category)
        {
            var skill = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().SingleOrDefault(asset => asset.name == key);

            Assert.That(skill, Is.Not.Null, $"{key} ships");
            Assert.That((skill!.DisplayName, skill.Description, skill.Category), Is.EqualTo((displayName, description, category)));
            Assert.That(skill.Icon, Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Pit/Art/Icons/Skills/{key}.png")));
        }

        [Test]
        public void EveryShippedLocationAndClass_HasDisplayName()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var locations = assets.OfType<LocationAsset>().Select(location => (location.name, location.DisplayName)).ToList();
            var classes = assets.OfType<ClassAsset>().Select(characterClass => (characterClass.name, characterClass.DisplayName)).ToList();

            Assert.That(locations, Is.EquivalentTo(new[] { ("hub", "Village"), ("field", "Old field"), ("cellar", "Rat cellar"), ("outpost", "Outpost"), ("fields", "Fields"), ("old_forest", "Old forest"), ("pack_leader_den", "Pack leader's den") }));
            Assert.That(classes, Is.EquivalentTo(new[] { ("warrior", "Warrior"), ("archer", "Archer"), ("arcane_archer", "Arcane archer"), ("elemental_mage", "Elemental mage"), ("healer", "Cleric"), ("guardian", "Guardian") }));
        }

        /// <summary>The item card names an armor piece's set (Plan 06 M2 Task 6).</summary>
        [Test]
        public void EveryShippedSet_HasDisplayName()
        {
            var sets = new ShippedContent().LoadCatalog().Assets.OfType<SetAsset>().Select(set => (set.name, set.DisplayName)).ToList();

            Assert.That(sets, Is.EquivalentTo(new[]
            {
                ("cloth_set", "Cloth set"), ("militia_robe_set", "Militia robe set"), ("boarhide_set", "Boarhide set"), ("militia_armor_set", "Militia armor set"),
                ("greywatch_robe_set", "Greywatch robe set"), ("greywatch_leathers_set", "Greywatch leathers set"), ("greywatch_armor_set", "Greywatch armor set"),
            }));
        }

        [Test]
        public void EveryShippedQuestAndEnemy_HasDisplayName()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var quests = assets.OfType<QuestAsset>().Select(quest => (quest.name, quest.DisplayName)).ToList();
            var enemies = assets.OfType<EnemyAsset>().Select(enemy => (enemy.name, enemy.DisplayName)).ToList();

            Assert.That(quests, Is.EquivalentTo(new[] { ("king_slayer", "King slayer"), ("rat_hunt", "Rat hunt"), ("tail_collector", "Tail collector"), ("veteran", "Veteran"), ("report_to_the_sergeant", "Report to the sergeant"), ("straw_man", "Straw man"), ("rats_in_the_stores", "Rats in the stores"), ("worth_teaching", "Worth teaching"), ("without_thinking", "Without thinking"), ("no_water_today", "No water today"), ("nothing_stays_buried", "Nothing stays buried"), ("fat_on_our_bread", "Fat on our bread"), ("the_rat_king", "The rat king"), ("something_to_hold", "Something to hold"), ("two_is_a_company", "Two is a company"), ("bread_for_an_army", "Bread for an army"), ("meat_will_do", "Meat will do"), ("boars_again", "Boars again"), ("nobodys_dogs", "Nobody's dogs"), ("tusks_for_the_fence", "Tusks for the fence"), ("timber", "Timber"), ("the_pack_leader", "The pack leader"), ("wolves_again", "Wolves again"), ("webs_in_the_crowns", "Webs in the crowns"), ("winter_coats", "Winter coats") }));
            Assert.That(enemies, Is.EquivalentTo(new[] { ("rat", "Rat"), ("rat_king", "Rat king"), ("wolf", "Wolf"), ("viper", "Viper"), ("fox", "Fox"), ("big_rat", "Big rat"), ("bandit", "Bandit"), ("bandit_archer", "Bandit archer"), ("training_dummy", "Training dummy"), ("young_boar", "Young boar"), ("boar", "Boar"), ("wild_dog", "Wild dog"), ("spider", "Spider"), ("looter", "Looter"), ("bear", "Bear"), ("pack_leader", "Pack leader") }));
            foreach (var quest in assets.OfType<QuestAsset>())
            {
                Assert.That(quest.Description, Is.Not.Empty, $"{quest.name}: no description");
                Assert.That(quest.Description, Does.Not.Match(Digit), $"{quest.name}: the objectives say the numbers");
            }
        }

        /// <summary>Decision 41: every shipped recipe fits the forge's ingredient boxes, which the manifest lays out RecipeBlob.MaxIngredients of.</summary>
        [Test]
        public void ShippedRecipes_FitTheIngredientBoxes()
        {
            var recipes = new ShippedContent().LoadCatalog().Assets.OfType<RecipeAsset>().ToList();
            var boxes = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["forge"]!["craft"]!["boxes"]!;

            Assert.That((int)boxes["count"]!, Is.EqualTo(RecipeBlob.MaxIngredients));
            Assert.That((int)boxes["columns"]!, Is.EqualTo(2));
            Assert.That(recipes, Is.Not.Empty);
            foreach (var recipe in recipes)
            {
                Assert.That(recipe.Ingredients, Has.Count.InRange(1, RecipeBlob.MaxIngredients), recipe.name);
            }
        }

        /// <summary>The quests window shows a description as written (noparse), which this would end early.</summary>
        [Test]
        public void QuestDescriptions_HaveNoNoparseEnd()
        {
            var quests = new ShippedContent().LoadCatalog().Assets.OfType<QuestAsset>().ToList();

            Assert.That(quests, Is.Not.Empty);
            foreach (var quest in quests)
            {
                Assert.That(quest.Description, Does.Not.Contain("</noparse").IgnoreCase, quest.name);
            }
        }

        [Test]
        public void EveryShippedEffectAndClass_HasItsIcon()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var effects = assets.OfType<EffectAsset>().ToList();
            Assert.That(effects, Is.Not.Empty);
            foreach (var effect in effects)
            {
                AssertShown(effect.name, effect.Icon, effect.DisplayName, effect.Description);
            }

            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            var icons = effects.Select(effect => (effect.name, effect.Icon, 10f))
                .Concat(assets.OfType<ClassAsset>().Select(characterClass => (characterClass.name, characterClass.Icon, 16f)));
            foreach (var (asset, icon, size) in icons)
            {
                Assert.That(icon != null, Is.True, asset);
                Assert.That(icon!.name, Is.EqualTo(asset), "its own icon");
                Assert.That(icon.rect.size, Is.EqualTo(new Vector2(size, size)), asset);
                Assert.That(atlas.CanBindTo(icon), Is.True, asset);
            }
        }

        [Test]
        public void Icons_Are32ArtPixels_InUiAtlas()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            var icons = Items().Select(item => item.Icon).Concat(CharacterSkills().Select(skill => skill.Icon)).ToList();

            Assert.That(icons, Is.Not.Empty);
            foreach (var icon in icons)
            {
                Assert.That(icon != null, Is.True, "an icon is missing");
                Assert.That(icon!.rect.size, Is.EqualTo(new Vector2(IconSize, IconSize)), icon.name);
                Assert.That(atlas.CanBindTo(icon), Is.True, icon.name);
            }
        }

        /// <summary>
        /// Decisions 49 and 51: every shipped option has a display name, both name lists hold about 20 names each, every one
        /// usable (trimmed, not blank) and no longer than the name field shows (UiConfig.NameMaxLength letters).
        /// </summary>
        [Test]
        public void ShippedAppearance_EveryOptionNamed_NameListsFilled_NamesFitNameMaxLength()
        {
            var appearance = new ShippedContent().LoadCatalog().Assets.OfType<AppearanceAsset>().Single();
            int maxLength = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath).NameMaxLength;

            var names = appearance.MaleHairstyles.Select(option => option.DisplayName)
                .Concat(appearance.FemaleHairstyles.Select(option => option.DisplayName))
                .Concat(appearance.Beards.Select(option => option.DisplayName))
                .Concat(appearance.SkinTones.Select(tone => tone.DisplayName)).ToList();
            Assert.That(names, Is.EqualTo(new[] { "Short", "Cropped", "Shaved", "Topknot", "Shaggy", "Long", "Tail", "Braids", "Pixie", "Bob", "Full beard", "Short beard", "Mustache", "Light", "Fair", "Tan", "Dark" }));
            Assert.That(maxLength, Is.GreaterThan(0), "precondition: the shipped config caps names");
            foreach (var list in new[] { appearance.MaleNames, appearance.FemaleNames })
            {
                Assert.That(list.Count, Is.InRange(18, 25), "about 20 names");
                Assert.That(list.Distinct().Count(), Is.EqualTo(list.Count), "no name twice");
                foreach (var name in list)
                {
                    Assert.That(name, Is.EqualTo(name.Trim()).And.Not.Empty, $"'{name}': usable as written");
                    Assert.That(name.Length, Is.LessThanOrEqualTo(maxLength), $"'{name}': fits the name field");
                }
            }

            // docs/design/demo-story.md: a hired "Bruna" would be taken for the sergeant.
            var storyPeople = new[] { "Aldric", "Bruna", "Odo", "Marta", "Hask", "Wen", "Sedge", "Finn", "Konrad", "Rask", "Vane" };
            Assert.That(appearance.MaleNames.Concat(appearance.FemaleNames).Intersect(storyPeople, StringComparer.OrdinalIgnoreCase), Is.Empty, "no name of the story's people");
            Assert.That(appearance.FemaleChancePermille, Is.EqualTo(500), "today's even odds");
            Assert.That(appearance.BeardChancePermille, Is.EqualTo(500));
        }

        /// <summary>
        /// Decisions 56 and 59: each body's shipped hairstyles are the art manifest's lists, in its order, every one named
        /// and drawn from the sheet named like its key.
        /// </summary>
        [Test]
        public void ShippedHairstyles_EveryOptionNamed_ListsAsManifest()
        {
            var appearance = new ShippedContent().LoadCatalog().Assets.OfType<AppearanceAsset>().Single();
            var manifest = JsonUtility.FromJson<UnitsManifest>(File.ReadAllText(UnitsManifestPath)).appearance;

            Assert.That(appearance.MaleHairstyles.Select(option => option.Key), Is.EqualTo(manifest.maleHairstyles), "the men's, in the manifest's order");
            Assert.That(appearance.FemaleHairstyles.Select(option => option.Key), Is.EqualTo(manifest.femaleHairstyles), "the women's, in the manifest's order");
            var expected = new Dictionary<string, string>
            {
                ["hair_short"] = "Short",
                ["hair_cropped"] = "Cropped",
                ["hair_shaved"] = "Shaved",
                ["hair_topknot"] = "Topknot",
                ["hair_shaggy"] = "Shaggy",
                ["hair_long"] = "Long",
                ["hair_tail"] = "Tail",
                ["hair_braids"] = "Braids",
                ["hair_pixie"] = "Pixie",
                ["hair_bob"] = "Bob",
            };
            foreach (var option in appearance.MaleHairstyles.Concat(appearance.FemaleHairstyles))
            {
                Assert.That(option.DisplayName, Is.EqualTo(expected[option.Key]), option.Key);
                var frame = option.Look.Of(WeaponSet.OneHanded)!.Idle.Frames.FirstOrDefault();
                Assert.That(frame != null ? Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(frame)) : "", Is.EqualTo(option.Key), $"{option.Key}: its own sheet");
            }
        }

        [Test]
        public void Converter_IgnoresUiFields_BlobUnchanged()
        {
            var shipped = new ShippedContent().LoadCatalog().Assets;
            var bare = Copies(shipped);
            foreach (var item in bare.OfType<ItemAsset>())
            {
                item.DisplayName = "";
                item.Description = "";
                item.Icon = null;
            }

            foreach (var skill in bare.OfType<SkillAsset>())
            {
                skill.DisplayName = "";
                skill.Description = "";
                skill.Icon = null;
                skill.Category = SkillCategory.None;
                skill.UpgradedName = "";
                skill.CastClip = Array.Empty<Sprite>();
                skill.CastCircle = Array.Empty<Sprite>();
                skill.FallClip = new SpriteClip();
                skill.HitClip = new SpriteClip();
                skill.StruckClip = new AreaClip();
                skill.AreaClip = new AreaClip();
                skill.ConeClips = Array.Empty<AreaClip>();
                skill.Motion = SwingMotion.Strike;
            }

            foreach (var location in bare.OfType<LocationAsset>())
            {
                location.DisplayName = "";
            }

            foreach (var characterClass in bare.OfType<ClassAsset>())
            {
                characterClass.DisplayName = "";
                characterClass.Icon = null;
                // Not none: a starter class needs its two.
                characterClass.Lines = new List<string> { "Another", "text" };
            }

            foreach (var effect in bare.OfType<EffectAsset>())
            {
                effect.DisplayName = "";
                effect.Description = "";
                effect.Icon = null;
                effect.TickClip = new SpriteClip();
                effect.LandingClip = new AreaClip();
                effect.Mark = null;
                effect.MarkClip = new SpriteClip();
                effect.HolderTint = Color.white;
            }

            foreach (var quest in bare.OfType<QuestAsset>())
            {
                quest.DisplayName = "";
                quest.Description = "";
            }

            foreach (var enemy in bare.OfType<EnemyAsset>())
            {
                enemy.DisplayName = "";
            }

            foreach (var set in bare.OfType<SetAsset>())
            {
                set.DisplayName = "";
            }

            foreach (var appearance in bare.OfType<AppearanceAsset>())
            {
                appearance.MaleHairstyles.ForEach(option => option.DisplayName = "");
                appearance.FemaleHairstyles.ForEach(option => option.DisplayName = "");
                appearance.Beards.ForEach(option => option.DisplayName = "");
                appearance.SkinTones.ForEach(tone => tone.DisplayName = "");
                appearance.MaleNames.Clear();
                appearance.FemaleNames.Clear();
            }

            var changed = Copies(shipped);
            changed.OfType<ItemAsset>().First().Price++;

            using var blobs = new BlobAssetStore(shipped.Count);
            var hash = BlobHash(blobs, shipped);
            Assert.That(BlobHash(blobs, bare), Is.EqualTo(hash));
            Assert.That(BlobHash(blobs, changed), Is.Not.EqualTo(hash), "a field the rules read changes the hash");
        }

        private void AssertShown(string key, Sprite? icon, string displayName, string description, string? iconName = null)
        {
            Assert.That(icon != null, Is.True, $"{key}: no icon");
            Assert.That(icon!.name, Is.EqualTo(iconName ?? key), $"{key}: its own icon");
            Assert.That(displayName, Is.Not.Empty, $"{key}: no display name");
            Assert.That(displayName, Does.Not.Contain("_"), $"{key}: the key instead of a name");
            Assert.That(description, Is.Not.Empty, $"{key}: no description");
            Assert.That(description, Does.Not.Contain("\n"), $"{key}: one line");
            Assert.That(description, Does.Not.Match(Digit), $"{key}: a number in prose goes stale when the content is tuned");
        }

        private List<ItemAsset> Items()
        {
            return new ShippedContent().LoadCatalog().Assets.OfType<ItemAsset>().ToList();
        }

        /// <summary>The skills a class starts with or can learn; enemy skills and the consumables' use skills are never shown.</summary>
        private List<SkillAsset> CharacterSkills()
        {
            var classes = new ShippedContent().LoadCatalog().Assets.OfType<ClassAsset>();
            return classes.SelectMany(characterClass => characterClass.Skills.Concat(characterClass.Learnable.Select(learnable => learnable.Skill!))).Distinct().ToList();
        }

        /// <summary>Copies that keep the assets' names, which are their content keys.</summary>
        private List<ScriptableObject> Copies(List<ScriptableObject> assets)
        {
            var copies = new List<ScriptableObject>();
            foreach (var asset in assets)
            {
                var copy = Object.Instantiate(asset);
                copy.name = asset.name;
                copies.Add(copy);
                _created.Add(copy);
            }

            return copies;
        }

        /// <summary>The hash the baker registers the blob under; the store owns the blob.</summary>
        private Hash128 BlobHash(BlobAssetStore blobs, List<ScriptableObject> assets)
        {
            var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
            blobs.TryAdd(ref blob, out var hash);
            return hash;
        }

        // The units manifest's appearance block, as JsonUtility reads it.
        [Serializable]
        private sealed class UnitsManifest
        {
            public ManifestAppearance appearance = new ManifestAppearance();
        }

        [Serializable]
        private sealed class ManifestAppearance
        {
            public string[] maleHairstyles = Array.Empty<string>();
            public string[] femaleHairstyles = Array.Empty<string>();
        }
    }
}
