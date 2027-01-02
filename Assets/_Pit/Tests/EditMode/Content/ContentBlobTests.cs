using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Content
{
    public sealed class ContentBlobTests
    {
        /// <summary>Where a passage is drawn, for one that isn't about it.</summary>
        private readonly PassageArea _cell = new PassageArea { Min = new float2(1f, 1f), Size = new float2(1f, 1f) };

        [Test]
        public void ContentId_SameKeySameValue()
        {
            Assert.That(new ContentId("rat"), Is.EqualTo(new ContentId("rat")));
        }

        [Test]
        public void ContentId_DefaultIsNone()
        {
            Assert.That(default(ContentId).IsNone, Is.True);
        }

        [Test]
        public void ContentId_FromStoredValue_EqualsKeyId()
        {
            Assert.That(new ContentId(new ContentId("rat").Value), Is.EqualTo(new ContentId("rat")));
        }

        [Test]
        public void Build_FindEnemyByKey()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            var index = blob.Value.FindEnemy(new ContentId("rat"));
            Assert.That(blob.Value.Enemies[index].XpReward, Is.EqualTo(20));
        }

        [Test]
        public void Build_UnknownId_ReturnsMinusOne()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            Assert.That(blob.Value.FindSkill(new ContentId("nope")), Is.EqualTo(-1));
        }

        [Test]
        public void Build_QuestOfAnNpc_KeepsItsGiver()
        {
            using var blob = new ContentBlobBuilder().Build(new NpcContent().Create());
            ref var content = ref blob.Value;
            Assert.That(content.Quests[content.FindQuest(new ContentId(NpcContent.Quest))].GiverId, Is.EqualTo(new ContentId(NpcContent.Guard)));
            Assert.That(content.Quests[content.FindQuest(new ContentId("rat_hunt"))].GiverId.IsNone, Is.True, "a quest of the board");
            Assert.That(content.GivesQuest(new ContentId(NpcContent.Guard)), Is.True);
            Assert.That(content.GivesQuest(new ContentId("soldier")), Is.False);
            Assert.That(content.GivesQuest(default), Is.False);
        }

        /// <summary>Not a repeatable one's: it would be a free hire a claim.</summary>
        [Test]
        public void Build_QuestsFreeHires_Kept_NoneNegativeOrRepeatable()
        {
            var definitions = new TestContent().Create();
            definitions.Quests.Find(quest => quest.Key == "king_slayer").RewardFreeHires = 2;
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            Assert.That(content.Quests[content.FindQuest(new ContentId("king_slayer"))].RewardFreeHires, Is.EqualTo(2));
            Assert.That(content.Quests[content.FindQuest(new ContentId("rat_hunt"))].RewardFreeHires, Is.Zero);

            foreach (var (key, hires) in new[] { ("king_slayer", -1), ("rat_hunt", 1) })
            {
                var broken = new TestContent().Create();
                broken.Quests.Find(quest => quest.Key == key).RewardFreeHires = hires;
                Assert.That(() => new ContentBlobBuilder().Build(broken), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key));
            }
        }

        [Test]
        public void Build_QuestsRequiredLevel_Kept_NotNegative()
        {
            var definitions = new TestContent().Create();
            definitions.Quests.Find(quest => quest.Key == "king_slayer").RequiredLevel = 6;
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            Assert.That(content.Quests[content.FindQuest(new ContentId("king_slayer"))].RequiredLevel, Is.EqualTo(6));
            Assert.That(content.Quests[content.FindQuest(new ContentId("rat_hunt"))].RequiredLevel, Is.Zero);

            definitions.Quests.Find(quest => quest.Key == "king_slayer").RequiredLevel = -1;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("king_slayer"));
        }

        /// <summary>A retired quest may require a retired one, or a live one.</summary>
        [Test]
        public void Build_RetiredQuests_Kept()
        {
            var definitions = new TestContent().Create();
            foreach (string key in new[] { "rat_hunt", "king_slayer" })
            {
                definitions.Quests.Find(quest => quest.Key == key).IsRetired = true;
            }

            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            Assert.That(content.Quests[content.FindQuest(new ContentId("rat_hunt"))].IsRetired, Is.True);
            Assert.That(content.Quests[content.FindQuest(new ContentId("king_slayer"))].IsRetired, Is.True);
            Assert.That(content.Quests[content.FindQuest(new ContentId("veteran"))].IsRetired, Is.False);
        }

        [Test]
        public void Build_KeepsKeys()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var content = ref blob.Value;
            Assert.That(content.Items[content.FindItem(new ContentId("rat_tail"))].Key.ToString(), Is.EqualTo("rat_tail"));
            Assert.That(content.Classes[content.FindClass(new ContentId("warrior"))].Key.ToString(), Is.EqualTo("warrior"));
            Assert.That(content.Enemies[content.FindEnemy(new ContentId("rat"))].Key.ToString(), Is.EqualTo("rat"));
            Assert.That(content.Locations[content.FindLocation(new ContentId("field"))].Key.ToString(), Is.EqualTo("field"));
        }

        [Test]
        public void Build_KeyOfMaxLength_IsCopiedIntact()
        {
            var definitions = new TestContent().Create();
            var key = new string('k', 61);
            definitions.Items.Add(new ItemDefinition { Key = key, Kind = ItemKind.Resource, MaxStack = 1 });
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            Assert.That(content.Items[content.FindItem(new ContentId(key))].Key.ToString(), Is.EqualTo(key));
        }

        [Test]
        public void Build_KeyTooLong_Throws()
        {
            var definitions = new TestContent().Create();
            var key = new string('k', 62);
            definitions.Items.Add(new ItemDefinition { Key = key, Kind = ItemKind.Resource, MaxStack = 1 });
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key.Substring(0, 20)));
        }

        [Test]
        public void Build_DuplicateKey_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Add(new ItemDefinition { Key = "rat_tail", Kind = ItemKind.Resource, MaxStack = 1 });
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("rat_tail"));
        }

        [Test]
        public void Build_DuplicateAppearanceKey_Throws()
        {
            var inOneList = new TestContent().Create();
            inOneList.Appearance!.FemaleHairstyles.Add("hair_long");
            Assert.That(() => new ContentBlobBuilder().Build(inOneList), Throws.ArgumentException.With.Message.Contains("hair_long").And.Message.Contains("'appearance'"), "twice in one list");

            var acrossLists = new TestContent().Create();
            acrossLists.Appearance!.Beards.Add("skin_tan");
            Assert.That(() => new ContentBlobBuilder().Build(acrossLists), Throws.ArgumentException.With.Message.Contains("skin_tan").And.Message.Contains("'appearance'"), "in two lists");
        }

        /// <summary>Decision 56: a hairstyle is one body's; a key stays unique across every list, both bodies' too.</summary>
        [Test]
        public void Build_KeyInBothBodiesLists_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Appearance!.MaleHairstyles.Add("hair_long");

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("hair_long").And.Message.Contains("'appearance'"));
        }

        /// <summary>"none" is kept for "no beard", so no option may take it.</summary>
        [TestCase("hair")]
        [TestCase("femaleHair")]
        [TestCase("beard")]
        [TestCase("skin")]
        public void Build_AppearanceKeyNone_Throws(string list)
        {
            var definitions = new TestContent().Create();
            var appearance = definitions.Appearance!;
            var keys = list == "hair" ? appearance.MaleHairstyles : list == "femaleHair" ? appearance.FemaleHairstyles : list == "beard" ? appearance.Beards : appearance.SkinTones;
            keys.Add("none");

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'appearance'").And.Message.Contains("'none'"));
        }

        /// <summary>Review Focus 2 (M5b2): a body without a hairstyle is refused at the bake, naming the asset and the list.</summary>
        [Test]
        public void Build_EmptyMaleOrFemaleHairstyles_Throws_NamesAsset()
        {
            var noMen = new TestContent().Create();
            noMen.Appearance!.MaleHairstyles.Clear();
            Assert.That(() => new ContentBlobBuilder().Build(noMen), Throws.ArgumentException.With.Message.Contains("'appearance'").And.Message.Contains("MaleHairstyles"));

            var noWomen = new TestContent().Create();
            noWomen.Appearance!.FemaleHairstyles.Clear();
            Assert.That(() => new ContentBlobBuilder().Build(noWomen), Throws.ArgumentException.With.Message.Contains("'appearance'").And.Message.Contains("FemaleHairstyles"));
        }

        [Test]
        public void Build_EmptySkinTones_Throws()
        {
            var noSkin = new TestContent().Create();
            noSkin.Appearance!.SkinTones.Clear();
            Assert.That(() => new ContentBlobBuilder().Build(noSkin), Throws.ArgumentException.With.Message.Contains("'appearance'").And.Message.Contains("skin tone"));
        }

        [Test]
        public void Build_NoBeards_Allowed()
        {
            var definitions = new TestContent().Create();
            definitions.Appearance!.Beards.Clear();

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.Value.Appearance.Beards.Length, Is.EqualTo(0));
        }

        /// <summary>The lists keep their content order: each body's first hairstyle and the first skin tone are the defaults.</summary>
        [Test]
        public void Build_AppearanceOptions_InContentOrder()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var options = ref blob.Value.Appearance;

            Assert.That(options.MaleHairstyles.Length, Is.EqualTo(5));
            Assert.That(options.MaleHairstyles[0].Id, Is.EqualTo(new ContentId("hair_short")));
            Assert.That(options.MaleHairstyles[0].Key.ToString(), Is.EqualTo("hair_short"));
            Assert.That(options.MaleHairstyles[4].Id, Is.EqualTo(new ContentId("hair_shaggy")));
            Assert.That(options.FemaleHairstyles.Length, Is.EqualTo(5));
            Assert.That(options.FemaleHairstyles[0].Id, Is.EqualTo(new ContentId("hair_long")));
            Assert.That(options.FemaleHairstyles[4].Id, Is.EqualTo(new ContentId("hair_bob")));
            Assert.That(options.Beards[2].Id, Is.EqualTo(new ContentId("beard_mustache")));
            Assert.That(options.SkinTones[0].Id, Is.EqualTo(new ContentId("skin_light")));
            var expected = new Pit.Sim.Roster.Appearance { Body = Pit.Sim.Roster.BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") };
            Assert.That(options.Default, Is.EqualTo(expected));
        }

        /// <summary>Decision 56: the default look is the male body with the men's first hairstyle; each body has its own first.</summary>
        [Test]
        public void DefaultLook_MaleFirstMensHairstyle()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var options = ref blob.Value.Appearance;

            Assert.That(options.Default.Body, Is.EqualTo(Pit.Sim.Roster.BodyType.Male));
            Assert.That(options.Default.Hair, Is.EqualTo(new ContentId("hair_short")));
            Assert.That(options.FirstHairstyle(Pit.Sim.Roster.BodyType.Male), Is.EqualTo(new ContentId("hair_short")));
            Assert.That(options.FirstHairstyle(Pit.Sim.Roster.BodyType.Female), Is.EqualTo(new ContentId("hair_long")));
            Assert.That(options.FirstHairstyle((Pit.Sim.Roster.BodyType)2).IsNone, Is.True, "none for an unknown body");
            Assert.That(options.IsValid(options.Default), Is.True);
        }

        /// <summary>Decision 56: a hairstyle of the other body is refused like an unknown one; it is still a known hairstyle.</summary>
        [Test]
        public void IsValid_HairOfOtherBody_False()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var options = ref blob.Value.Appearance;
            var man = new Pit.Sim.Roster.Appearance { Body = Pit.Sim.Roster.BodyType.Male, Hair = new ContentId("hair_shaved"), Skin = new ContentId("skin_tan") };
            var woman = new Pit.Sim.Roster.Appearance { Body = Pit.Sim.Roster.BodyType.Female, Hair = new ContentId("hair_braids"), Skin = new ContentId("skin_tan") };
            Assert.That(options.IsValid(man), Is.True);
            Assert.That(options.IsValid(woman), Is.True);

            man.Hair = new ContentId("hair_braids");
            woman.Hair = new ContentId("hair_shaved");
            Assert.That(options.IsValid(man), Is.False, "a women's hairstyle on a male body");
            Assert.That(options.IsValid(woman), Is.False, "a men's hairstyle on a female body");
            Assert.That(options.HasHairstyle(Pit.Sim.Roster.BodyType.Male, new ContentId("hair_braids")), Is.False);
            Assert.That(options.HasHairstyle(Pit.Sim.Roster.BodyType.Female, new ContentId("hair_braids")), Is.True);
            Assert.That(options.IsKnownHairstyle(new ContentId("hair_braids")), Is.True);
            Assert.That(options.IsKnownHairstyle(new ContentId("hair_shaved")), Is.True);
            Assert.That(options.IsKnownHairstyle(new ContentId("no_such_hair")), Is.False);
            Assert.That(options.IsKnownHairstyle(default), Is.False);
        }

        [Test]
        public void HasHairstyle_UnknownBody_False()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var options = ref blob.Value.Appearance;

            foreach (string key in new[] { "hair_short", "hair_long" })
            {
                Assert.That(options.HasHairstyle((Pit.Sim.Roster.BodyType)2, new ContentId(key)), Is.False, key);
                Assert.That(options.HasHairstyle((Pit.Sim.Roster.BodyType)255, new ContentId(key)), Is.False, key);
            }

            Assert.That(options.HasHairstyle(Pit.Sim.Roster.BodyType.Male, default), Is.False, "none is no hairstyle");
        }

        /// <summary>Review Focus 1 (M5b2): the roll draws the body first, then a hairstyle of that body, every one of them.</summary>
        [Test]
        public void Roll_ManySeeds_HairAlwaysOfRolledBody()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var options = ref blob.Value.Appearance;
            var seen = new HashSet<ContentId>();
            for (uint seed = 0; seed < 1000; seed++)
            {
                var look = options.Roll(seed);
                Assert.That(options.HasHairstyle(look.Body, look.Hair), Is.True, $"seed {seed}: {look}");
                Assert.That(options.IsValid(look), Is.True, $"seed {seed}");
                seen.Add(look.Hair);
            }

            Assert.That(seen.Count, Is.EqualTo(10), "every hairstyle of both bodies rolled");
        }

        [Test]
        public void RollWithBody_HairOfThatBody()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var options = ref blob.Value.Appearance;
            foreach (var body in new[] { Pit.Sim.Roster.BodyType.Male, Pit.Sim.Roster.BodyType.Female })
            {
                var seen = new HashSet<ContentId>();
                for (uint seed = 0; seed < 300; seed++)
                {
                    var look = options.Roll(seed, body);
                    Assert.That(options.HasHairstyle(body, look.Hair), Is.True, $"{body}, seed {seed}");
                    seen.Add(look.Hair);
                }

                Assert.That(seen.Count, Is.EqualTo(5), $"{body}: every one of its hairstyles");
            }

            Assert.That(options.Roll(3, (Pit.Sim.Roster.BodyType)2).Hair.IsNone, Is.True, "no hairstyle for an unknown body");
        }

        /// <summary>Content without appearance options (most test content) builds; its default look has no options.</summary>
        [Test]
        public void Build_WithoutAppearance_EmptyOptions()
        {
            var definitions = new TestContent().Create();
            definitions.Appearance = null;

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.Value.Appearance.MaleHairstyles.Length, Is.EqualTo(0));
            Assert.That(blob.Value.Appearance.FemaleHairstyles.Length, Is.EqualTo(0));
            Assert.That(blob.Value.Appearance.Roll(5), Is.EqualTo(default(Pit.Sim.Roster.Appearance)));
        }

        /// <summary>Decision 50: the body and the beard are drawn by the content's odds (NextInt(1000) &lt; permille).</summary>
        [Test]
        public void Roll_ByPermille_ZeroNeverFemale_ThousandAlways_BeardOnlyMale()
        {
            var never = new TestContent().Create();
            never.Appearance!.FemaleChancePermille = 0;
            never.Appearance!.BeardChancePermille = 0;
            var always = new TestContent().Create();
            always.Appearance!.FemaleChancePermille = 1000;
            always.Appearance!.BeardChancePermille = 1000;
            var bearded = new TestContent().Create();
            bearded.Appearance!.FemaleChancePermille = 0;
            bearded.Appearance!.BeardChancePermille = 1000;
            using var neverBlob = new ContentBlobBuilder().Build(never);
            using var alwaysBlob = new ContentBlobBuilder().Build(always);
            using var beardedBlob = new ContentBlobBuilder().Build(bearded);
            using var evenBlob = new ContentBlobBuilder().Build(new TestContent().Create());

            int women = 0, beards = 0;
            for (uint seed = 0; seed < 200; seed++)
            {
                var plain = neverBlob.Value.Appearance.Roll(seed);
                Assert.That((plain.Body, plain.Beard.IsNone), Is.EqualTo((Pit.Sim.Roster.BodyType.Male, true)), "0: never female, never a beard");
                var woman = alwaysBlob.Value.Appearance.Roll(seed);
                Assert.That((woman.Body, woman.Beard.IsNone), Is.EqualTo((Pit.Sim.Roster.BodyType.Female, true)), "1000: always female, so never a beard");
                var man = beardedBlob.Value.Appearance.Roll(seed);
                Assert.That((man.Body, man.Beard.IsNone), Is.EqualTo((Pit.Sim.Roster.BodyType.Male, false)), "a male body with 1000: always a beard");
                var even = evenBlob.Value.Appearance.Roll(seed);
                women += even.Body == Pit.Sim.Roster.BodyType.Female ? 1 : 0;
                beards += even.Beard.IsNone ? 0 : 1;
                Assert.That(even.Body == Pit.Sim.Roster.BodyType.Female && !even.Beard.IsNone, Is.False, "a beard only on a male body");
            }

            Assert.That(women, Is.InRange(70, 130), "500: about half female");
            Assert.That(beards, Is.InRange(25, 75), "500: about half of the men bearded");
        }

        [TestCase(-1, 500)]
        [TestCase(1001, 500)]
        [TestCase(500, -1)]
        [TestCase(500, 1001)]
        public void Appearance_PermilleOutOfRange_Refused_NamesAsset(int female, int beard)
        {
            var definitions = new TestContent().Create();
            definitions.Appearance!.FemaleChancePermille = female;
            definitions.Appearance!.BeardChancePermille = beard;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'appearance'").And.Message.Contains(female != 500 ? "FemaleChancePermille" : "BeardChancePermille"));
        }

        /// <summary>Content without appearance (most test content) and a definition left at its defaults keep today's even odds.</summary>
        [Test]
        public void Appearance_NoDefinition_TodaysOdds()
        {
            var definitions = new TestContent().Create();
            definitions.Appearance = null;
            using var blob = new ContentBlobBuilder().Build(definitions);
            using var defaults = new ContentBlobBuilder().Build(new TestContent().Create());

            Assert.That(blob.Value.Appearance.FemaleChancePermille, Is.EqualTo(500));
            Assert.That(blob.Value.Appearance.BeardChancePermille, Is.EqualTo(500));
            Assert.That(defaults.Value.Appearance.FemaleChancePermille, Is.EqualTo(500), "AppearanceDefinition's default");
            Assert.That(defaults.Value.Appearance.BeardChancePermille, Is.EqualTo(500));
        }

        /// <summary>Decision 52: a new game hires its first character of a starter class, so the build needs one.</summary>
        [Test]
        public void Catalog_NoStarterClass_Refused()
        {
            var definitions = new TestContent().Create();
            definitions.Classes.ForEach(characterClass => characterClass.IsStarter = false);
            var empty = new ContentDefinitions();

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("starter class"));
            Assert.That(() => new ContentBlobBuilder().Build(empty), Throws.ArgumentException.With.Message.Contains("starter class"), "no class at all");
        }

        /// <summary>The shipped options match the art already drawn; keys are never renamed (saves keep their ids).</summary>
        [Test]
        public void ShippedAppearance_KeysInShippedOrder()
        {
            using var blob = BuildShipped();
            ref var options = ref blob.Value.Appearance;

            Assert.That(KeysOf(ref options.MaleHairstyles), Is.EqualTo(new[] { "hair_short", "hair_cropped", "hair_shaved", "hair_topknot", "hair_shaggy" }));
            Assert.That(KeysOf(ref options.FemaleHairstyles), Is.EqualTo(new[] { "hair_long", "hair_tail", "hair_braids", "hair_pixie", "hair_bob" }));
            Assert.That(KeysOf(ref options.Beards), Is.EqualTo(new[] { "beard_full", "beard_short", "beard_mustache" }));
            Assert.That(KeysOf(ref options.SkinTones), Is.EqualTo(new[] { "skin_light", "skin_fair", "skin_tan", "skin_dark" }));
        }

        /// <summary>Decision 41: the forge window has RecipeBlob.MaxIngredients ingredient boxes, so the bake refuses more, naming the recipe.</summary>
        [Test]
        public void Recipe_MoreThanMaxIngredients_Refused_NamesRecipe()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Add(new ItemDefinition { Key = "herb", Kind = ItemKind.Resource, MaxStack = 999, Price = 1 });
            var recipe = new RecipeDefinition { Key = "big_stew", Result = "treated_leather", ResultCount = 1 };
            foreach (string item in new[] { "leather", "iron_ore", "coal", "crystal", "long_sword_blade", "herb" })
            {
                recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = item, Count = 1 });
            }

            definitions.Recipes.Add(recipe);
            using (var blob = new ContentBlobBuilder().Build(definitions))
            {
                Assert.That(blob.Value.Recipes[blob.Value.FindRecipe(new ContentId("big_stew"))].Ingredients.Length, Is.EqualTo(RecipeBlob.MaxIngredients), "precondition: the limit itself is allowed");
            }

            definitions.Items.Add(new ItemDefinition { Key = "salt", Kind = ItemKind.Resource, MaxStack = 999, Price = 1 });
            recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = "salt", Count = 1 });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("big_stew"));
        }

        [Test]
        public void Build_KeepsWhoKnowsARecipe_AndWhatAnItemTeaches()
        {
            using var blob = new ContentBlobBuilder().Build(new RecipeContent().Create());
            ref var content = ref blob.Value;
            ref var refined = ref content.Recipes[content.FindRecipe(new ContentId("treated_leather"))];
            ref var taught = ref content.Recipes[content.FindRecipe(new ContentId(RecipeContent.Cap))];
            ref var old = ref content.Recipes[content.FindRecipe(new ContentId(RecipeContent.Old))];

            Assert.That((refined.IsKnownFromStart, refined.IsKnownToOldSaves), Is.EqualTo((true, false)));
            Assert.That((taught.IsKnownFromStart, taught.IsKnownToOldSaves), Is.EqualTo((false, false)));
            Assert.That((old.IsKnownFromStart, old.IsKnownToOldSaves), Is.EqualTo((false, true)), "one that nobody teaches is allowed");
            Assert.That(content.Items[content.FindItem(new ContentId(RecipeContent.CapPage))].TaughtRecipeId, Is.EqualTo(new ContentId(RecipeContent.Cap)));
            Assert.That(content.Items[content.FindItem(new ContentId("leather"))].TaughtRecipeId.IsNone, Is.True);
        }

        [Test]
        public void Build_UnknownReference_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Skills[0].Effect = "missing_fx";
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("missing_fx"));
        }

        [Test]
        public void Build_EnemyRangeAboveMinSearchRadius_Throws()
        {
            var rules = new DecisionRules { DefaultSearchRadius = 8f, MinSearchRadius = 3f, MaxSearchRadius = 20f };
            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(new TestContent().Create(), default, rules).Dispose(), "bites reach 0.5");

            var longBite = new TestContent().Create();
            longBite.Skills.Find(skill => skill.Key == "bite").Range = 3.5f;
            Assert.That(() => new ContentBlobBuilder().Build(longBite, default, rules), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("bite"), "a basic attack");

            var longPoison = new TestContent().Create();
            longPoison.Skills.Find(skill => skill.Key == "poison_bite").Range = 3.5f;
            Assert.That(() => new ContentBlobBuilder().Build(longPoison, default, rules), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_king"), "an enemy-targeted skill");

            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(longPoison).Dispose(), "default rules skip the check");
        }

        /// <summary>
        /// An enemy's area counts with its range (Plan 06 M6), and so does the target's body, up to the cap of a character's
        /// (`MaxNarrowBodyRadius`): the range ends at the target's edge, the area starts at its center. An area that starts at
        /// the enemy itself, a cone too, ends its range from the enemy's edge, so the range is all it reaches.
        /// </summary>
        [Test]
        public void Build_EnemyAreaAboveMinSearchRadius_Throws()
        {
            var rules = new DecisionRules { DefaultSearchRadius = 8f, MinSearchRadius = 3f, MaxSearchRadius = 20f };
            foreach (var (key, range, radius, isRefused) in new[] { (AreaContent.Blast, 2f, 0.5f, false), (AreaContent.Blast, 2f, 1f, true), (AreaContent.Spin, 3f, 0f, false), (AreaContent.Spin, 3.5f, 0f, true), (AreaContent.Sweep, 3f, 0f, false), (AreaContent.Sweep, 3.5f, 0f, true) })
            {
                var definitions = Areas();
                (Skill(definitions, key).Range, Skill(definitions, key).AreaRadius) = (range, radius);
                definitions.Enemies.Find(enemy => enemy.Key == "rat").Skills.Add(key);
                if (isRefused)
                {
                    Assert.That(() => new ContentBlobBuilder().Build(definitions, default, rules), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'").And.Message.Contains("MinSearchRadius"), $"{key} {range} + {radius}");
                }
                else
                {
                    Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(definitions, default, rules).Dispose(), $"{key} {range} + {radius}");
                }
            }
        }

        [Test]
        public void Build_EffectWithoutDuration_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Effects.Find(e => e.Key == "poison").DurationTicks = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("poison"));
        }

        /// <summary>
        /// Damage over time needs an interval, and a duration that is a multiple of it, so every application makes the same
        /// number of hits.
        /// </summary>
        [TestCase(-1, 0, 10, 50)]
        [TestCase(0, -1, 10, 50)]
        [TestCase(30, -1, 10, 50)]
        [TestCase(30, 0, 0, 50)]
        [TestCase(0, 30, 0, 50)]
        [TestCase(30, 0, -10, 50)]
        [TestCase(30, 0, 30, 50)]
        [TestCase(0, 30, 30, 50)]
        public void Build_BadDamageOverTime_Throws(int attackPercent, int magicPercent, int hitIntervalTicks, int durationTicks)
        {
            var definitions = new TestContent().Create();
            var poison = definitions.Effects.Find(effect => effect.Key == "poison");
            (poison.HitAttackPercent, poison.HitMagicAttackPercent, poison.HitIntervalTicks, poison.DurationTicks) = (attackPercent, magicPercent, hitIntervalTicks, durationTicks);
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'poison'"));
        }

        [Test]
        public void Build_LaunchingEffect_InTheBlob()
        {
            using var blob = new ContentBlobBuilder().Build(LaunchingContent());

            ref var content = ref blob.Value;
            Assert.That(content.Effects[content.FindEffect(new ContentId("battle_cry_fx"))].LaunchedSkillId, Is.EqualTo(new ContentId("spike")));
            Assert.That(content.Effects[content.FindEffect(new ContentId("poison"))].LaunchedSkillId.IsNone, Is.True);
        }

        /// <summary>
        /// What leaves by itself is a plain shot at one enemy that nobody uses by itself, back before the next in turn leaves, and
        /// only characters launch: anything more would silently do nothing.
        /// </summary>
        [Test]
        public void Build_BadLaunches_Throw()
        {
            var flaws = new (Action<ContentDefinitions> Break, string Message)[]
            {
                (d => Launching(d).LaunchedSkill = "no_such", "'no_such'"),
                (d => Launching(d).IsDebuff = true, "'battle_cry_fx'"),
                (d => Skill(d, "spike").ProjectileSpeed = 0f, "'spike'"),
                (d => Skill(d, "spike").CooldownTicks = 2, "'spike'"),
                (d => (Skill(d, "spike").HitCount, Skill(d, "spike").HitIntervalTicks, Skill(d, "spike").CooldownTicks) = (1, 0, 0), "'spike'"),
                (d => Skill(d, "spike").ManaCost = 1, "'spike'"),
                (d => Skill(d, "spike").Weapons = WeaponType.OneHandedStaff, "'spike'"),
                (d => Skill(d, "spike").MinRange = 1f, "'spike'"),
                (d => Skill(d, "spike").PicksFarthest = true, "'spike'"),
                (d => Skill(d, "spike").Raises.Add(new SkillLevelDefinition { Level = 2, CooldownTicks = 10, MagicDamagePercent = 60 }), "'spike'"),
                (d => d.Classes.Find(c => c.Key == "warrior").Skills.Add("spike"), "'spike'"),
                (d => d.Enemies.Find(e => e.Key == "rat").Skills.Add("spike"), "'spike'"),
                (d => d.Enemies.Find(e => e.Key == "rat").Skills.Add("self_cry"), "'self_cry'"),
                (d => Skill(d, "slash").Effect = "battle_cry_fx", "'slash'"),
                (d => d.Effects.Add(new EffectDefinition { Key = "second_fx", DurationTicks = 10, LaunchedSkill = "spike" }), "'second_fx'"),
                (d => Skill(d, "spike").ImpactTicks = 1, "'spike'"),
                (d => Skill(d, "spike").AreaRadius = 1f, "'spike'"),
                (d => d.Skills.Add(new SkillDefinition { Key = "upgrade", IsPassive = true, UpgradedSkill = "spike", ExtraHits = 1 }), "'upgrade'"),
            };
            Assert.That(() => new ContentBlobBuilder().Build(LaunchingContent()).Dispose(), Throws.Nothing, "precondition");
            var missed = new List<string>();
            for (int i = 0; i < flaws.Length; i++)
            {
                var definitions = LaunchingContent();
                flaws[i].Break(definitions);
                try
                {
                    new ContentBlobBuilder().Build(definitions).Dispose();
                    missed.Add($"flaw {i} built");
                }
                catch (Exception refusal) when (refusal.Message.Contains(flaws[i].Message))
                {
                }
            }

            Assert.That(missed, Is.Empty);
        }

        /// <summary>The test content whose Battle cry launches two spikes, and self_cry, which lands it on its user alone.</summary>
        private ContentDefinitions LaunchingContent()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Add(new SkillDefinition { Key = "spike", Target = SkillTarget.Enemy, Range = 5f, CooldownTicks = 10, HitCount = 2, HitIntervalTicks = 3, MagicDamagePercent = 50, Kind = SkillKind.Magic, ProjectileSpeed = 12f });
            definitions.Skills.Add(new SkillDefinition { Key = "self_cry", Target = SkillTarget.Self, CooldownTicks = 10, Effect = "battle_cry_fx" });
            Launching(definitions).LaunchedSkill = "spike";
            return definitions;
        }

        private EffectDefinition Launching(ContentDefinitions definitions)
        {
            return Effect(definitions, "battle_cry_fx");
        }

        [Test]
        public void Build_HealingEffect_InTheBlob()
        {
            using var blob = new ContentBlobBuilder().Build(new RenewalContent().Add(new TestContent().Create()));

            ref var content = ref blob.Value;
            ref var renewal = ref content.Effects[content.FindEffect(new ContentId(RenewalContent.RenewalEffect))];
            Assert.That((renewal.HitsHeal, renewal.IsDebuff, renewal.HasHits, renewal.HitMagicAttackPercent), Is.EqualTo((true, false, true, 35)));
            Assert.That(content.Effects[content.FindEffect(new ContentId("poison"))].HitsHeal, Is.False);
        }

        /// <summary>Healing over time is a buff with hits and nothing else: what it does on a unit is its one number, by which two are compared.</summary>
        [Test]
        public void Build_BadHealingEffect_Throws()
        {
            var flaws = new Action<EffectDefinition>[]
            {
                effect => effect.IsDebuff = true,
                effect => effect.HitMagicAttackPercent = 0,
                effect => effect.Modifiers.Add(new StatModifier { Stat = StatType.Defense, Flat = 1 }),
                effect => effect.ExclusiveGroup = "attack",
                effect => effect.HitIntervalTicks = 0,
                effect => effect.LaunchedSkill = "spike",
            };
            for (int i = 0; i < flaws.Length; i++)
            {
                // With a shot that an effect may launch, so that nothing but the healing refuses it.
                var definitions = new RenewalContent().Add(LaunchingContent());
                Launching(definitions).LaunchedSkill = null;
                flaws[i](Effect(definitions, RenewalContent.RenewalEffect));
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{RenewalContent.RenewalEffect}'"), $"flaw {i}");
            }
        }

        /// <summary>Only a debuff deals damage over time: a use that is a buff and nothing more is refused by level, not by damage.</summary>
        [TestCase(40, 0)]
        [TestCase(0, 40)]
        public void Build_BuffWithDamageOverTime_Throws(int attackPercent, int magicPercent)
        {
            var definitions = new TestContent().Create();
            var cry = definitions.Effects.Find(effect => effect.Key == "battle_cry_fx");
            (cry.HitAttackPercent, cry.HitMagicAttackPercent, cry.HitIntervalTicks) = (attackPercent, magicPercent, 10);

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'battle_cry_fx'").And.Message.Contains("must be a debuff"));
        }

        [Test]
        public void Build_BadCritStats_Throws()
        {
            var tooLikely = new TestContent().Create();
            tooLikely.Classes.Find(c => c.Key == "warrior").BaseStats.MagicCritChance = 1001;
            var negativePower = new TestContent().Create();
            negativePower.Classes.Find(c => c.Key == "warrior").BaseStats.BasicCritPower = -1;
            var negativeEnemyChance = new TestContent().Create();
            negativeEnemyChance.Enemies.Find(e => e.Key == "rat").Stats.PhysicalCritChance = -1;
            var chanceWithoutPower = new TestContent().Create();
            chanceWithoutPower.Enemies.Find(e => e.Key == "rat").Stats.BasicCritChance = 100;

            foreach (var (definitions, key) in new[] { (tooLikely, "warrior"), (negativePower, "warrior"), (negativeEnemyChance, "rat"), (chanceWithoutPower, "rat") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains(key), key);
            }
        }

        /// <summary>A regeneration is a share of the maximum (StatRules) plus modifiers: a base one would be read by nothing.</summary>
        [TestCase(StatType.HpRegen)]
        [TestCase(StatType.ManaRegen)]
        public void Build_BaseRegeneration_Throws(StatType regeneration)
        {
            var onClass = new TestContent().Create();
            onClass.Classes.Find(c => c.Key == "warrior").BaseStats.Set(regeneration, 1);
            var onEnemy = new TestContent().Create();
            onEnemy.Enemies.Find(e => e.Key == "rat").Stats.Set(regeneration, 1);

            foreach (var (definitions, key) in new[] { (onClass, "warrior"), (onEnemy, "rat") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'").And.Message.Contains("regeneration"), key);
            }
        }

        /// <summary>An enemy's reach is checked on its skills' Range and AreaRadius alone (RejectLongEnemyReach), so no unit has a base of it.</summary>
        [Test]
        public void Build_BaseShotRange_Throws()
        {
            var onClass = new TestContent().Create();
            onClass.Classes.Find(c => c.Key == "warrior").BaseStats.ShotRange = 10;
            var onEnemy = new TestContent().Create();
            onEnemy.Enemies.Find(e => e.Key == "rat").Stats.ShotRange = 10;

            foreach (var (definitions, key) in new[] { (onClass, "warrior"), (onEnemy, "rat") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'").And.Message.Contains("ShotRange"), key);
            }
        }

        /// <summary>A unit whose every hit is stronger or weaker is what its attack is for: DamageDealt comes from modifiers.</summary>
        [Test]
        public void Build_BaseDamageDealt_Throws()
        {
            var onClass = new TestContent().Create();
            onClass.Classes.Find(c => c.Key == "warrior").BaseStats.DamageDealt = -10;
            var onEnemy = new TestContent().Create();
            onEnemy.Enemies.Find(e => e.Key == "rat").Stats.DamageDealt = 10;

            foreach (var (definitions, key) in new[] { (onClass, "warrior"), (onEnemy, "rat") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'").And.Message.Contains("DamageDealt"), key);
            }
        }

        /// <summary>How much a class heals by itself is its magic attack: HealDealt comes from modifiers.</summary>
        [Test]
        public void Build_BaseHealDealt_Throws()
        {
            var onClass = new TestContent().Create();
            onClass.Classes.Find(c => c.Key == "warrior").BaseStats.HealDealt = 10;
            var onEnemy = new TestContent().Create();
            onEnemy.Enemies.Find(e => e.Key == "rat").Stats.HealDealt = 10;

            foreach (var (definitions, key) in new[] { (onClass, "warrior"), (onEnemy, "rat") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'").And.Message.Contains("HealDealt"), key);
            }
        }

        /// <summary>A shot's magic part is given by an effect, a passive or an item: nobody is born with it.</summary>
        [Test]
        public void Build_BaseShotMagic_Throws()
        {
            var onClass = new TestContent().Create();
            onClass.Classes.Find(c => c.Key == "warrior").BaseStats.ShotMagic = 10;
            var onEnemy = new TestContent().Create();
            onEnemy.Enemies.Find(e => e.Key == "rat").Stats.ShotMagic = 10;

            foreach (var (definitions, key) in new[] { (onClass, "warrior"), (onEnemy, "rat") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'").And.Message.Contains("ShotMagic"), key);
            }
        }

        [Test]
        public void Build_Taunt_InTheBlob()
        {
            using var blob = new ContentBlobBuilder().Build(new TauntContent().Add(new TestContent().Create()));
            ref var content = ref blob.Value;

            for (int i = 0; i < content.Effects.Length; i++)
            {
                Assert.That(content.Effects[i].IsTaunt, Is.EqualTo(content.Effects[i].Id == new ContentId(TauntContent.Taunted)), $"effect {i}");
            }
        }

        [Test]
        public void Build_TauntingBuff_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Effects.Find(effect => effect.Key == "battle_cry_fx").IsTaunt = true;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'battle_cry_fx'").And.Message.Contains("taunt"));
        }

        /// <summary>A character has no AI to turn: its own side's skill, an enemy's skill and an enemy's basic attack may not taunt.</summary>
        [TestCase(SkillTarget.Self)]
        [TestCase(SkillTarget.Ally)]
        [TestCase(SkillTarget.Group)]
        public void Build_TauntOnOwnSide_Throws(SkillTarget target)
        {
            var definitions = new TauntContent().Add(new TestContent().Create());
            definitions.Skills.Add(new SkillDefinition { Key = "odd", Target = target, Range = 3f, CooldownTicks = 10, Effect = TauntContent.Taunted });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'odd'").And.Message.Contains($"'{TauntContent.Taunted}' is a taunt"));
        }

        [Test]
        public void Build_EnemyTaunts_Throws([Values] bool isBasicAttack)
        {
            var definitions = new TauntContent().Add(new TestContent().Create());
            var rat = definitions.Enemies.Find(enemy => enemy.Key == "rat");
            if (isBasicAttack)
            {
                Skill(definitions, "bite").Effect = TauntContent.Taunted;
            }
            else
            {
                // An enemy's skill has one level.
                Skill(definitions, TauntContent.Taunt).Raises.Clear();
                rat.Skills.Add(TauntContent.Taunt);
            }

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'rat'").And.Message.Contains($"'{TauntContent.Taunted}'"));
        }

        [Test]
        public void Build_StunAndControlImmunity_InTheBlob()
        {
            var definitions = new StunContent().Add(new TestContent().Create());
            definitions.Enemies.Find(enemy => enemy.Key == "rat_king").IsControlImmune = true;
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;

            for (int i = 0; i < content.Effects.Length; i++)
            {
                bool isStun = content.Effects[i].Id == new ContentId(StunContent.Stunned) || content.Effects[i].Id == new ContentId(StunContent.Dazed);
                Assert.That(content.Effects[i].IsStun, Is.EqualTo(isStun), $"effect {i}");
            }

            Assert.That(content.Enemies[content.FindEnemy(new ContentId("rat_king"))].IsControlImmune, Is.True);
            Assert.That(content.Enemies[content.FindEnemy(new ContentId("rat"))].IsControlImmune, Is.False);
        }

        /// <summary>A dummy needs no loot table, and no stun or push lands on it, whatever its own field says.</summary>
        [Test]
        public void Build_Dummy_InTheBlob()
        {
            using var blob = new ContentBlobBuilder().Build(new DummyContent().Add(new TestContent().Create()));
            ref var content = ref blob.Value;

            ref var dummy = ref content.Enemies[content.FindEnemy(new ContentId(DummyContent.Dummy))];
            Assert.That((dummy.IsDummy, dummy.IsControlImmune), Is.EqualTo((true, true)));
            ref var rat = ref content.Enemies[content.FindEnemy(new ContentId("rat"))];
            Assert.That((rat.IsDummy, rat.IsControlImmune), Is.EqualTo((false, false)));
        }

        /// <summary>It never acts and gives nothing: whatever says otherwise is refused with its name.</summary>
        [Test]
        public void Build_DummyThatGivesOrActs_Throws()
        {
            foreach (var spoil in new Action<EnemyDefinition>[]
            {
                enemy => enemy.XpReward = 1,
                enemy => enemy.GoldMax = 1,
                enemy => enemy.LootTable = "rat_loot",
                enemy => (enemy.Clan, enemy.AssistRange) = ("dummies", 1f),
                enemy => enemy.Skills.Add("poison_bite"),
                enemy => enemy.AggroRange = 1f,
                enemy => enemy.Temperament = Temperament.Aggressive,
            })
            {
                var definitions = new DummyContent().Add(new TestContent().Create());
                spoil(definitions.Enemies.Find(enemy => enemy.Key == DummyContent.Dummy));

                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains($"'{DummyContent.Dummy}' is a dummy"));
            }
        }

        [Test]
        public void Build_Temperament_InTheBlob()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).Temperament = Temperament.Passive;
            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(TemperamentOf(ref blob.Value, "rat"), Is.EqualTo(Temperament.Passive));
            Assert.That(TemperamentOf(ref blob.Value, "rat_king"), Is.EqualTo(Temperament.Aggressive), "by default");
        }

        [Test]
        public void Build_UnknownTemperament_Throws()
        {
            AssertEachThrows<ArgumentOutOfRangeException>(new (Action<ContentDefinitions> Break, string Key)[] { (d => Rat(d).Temperament = (Temperament)5, "rat") });
        }

        /// <summary>Animals attack only once attacked, but for the spider; bandits and looters attack first.</summary>
        [Test]
        public void ShippedEnemies_Temperaments()
        {
            using var blob = BuildShipped();

            foreach (string key in new[] { "rat", "wolf", "rat_king", "bear" })
            {
                Assert.That(TemperamentOf(ref blob.Value, key), Is.EqualTo(Temperament.Passive), key);
            }

            foreach (string key in new[] { "bandit", "bandit_archer", "looter", "spider", "pack_leader" })
            {
                Assert.That(TemperamentOf(ref blob.Value, key), Is.EqualTo(Temperament.Aggressive), key);
            }
        }

        [Test]
        public void Build_LeashRange_InTheBlob()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).LeashRange = Rat(definitions).AggroRange;
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;

            ref var rat = ref content.Enemies[content.FindEnemy(new ContentId("rat"))];
            Assert.That(rat.LeashRange, Is.EqualTo(rat.AggroRange), "the least it may be");
        }

        /// <summary>The numbers are compared as they are, though one is from edge to edge and the other from center to center.</summary>
        [Test]
        public void Build_LeashRangeBelowAggroRange_Throws()
        {
            AssertEachThrows<ArgumentOutOfRangeException>(new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Rat(d).LeashRange = Rat(d).AggroRange - 0.1f, "rat"),
                (d => Rat(d).LeashRange = 0f, "rat"),
                (d => Rat(d).LeashRange = float.NaN, "rat"),
                (d => Rat(d).LeashRange = float.PositiveInfinity, "rat"),
            });
        }

        [Test]
        public void Build_ClanAndAssistRange_InTheBlob()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).Clan = "pack";
            Rat(definitions).AssistRange = 4f;
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;

            ref var rat = ref content.Enemies[content.FindEnemy(new ContentId("rat"))];
            Assert.That((rat.ClanId, rat.AssistRange), Is.EqualTo((new ContentId("pack"), 4f)));
            ref var king = ref content.Enemies[content.FindEnemy(new ContentId("rat_king"))];
            Assert.That((king.ClanId.IsNone, king.AssistRange), Is.EqualTo((true, 0f)), "by default");
        }

        /// <summary>One without the other would do nothing.</summary>
        [Test]
        public void Build_ClanWithoutAssistRangeOrTheReverse_Throws()
        {
            AssertEachThrows<ArgumentOutOfRangeException>(new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Rat(d).Clan = "pack", "rat"),
                (d => Rat(d).AssistRange = 4f, "rat"),
                (d => (Rat(d).Clan, Rat(d).AssistRange) = ("pack", -1f), "rat"),
                (d => (Rat(d).Clan, Rat(d).AssistRange) = ("pack", float.NaN), "rat"),
                (d => (Rat(d).Clan, Rat(d).AssistRange) = ("pack", float.PositiveInfinity), "rat"),
                (d => Rat(d).AssistRange = float.NaN, "rat"),
            });
        }

        /// <summary>Wolves help wolves and their leader, looters looters, the bandits and their archers each other; the rats and their king, spiders and bears are alone.</summary>
        [Test]
        public void ShippedEnemies_Clans()
        {
            using var blob = BuildShipped();

            var expected = new[]
            {
                ("rat", string.Empty), ("rat_king", string.Empty), ("wolf", "wolves"), ("bandit", "bandits"), ("bandit_archer", "bandits"),
                ("spider", string.Empty), ("bear", string.Empty), ("looter", "looters"), ("pack_leader", "wolves"),
            };
            foreach (var (key, clan) in expected)
            {
                Assert.That(ClanOf(ref blob.Value, key), Is.EqualTo(clan.Length == 0 ? default : new ContentId(clan)), key);
            }
        }

        [Test]
        public void Build_StunningBuff_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Effects.Find(effect => effect.Key == "battle_cry_fx").IsStun = true;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'battle_cry_fx'").And.Message.Contains("stun"));
        }

        /// <summary>A stunned enemy attacks nobody, so a taunt in the same effect would do nothing.</summary>
        [Test]
        public void Build_StunningTaunt_Throws()
        {
            var definitions = new TauntContent().Add(new TestContent().Create());
            definitions.Effects.Find(effect => effect.Key == TauntContent.Taunted).IsStun = true;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{TauntContent.Taunted}'").And.Message.Contains("stun"));
        }

        /// <summary>A stun lands without a roll, so a chance on its skill would be read by nothing.</summary>
        [Test]
        public void Build_ChancyStun_Throws()
        {
            var definitions = new StunContent().Add(new TestContent().Create());
            Skill(definitions, StunContent.Bash).EffectChancePermille = 999;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{StunContent.Bash}'").And.Message.Contains($"'{StunContent.Stunned}'"));
        }

        /// <summary>Nobody weakens its own side, not by a potion either: a consumable's use skill is one of these.</summary>
        [Test]
        public void Build_DebuffOnSkillForFriends_Throws([Values(SkillTarget.Self, SkillTarget.Ally, SkillTarget.Group)] SkillTarget target, [Values(StunContent.Stunned, "poison")] string effectKey)
        {
            var definitions = new StunContent().Add(new TestContent().Create());
            definitions.Skills.Add(new SkillDefinition { Key = "odd", Target = target, Range = 3f, CooldownTicks = 10, Effect = effectKey });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'odd'").And.Message.Contains($"'{effectKey}'").And.Message.Contains("debuff"));
        }

        /// <summary>A chance is a permille on every skill, one that carries no effect (slash) too.</summary>
        [Test]
        public void Build_EffectChanceOutsideRange_Throws([Values("poison_bite", "battle_cry", "slash")] string skillKey, [Values(-1, 1001)] int chancePermille)
        {
            var definitions = new TestContent().Create();
            Skill(definitions, skillKey).EffectChancePermille = chancePermille;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{skillKey}'").And.Message.Contains($"EffectChancePermille {chancePermille}"));
        }

        /// <summary>An enemy's own stats stand as they are on the tick it spawns, before any bound of the final ones.</summary>
        [TestCase(-1)]
        [TestCase(101)]
        public void Build_EnemyResistanceOutOfRange_Throws(int resistance)
        {
            var definitions = new TestContent().Create();
            definitions.Enemies.Find(enemy => enemy.Key == "rat").Stats.Resistance = resistance;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'rat'").And.Message.Contains("Resistance"));
        }

        /// <summary>
        /// An enemy with more ShotRange would shoot from beyond the reach the bake checked, so no skill used on an enemy may
        /// carry it; one that lowers it, or a buff of the user's own side, may.
        /// </summary>
        [TestCase("poison_bite", 1, 0, true)]
        [TestCase("poison_bite", 0, 1, true)]
        [TestCase("poison_bite", -10, 50, true)]
        [TestCase("poison_bite", -10, -50, false)]
        [TestCase("battle_cry", 10, 50, false)]
        public void Build_ShotRangeRaisedOnEnemy_Throws(string skillKey, int flat, int percent, bool isRefused)
        {
            var definitions = new TestContent().Create();
            string effectKey = Skill(definitions, skillKey).Effect!;
            definitions.Effects.Find(effect => effect.Key == effectKey).Modifiers.Add(new StatModifier { Stat = StatType.ShotRange, Flat = flat, Percent = percent });

            if (isRefused)
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{skillKey}'").And.Message.Contains($"'{effectKey}'").And.Message.Contains("ShotRange"));
                return;
            }

            using var blob = new ContentBlobBuilder().Build(definitions);
            Assert.That(blob.IsCreated, Is.True);
        }

        [Test]
        public void Build_NegativeClassMana_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Classes.Find(c => c.Key == "warrior").BaseStats.MaxMana = -1;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("MaxMana"));
        }

        /// <summary>A growth below 0 would take the maximum below 0 on some level.</summary>
        [Test]
        public void Build_NegativeClassManaGrowth_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Classes.Find(c => c.Key == "warrior").GrowthPerLevel.MaxMana = -1;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("MaxMana"));
        }

        /// <summary>Enemies have no mana (Yura): one on an enemy would be read by nothing.</summary>
        [Test]
        public void Build_EnemyWithMana_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Enemies.Find(e => e.Key == "rat").Stats.MaxMana = 50;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("'rat'").And.Message.Contains("MaxMana"));
        }

        [Test]
        public void Build_CritStats_Copied()
        {
            var definitions = new TestContent().Create();
            var warriorDefinition = definitions.Classes.Find(c => c.Key == "warrior");
            warriorDefinition.BaseStats.MagicCritChance = 1000;
            warriorDefinition.BaseStats.MagicCritPower = 200;
            using var content = new ContentBlobBuilder().Build(definitions);

            ref var warrior = ref content.Value.Classes[content.Value.FindClass(new ContentId("warrior"))];
            Assert.That(warrior.BaseStats.MagicCritChance, Is.EqualTo(1000));
        }

        [Test]
        public void Build_SkillKind_Copied()
        {
            using var content = new ContentBlobBuilder().Build(new TestContent().Create());

            Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId("spark"))].Kind, Is.EqualTo(SkillKind.Magic));
            Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId("slash"))].Kind, Is.EqualTo(SkillKind.Physical));
        }

        [Test]
        public void Build_ImpactTicks_Copied()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").ImpactTicks = 4;
            using var content = new ContentBlobBuilder().Build(definitions);

            Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId("slash"))].ImpactTicks, Is.EqualTo(4));
        }

        [Test]
        public void Build_MagicDamagePercent_Copied()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "spark").MagicDamagePercent = 120;
            using var content = new ContentBlobBuilder().Build(definitions);

            ref var spark = ref content.Value.Skills[content.Value.FindSkill(new ContentId("spark"))];
            Assert.That((spark.AtLevel(1).DamagePercent, spark.AtLevel(1).MagicDamagePercent, spark.Damages), Is.EqualTo((100, 120, true)));
            Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId("battle_cry"))].Damages, Is.False);
        }

        [Test]
        public void Build_NegativeMagicDamagePercent_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "spark").MagicDamagePercent = -1;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'spark'"));
        }

        /// <summary>Damage is requested for every target, so magic damage on a Self, Ally or Group skill would hurt friends too.</summary>
        [Test]
        public void Build_MagicDamageOnFriendlySkill_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Skill(definitions, "battle_cry").MagicDamagePercent = 10, "'battle_cry'"),
                (definitions => Skill(definitions, "second_wind").MagicDamagePercent = 10, "'second_wind'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_NegativeImpactTicks_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").ImpactTicks = -1;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));
        }

        [Test]
        public void Build_ImpactTicksAboveMax_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").ImpactTicks = ContentBlobBuilder.MaxImpactTicks + 1;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));

            Skill(definitions, "slash").ImpactTicks = ContentBlobBuilder.MaxImpactTicks;
            Assert.That(() => new ContentBlobBuilder().Build(definitions).Dispose(), Throws.Nothing);
        }

        [Test]
        public void Build_ImpactTicksOnPassive_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "toughness").ImpactTicks = 2;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("toughness"));
        }

        /// <summary>A skill with a projectile speed is a shot (Plan 06 M5), any other is not.</summary>
        [Test]
        public void Build_ProjectileSpeed_Copied()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").ProjectileSpeed = 12f;
            using var content = new ContentBlobBuilder().Build(definitions);

            ref var slash = ref content.Value.Skills[content.Value.FindSkill(new ContentId("slash"))];
            ref var bite = ref content.Value.Skills[content.Value.FindSkill(new ContentId("bite"))];
            Assert.That((slash.ProjectileSpeed, slash.IsShot, bite.ProjectileSpeed, bite.IsShot), Is.EqualTo((12f, true, 0f, false)));
        }

        /// <summary>A shot needs a clear line by nature, any other skill on an enemy only when it asks for one.</summary>
        [Test]
        public void Build_NeedsLine_AShotOrWhatAsks()
        {
            var definitions = Areas();
            Skill(definitions, "slash").ProjectileSpeed = 12f;
            Skill(definitions, AreaContent.Blast).NeedsClearLine = true;
            using var content = new ContentBlobBuilder().Build(definitions);

            bool NeedsLine(string key) => content.Value.Skills[content.Value.FindSkill(new ContentId(key))].NeedsLine;
            Assert.That((NeedsLine("slash"), NeedsLine(AreaContent.Blast), NeedsLine("bite"), NeedsLine(AreaContent.Spin)), Is.EqualTo((true, true, false, false)));
        }

        /// <summary>
        /// Asking for a clear line is refused where it would do nothing: on a shot, which needs one anyway, on a charge, whose body
        /// needs its way, and on what isn't used on one enemy or at a place.
        /// </summary>
        [Test]
        public void Build_NeedsClearLine_WhereItDoesNothing_Throws()
        {
            foreach (string key in new[] { AreaContent.Spin, AreaContent.Sweep, "battle_cry", "second_wind", "toughness" })
            {
                AssertRefused(key, skill => { });
            }

            AssertRefused("whirlwind", skill => skill.ProjectileSpeed = 12f);
            AssertRefused("whirlwind", skill => skill.ChargeSpeed = 10f);
            AssertRefused("whirlwind", skill => skill.IsToggle = true);

            void AssertRefused(string key, Action<SkillDefinition> change)
            {
                var broken = Areas();
                var skill = Skill(broken, key);
                skill.NeedsClearLine = true;
                change(skill);
                Assert.That(() => new ContentBlobBuilder().Build(broken), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}' has NeedsClearLine"), key);
            }
        }

        /// <summary>How far a skill knocks back (Plan 06 M8), one that damages too.</summary>
        [Test]
        public void Build_PushDistance_Copied()
        {
            using var content = new ContentBlobBuilder().Build(new PushContent().Add(new TestContent().Create()));

            ref var skills = ref content.Value.Skills;
            Assert.That(skills[content.Value.FindSkill(new ContentId(PushContent.Wave))].PushDistance, Is.EqualTo(PushContent.WaveDistance));
            Assert.That(skills[content.Value.FindSkill(new ContentId(PushContent.Shove))].PushDistance, Is.EqualTo(PushContent.ShoveDistance));
            Assert.That(skills[content.Value.FindSkill(new ContentId("slash"))].PushDistance, Is.Zero);
        }

        /// <summary>A skill with a charge speed is a charge (Plan 06 M8), any other is not.</summary>
        [Test]
        public void Build_ChargeSpeed_Copied()
        {
            using var content = new ContentBlobBuilder().Build(Charging());

            ref var charge = ref content.Value.Skills[content.Value.FindSkill(new ContentId(ChargeContent.Charge))];
            ref var slash = ref content.Value.Skills[content.Value.FindSkill(new ContentId("slash"))];
            Assert.That((charge.ChargeSpeed, charge.IsCharge, slash.ChargeSpeed, slash.IsCharge), Is.EqualTo((ChargeContent.Speed, true, 0f, false)));
        }

        /// <summary>A raise that names no range has level 1's (Plan 06 M8), so content from before the field bakes as it was.</summary>
        [Test]
        public void Build_RaiseWithoutRange_KeepsLevelOnes()
        {
            var definitions = new TestContent().Create();
            var whirlwind = Skill(definitions, "whirlwind");
            (whirlwind.MinRange, whirlwind.Range) = (0.25f, 0.5f);
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 7, Range = 2f, CooldownTicks = 100, DamagePercent = 150 });
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 9, CooldownTicks = 100, DamagePercent = 200 });

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var baked = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("whirlwind"))];
            Assert.That((baked.AtLevel(1).Range, baked.AtLevel(2).Range, baked.AtLevel(3).Range), Is.EqualTo((0.5f, 2f, 0.5f)));
            Assert.That(baked.MinRange, Is.EqualTo(0.25f));
        }

        /// <summary>
        /// A raise may change the range alone; level 1's range written out is none, nor is a change the tooltip's tenths don't show,
        /// nor one on a skill that shows no reach, on oneself or a passive.
        /// </summary>
        [Test]
        public void Build_RaiseRangeOnly_IsAChange()
        {
            var farther = new TestContent().Create();
            Skill(farther, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, Range = 2f, CooldownTicks = 100, DamagePercent = 150 });
            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(farther).Dispose());

            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, Range = 0.5f, CooldownTicks = 100, DamagePercent = 150 }), "changes nothing"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, Range = 0.54f, CooldownTicks = 100, DamagePercent = 150 }), "changes nothing"),
                (d => Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 4, Range = 2f, CooldownTicks = 300, HealPercent = 30 }), "changes nothing"),
                (d => Skill(d, "toughness").Raises.Add(new SkillLevelDefinition { Level = 3, Range = 2f, PassiveModifiers = { new StatModifier { Stat = StatType.MaxHp, Percent = 10 } } }), "changes nothing"),
            };
            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>The checks of a range hold on a raise's too: a number, never negative, and holding a body where it is aimed at a point.</summary>
        [Test]
        public void Build_BadRaiseRange_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, Range = -1f, CooldownTicks = 100, DamagePercent = 175 }), "'whirlwind' level 2 has Range"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, Range = float.NaN, CooldownTicks = 100, DamagePercent = 175 }), "'whirlwind' level 2 has Range"),
                (d =>
                {
                    (Skill(d, "whirlwind").AreaRadius, Skill(d, "whirlwind").Range) = (1f, 3f);
                    Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, Range = 0.49f, CooldownTicks = 100, DamagePercent = 175 });
                }, "'whirlwind' level 2 has Range"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>A minimum range is finite, never negative and below the range of every level.</summary>
        [Test]
        public void Build_MinRangeNotBelowRange_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => (Skill(d, "whirlwind").MinRange, Skill(d, "whirlwind").Range) = (3f, 3f), "'whirlwind' has Range"),
                (d => (Skill(d, "whirlwind").MinRange, Skill(d, "whirlwind").Range) = (4f, 3f), "'whirlwind' has Range"),
                (d =>
                {
                    (Skill(d, "whirlwind").MinRange, Skill(d, "whirlwind").Range) = (2f, 3f);
                    Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, Range = 2f, CooldownTicks = 100, DamagePercent = 175 });
                }, "'whirlwind' level 2 has Range"),
                (d => Skill(d, "whirlwind").MinRange = -1f, "'whirlwind' has MinRange"),
                (d => Skill(d, "whirlwind").MinRange = float.NaN, "'whirlwind' has MinRange"),
                (d => Skill(d, "whirlwind").MinRange = float.PositiveInfinity, "'whirlwind' has MinRange"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>
        /// Only an active skill used on one chosen enemy has a minimum range: nothing of an area, of one's own side or of a place,
        /// and no basic attack, which an attack order would wait on forever.
        /// </summary>
        [Test]
        public void Build_MinRangeOnArea_Throws()
        {
            var definitions = Areas();
            foreach (string key in new[] { AreaContent.Spin, AreaContent.Blast, AreaContent.Sweep, "battle_cry", "second_wind", "toughness", "slash", "bite" })
            {
                var broken = Areas();
                Skill(broken, key).MinRange = 0.1f;
                Assert.That(() => new ContentBlobBuilder().Build(broken), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}' has MinRange"), key);
            }

            (Skill(definitions, "whirlwind").MinRange, Skill(definitions, "whirlwind").IsToggle) = (0.1f, true);
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'whirlwind' has MinRange"));
        }

        /// <summary>An area hit's fields (Plan 06 M6), and the question every other rule asks: is the skill an attack.</summary>
        [Test]
        public void Build_AreaSkills_Copied()
        {
            var definitions = Areas();
            Skill(definitions, AreaContent.Spin).MaxTargets = 5;
            using var content = new ContentBlobBuilder().Build(definitions);

            ref var spin = ref content.Value.Skills[content.Value.FindSkill(new ContentId(AreaContent.Spin))];
            ref var blast = ref content.Value.Skills[content.Value.FindSkill(new ContentId(AreaContent.Blast))];
            ref var sweep = ref content.Value.Skills[content.Value.FindSkill(new ContentId(AreaContent.Sweep))];
            ref var slash = ref content.Value.Skills[content.Value.FindSkill(new ContentId("slash"))];
            ref var cry = ref content.Value.Skills[content.Value.FindSkill(new ContentId("battle_cry"))];
            Assert.That((spin.AreaRadius, spin.MaxTargets, spin.IsUsedOnEnemies), Is.EqualTo((0f, 5, true)));
            Assert.That((blast.AreaRadius, blast.MaxTargets, blast.IsUsedOnEnemies), Is.EqualTo((AreaContent.BlastRadius, 0, true)));
            Assert.That((sweep.AreaRadius, sweep.ConeAngle, sweep.IsUsedOnEnemies), Is.EqualTo((0f, AreaContent.SweepAngle, true)));
            Assert.That((spin.IsAreaFromUser, sweep.IsAreaFromUser, blast.IsAreaFromUser, slash.IsAreaFromUser), Is.EqualTo((true, true, false, false)));
            Assert.That((spin.IsAimed, sweep.IsAimed, blast.IsAimed, slash.IsAimed), Is.EqualTo((false, true, true, false)));
            Assert.That((spin.TakesNamedEnemy, sweep.TakesNamedEnemy, blast.TakesNamedEnemy, slash.TakesNamedEnemy, cry.TakesNamedEnemy), Is.EqualTo((false, false, false, true, false)));
            Assert.That((slash.AreaRadius, slash.IsUsedOnEnemies, cry.IsUsedOnEnemies), Is.EqualTo((0f, true, false)));
        }

        /// <summary>Whom a use by hand may name: an enemy for a skill on one enemy, an ally for one on one ally, else nobody.</summary>
        [Test]
        public void Build_TakesNamedUnit_OneEnemyOrOneAlly()
        {
            var definitions = Areas();
            definitions.Skills.Add(new SkillDefinition { Key = "mend", Target = SkillTarget.Ally, Range = 3f, CooldownTicks = 30, HealPercent = 10 });
            using var content = new ContentBlobBuilder().Build(definitions);

            foreach (var (key, takesEnemy, takesAlly) in new[] { ("slash", true, false), ("mend", false, true), ("battle_cry", false, false), (AreaContent.Blast, false, false), (AreaContent.Spin, false, false) })
            {
                ref var skill = ref content.Value.Skills[content.Value.FindSkill(new ContentId(key))];
                Assert.That((skill.TakesNamedEnemy, skill.TakesNamedAlly, skill.TakesNamedUnit), Is.EqualTo((takesEnemy, takesAlly, takesEnemy || takesAlly)), key);
            }
        }

        /// <summary>
        /// An area radius is finite and never negative, and only an active Enemy skill that is no toggle and nobody's basic
        /// attack has one; a cap needs an area to cap.
        /// </summary>
        [Test]
        public void Build_BadArea_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Skill(definitions, "whirlwind").AreaRadius = -1f, "'whirlwind' has AreaRadius"),
                (definitions => Skill(definitions, "whirlwind").AreaRadius = float.NaN, "'whirlwind' has AreaRadius"),
                (definitions => Skill(definitions, "whirlwind").AreaRadius = float.PositiveInfinity, "'whirlwind' has AreaRadius"),
                (definitions => (Skill(definitions, "toughness").Target, Skill(definitions, "toughness").AreaRadius) = (SkillTarget.Enemy, 1f), "'toughness' has AreaRadius"),
                (definitions => (Skill(definitions, "whirlwind").IsToggle, Skill(definitions, "whirlwind").AreaRadius) = (true, 1f), "'whirlwind' has AreaRadius"),
                (definitions => Skill(definitions, "battle_cry").AreaRadius = 1f, "'battle_cry' has AreaRadius"),
                (definitions => (Skill(definitions, "whirlwind").Target, Skill(definitions, "whirlwind").AreaRadius) = (SkillTarget.EnemiesAround, 1f), "'whirlwind' has AreaRadius"),
                (definitions => Skill(definitions, "slash").AreaRadius = 1f, "'slash' has AreaRadius"),
                (definitions => Skill(definitions, "bite").AreaRadius = 1f, "'bite' has AreaRadius"),
                (definitions => (Skill(definitions, "whirlwind").AreaRadius, Skill(definitions, "whirlwind").Range) = (1f, 0.49f), "'whirlwind' has Range"),
                (definitions => (Skill(definitions, "whirlwind").AreaRadius, Skill(definitions, "whirlwind").MaxTargets) = (1f, -1), "'whirlwind' has MaxTargets"),
                (definitions => Skill(definitions, "whirlwind").MaxTargets = 3, "'whirlwind' has MaxTargets"),
                (definitions => Skill(definitions, "battle_cry").MaxTargets = 3, "'battle_cry' has MaxTargets"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>The shortest range of a skill aimed at a point holds the widest body of a character; a skill at one unit needs none.</summary>
        [TestCase(1f, 0.5f)]
        [TestCase(0f, 0f)]
        public void Build_ShortestRange_Accepted(float areaRadius, float range)
        {
            var definitions = new TestContent().Create();
            (Skill(definitions, "whirlwind").AreaRadius, Skill(definitions, "whirlwind").Range) = (areaRadius, range);

            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(definitions).Dispose());
        }

        /// <summary>A skill around its user needs a radius, flies nowhere, restores nothing, and is no passive and nobody's basic attack.</summary>
        [Test]
        public void Build_BadEnemiesAround_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Around(definitions, "whirlwind").Range = 0f, "'whirlwind'"),
                (definitions => Around(definitions, "whirlwind").ProjectileSpeed = 12f, "'whirlwind' has ProjectileSpeed"),
                (definitions => (Around(definitions, "whirlwind").DamagePercent, Skill(definitions, "whirlwind").HealPercent) = (0, 10), "'whirlwind' heals"),
                (definitions => (Around(definitions, "whirlwind").DamagePercent, Skill(definitions, "whirlwind").ManaPercent) = (0, 10), "'whirlwind' restores"),
                (definitions => Around(definitions, "slash"), "'slash'"),
                (definitions => Around(definitions, "toughness").Range = 1f, "'toughness'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);

            var harmless = new TestContent().Create();
            Around(harmless, "whirlwind").DamagePercent = 0;
            Skill(harmless, "whirlwind").Effect = "poison";
            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(harmless).Dispose(), "it may deal damage, it needn't");
        }

        /// <summary>A cone's opening is 10 to 180 degrees and nothing else has one; the rest is asked as of a skill around its user.</summary>
        [Test]
        public void Build_BadCone_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Cone(definitions, "whirlwind").ConeAngle = 0, "'whirlwind' has ConeAngle"),
                (definitions => Cone(definitions, "whirlwind").ConeAngle = 9, "'whirlwind' has ConeAngle"),
                (definitions => Cone(definitions, "whirlwind").ConeAngle = 181, "'whirlwind' has ConeAngle"),
                (definitions => Cone(definitions, "whirlwind").ConeAngle = -90, "'whirlwind' has ConeAngle"),
                (definitions => Skill(definitions, "whirlwind").ConeAngle = 90, "'whirlwind' has ConeAngle"),
                (definitions => Around(definitions, "whirlwind").ConeAngle = 90, "'whirlwind' has ConeAngle"),
                (definitions => Skill(definitions, "battle_cry").ConeAngle = 90, "'battle_cry' has ConeAngle"),
                (definitions => Cone(definitions, "whirlwind").AreaRadius = 1f, "'whirlwind' has AreaRadius"),
                (definitions => Cone(definitions, "whirlwind").Range = 0f, "'whirlwind'"),
                (definitions => Cone(definitions, "whirlwind").ProjectileSpeed = 12f, "'whirlwind' has ProjectileSpeed"),
                (definitions => (Cone(definitions, "whirlwind").DamagePercent, Skill(definitions, "whirlwind").HealPercent) = (0, 10), "'whirlwind' heals"),
                (definitions => (Cone(definitions, "whirlwind").DamagePercent, Skill(definitions, "whirlwind").ManaPercent) = (0, 10), "'whirlwind' restores"),
                (definitions => Cone(definitions, "slash"), "'slash'"),
                (definitions => Cone(definitions, "toughness").Range = 1f, "'toughness'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);

            foreach (int angle in new[] { 10, 180 })
            {
                var cone = new TestContent().Create();
                (Cone(cone, "whirlwind").ConeAngle, Skill(cone, "whirlwind").MaxTargets) = (angle, 3);
                Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(cone).Dispose(), $"{angle} degrees");
            }
        }

        /// <summary>One hit unless the skill says more (Plan 06 M6); an interval may stand on a skill of one hit, for an upgrade.</summary>
        [Test]
        public void Build_Hits_Copied()
        {
            var definitions = new TestContent().Create();
            (Skill(definitions, "whirlwind").HitCount, Skill(definitions, "whirlwind").HitIntervalTicks) = (ContentBlobBuilder.MaxHitCount, ContentBlobBuilder.MaxImpactTicks);
            Skill(definitions, "spark").HitIntervalTicks = 3;
            using var content = new ContentBlobBuilder().Build(definitions);

            Assert.That(HitsOf(ref content.Value, "whirlwind"), Is.EqualTo((10, 10000)));
            Assert.That(HitsOf(ref content.Value, "spark"), Is.EqualTo((1, 3)));
            Assert.That(HitsOf(ref content.Value, "slash"), Is.EqualTo((1, 0)));
        }

        /// <summary>
        /// A use has 1 to 10 hits, more than one only on an active skill used on enemies that is nobody's basic attack, and then
        /// with time between them.
        /// </summary>
        [Test]
        public void Build_BadHits_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Twice(definitions, "whirlwind").HitCount = 0, "'whirlwind' has HitCount"),
                (definitions => Twice(definitions, "whirlwind").HitCount = ContentBlobBuilder.MaxHitCount + 1, "'whirlwind' has HitCount"),
                (definitions => Twice(definitions, "slash"), "'slash' has HitCount"),
                (definitions => Twice(definitions, "bite"), "'bite' has HitCount"),
                (definitions => Twice(definitions, "battle_cry"), "'battle_cry' has HitCount"),
                (definitions => Twice(definitions, "second_wind"), "'second_wind' has HitCount"),
                (definitions => Twice(definitions, "toughness").Target = SkillTarget.Enemy, "'toughness' has HitCount"),
                (definitions => Twice(definitions, "whirlwind").IsToggle = true, "'whirlwind' has HitCount"),
                (definitions => Twice(definitions, "whirlwind").HitIntervalTicks = 0, "'whirlwind' has HitIntervalTicks"),
                (definitions => Skill(definitions, "whirlwind").HitIntervalTicks = -1, "'whirlwind' has HitIntervalTicks"),
                (definitions => Skill(definitions, "whirlwind").HitIntervalTicks = ContentBlobBuilder.MaxImpactTicks + 1, "'whirlwind' has HitIntervalTicks"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);

            foreach (string area in new[] { AreaContent.Spin, AreaContent.Blast, AreaContent.Sweep })
            {
                var areas = Areas();
                Twice(areas, area);
                Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(areas).Dispose(), area);
            }
        }

        [Test]
        public void Build_Upgrade_Copied()
        {
            var definitions = Upgraded(hits: 2, area: 1.5f);
            using var content = new ContentBlobBuilder().Build(definitions);

            ref var upgrade = ref content.Value.Skills[content.Value.FindSkill(new ContentId("upgrade"))];
            Assert.That((upgrade.UpgradedSkillId, upgrade.ExtraHits, upgrade.ExtraAreaRadius), Is.EqualTo((new ContentId("whirlwind"), 2, 1.5f)));
            ref var toughness = ref content.Value.Skills[content.Value.FindSkill(new ContentId("toughness"))];
            Assert.That((toughness.UpgradedSkillId.IsNone, toughness.ExtraHits, toughness.ExtraAreaRadius), Is.EqualTo((true, 0, 0f)));
            Assert.That((upgrade.ExtraEffectId.IsNone, toughness.ExtraEffectId.IsNone), Is.EqualTo((true, true)));
        }

        /// <summary>An effect alone is enough for an upgrade, on an area around the user or a cone too.</summary>
        [Test]
        public void Build_UpgradeWithEffect_Copied()
        {
            foreach (string area in new[] { AreaContent.Spin, AreaContent.Blast, AreaContent.Sweep })
            {
                var definitions = Areas();
                definitions.Skills.Add(new SkillDefinition { Key = "upgrade", IsPassive = true, UpgradedSkill = area, ExtraEffect = "poison", EffectChancePermille = 700 });
                using var content = new ContentBlobBuilder().Build(definitions);

                ref var upgrade = ref content.Value.Skills[content.Value.FindSkill(new ContentId("upgrade"))];
                Assert.That((upgrade.UpgradedSkillId, upgrade.ExtraEffectId, upgrade.EffectChancePermille, upgrade.EffectId.IsNone), Is.EqualTo((new ContentId(area), new ContentId("poison"), 700, true)), area);
            }
        }

        /// <summary>
        /// The effect of an upgrade lands on enemies, so it is a debuff that breaks none of the rules of one; only an upgrade has
        /// one, and of a skill's upgrades only one.
        /// </summary>
        [Test]
        public void Build_BadUpgradeEffect_Throws()
        {
            const string Bad = "'upgrade'";
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Skill(definitions, "toughness").ExtraEffect = "poison", "'toughness'"),
                (definitions => Skill(definitions, "whirlwind").ExtraEffect = "poison", "'whirlwind'"),
                (definitions => Skill(definitions, "upgrade").ExtraEffect = definitions.Effects.Find(effect => !effect.IsDebuff).Key, Bad),
                (definitions => Poison(definitions).Modifiers.Add(new StatModifier { Stat = StatType.ShotRange, Flat = 1 }), Bad),
                (definitions => Poison(definitions).Modifiers.Add(new StatModifier { Stat = StatType.Strength, Flat = -1 }), Bad),
                (definitions => (Poison(definitions).IsStun, Skill(definitions, "upgrade").EffectChancePermille) = (true, 999), Bad),
                (definitions => definitions.Skills.Add(new SkillDefinition { Key = "another", IsPassive = true, UpgradedSkill = "whirlwind", ExtraEffect = "stunned" }), "'whirlwind'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases, Poisoning);

            var unknown = Poisoning();
            Skill(unknown, "upgrade").ExtraEffect = "nothing";
            Assert.That(() => new ContentBlobBuilder().Build(unknown), Throws.InstanceOf<KeyNotFoundException>().With.Message.Contains("'nothing'"));

            // The skills that poison by themselves are gone, so only the upgrade's rules can refuse.
            ContentDefinitions Poisoning()
            {
                var definitions = new StunContent().Add(Upgraded(hits: 0, area: 0f));
                foreach (var skill in definitions.Skills.Where(skill => skill.Effect == "poison"))
                {
                    skill.Effect = null;
                }

                Skill(definitions, "upgrade").ExtraEffect = "poison";
                return definitions;
            }

            EffectDefinition Poison(ContentDefinitions definitions) => definitions.Effects.Find(effect => effect.Key == "poison");
        }

        /// <summary>For whoever comes near is a skill that strikes everyone around its user.</summary>
        [Test]
        public void Build_StrikesWhoComesNear_OnlyAroundTheUser()
        {
            var definitions = Areas();
            Skill(definitions, AreaContent.Spin).StrikesWhoComesNear = true;
            using (var content = new ContentBlobBuilder().Build(definitions))
            {
                Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId(AreaContent.Spin))].StrikesWhoComesNear, Is.True);
                Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId(AreaContent.Blast))].StrikesWhoComesNear, Is.False);
            }

            foreach (string key in new[] { AreaContent.Blast, AreaContent.Sweep, "battle_cry", "toughness" })
            {
                var broken = Areas();
                Skill(broken, key).StrikesWhoComesNear = true;
                Assert.That(() => new ContentBlobBuilder().Build(broken), Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'"), key);
            }
        }

        /// <summary>
        /// An upgrade is a passive of one level that gives something, never less than nothing, to an active skill used on enemies
        /// that is no toggle and nobody's basic attack: hits only with a time between them, area only around one target.
        /// </summary>
        [Test]
        public void Build_BadUpgrade_Throws()
        {
            const string Bad = "'upgrade'";
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Skill(definitions, "upgrade").IsPassive = false, Bad),
                (definitions => Skill(definitions, "toughness").ExtraHits = 1, "'toughness'"),
                (definitions => Skill(definitions, "toughness").ExtraAreaRadius = 1f, "'toughness'"),
                (definitions => Skill(definitions, "toughness").ExtraAreaRadius = float.NaN, "'toughness'"),
                (definitions => (Skill(definitions, "upgrade").ExtraHits, Skill(definitions, "upgrade").ExtraAreaRadius) = (0, 0f), Bad),
                (definitions => Skill(definitions, "upgrade").ExtraHits = -1, Bad),
                (definitions => Skill(definitions, "upgrade").ExtraHits = int.MaxValue, Bad),
                (definitions => Skill(definitions, "upgrade").ExtraAreaRadius = -1f, Bad),
                (definitions => Skill(definitions, "upgrade").ExtraAreaRadius = float.NaN, Bad),
                (definitions => Skill(definitions, "upgrade").ExtraAreaRadius = float.PositiveInfinity, Bad),
                (definitions => RaiseUpgrade(definitions), Bad),
                (definitions => Skill(definitions, "upgrade").UpgradedSkill = "upgrade", Bad),
                (definitions => Skill(definitions, "upgrade").UpgradedSkill = "toughness", Bad),
                (definitions => Skill(definitions, "upgrade").UpgradedSkill = "battle_cry", Bad),
                (definitions => Skill(definitions, "upgrade").UpgradedSkill = "second_wind", Bad),
                (definitions => Skill(definitions, "upgrade").UpgradedSkill = "slash", Bad),
                (definitions => Skill(definitions, "whirlwind").HitIntervalTicks = 0, Bad),
                (definitions => Skill(definitions, "whirlwind").Target = SkillTarget.EnemiesAround, Bad),
                (definitions => Cone(definitions, "whirlwind"), Bad),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases, () => Upgraded(hits: 1, area: 1f));

            var toggled = new ToggleContent().Create();
            toggled.Skills.Add(new SkillDefinition { Key = "upgrade", IsPassive = true, UpgradedSkill = toggled.Skills.Find(skill => skill.IsToggle).Key, ExtraHits = 1 });
            Assert.That(() => new ContentBlobBuilder().Build(toggled), Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(Bad), "a toggle");
            var unknown = Upgraded(hits: 1, area: 0f);
            Skill(unknown, "upgrade").UpgradedSkill = "nothing";
            Assert.That(() => new ContentBlobBuilder().Build(unknown), Throws.InstanceOf<KeyNotFoundException>().With.Message.Contains("'nothing'"));
        }

        /// <summary>Extra hits fit every active attack, one with an area around the user or in a cone too; extra area alone needs no interval.</summary>
        [Test]
        public void Build_GoodUpgrades()
        {
            foreach (string area in new[] { AreaContent.Spin, AreaContent.Sweep })
            {
                var hits = Areas();
                Skill(hits, area).HitIntervalTicks = 3;
                hits.Skills.Add(new SkillDefinition { Key = "upgrade", IsPassive = true, UpgradedSkill = area, ExtraHits = 1 });
                Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(hits).Dispose(), area);
            }

            var burst = Upgraded(hits: 0, area: 1f);
            Skill(burst, "whirlwind").HitIntervalTicks = 0;
            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(burst).Dispose());
        }

        /// <summary>The most hits of one use count every upgrade of the skill, whoever learns them.</summary>
        [Test]
        public void Build_UpgradesOverMaxHits_Throws()
        {
            var definitions = Upgraded(hits: 4, area: 0f);
            Skill(definitions, "whirlwind").HitCount = 2;
            definitions.Skills.Add(new SkillDefinition { Key = "other_upgrade", IsPassive = true, UpgradedSkill = "whirlwind", ExtraHits = 4 });
            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(definitions).Dispose(), "ten in all");

            Skill(definitions, "whirlwind").HitCount = 3;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("'whirlwind'"));
        }

        /// <summary>A projectile speed is finite and never negative, and only an active Enemy skill that is no toggle flies.</summary>
        [Test]
        public void Build_BadProjectileSpeed_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Skill(definitions, "slash").ProjectileSpeed = -1f, "'slash' has ProjectileSpeed"),
                (definitions => Skill(definitions, "slash").ProjectileSpeed = float.NaN, "'slash' has ProjectileSpeed"),
                (definitions => Skill(definitions, "slash").ProjectileSpeed = float.PositiveInfinity, "'slash' has ProjectileSpeed"),
                (definitions => (Skill(definitions, "toughness").Target, Skill(definitions, "toughness").ProjectileSpeed) = (SkillTarget.Enemy, 12f), "'toughness' has ProjectileSpeed"),
                (definitions => (Skill(definitions, "slash").IsToggle, Skill(definitions, "slash").ProjectileSpeed) = (true, 12f), "'slash' has ProjectileSpeed"),
                (definitions => Skill(definitions, "battle_cry").ProjectileSpeed = 12f, "'battle_cry' has ProjectileSpeed"),
                (definitions => Skill(definitions, "second_wind").ProjectileSpeed = 12f, "'second_wind' has ProjectileSpeed"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>A push is finite and never negative, and only an active skill used on enemies that is no toggle has one.</summary>
        [Test]
        public void Build_BadPushDistance_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Skill(definitions, "slash").PushDistance = -1f, "'slash' has PushDistance"),
                (definitions => Skill(definitions, "slash").PushDistance = float.NaN, "'slash' has PushDistance"),
                (definitions => Skill(definitions, "slash").PushDistance = float.PositiveInfinity, "'slash' has PushDistance"),
                (definitions => (Skill(definitions, "toughness").Target, Skill(definitions, "toughness").PushDistance) = (SkillTarget.Enemy, 1f), "'toughness' has PushDistance"),
                (definitions => (Skill(definitions, "slash").IsToggle, Skill(definitions, "slash").PushDistance) = (true, 1f), "'slash' has PushDistance"),
                (definitions => Skill(definitions, "battle_cry").PushDistance = 1f, "'battle_cry' has PushDistance"),
                (definitions => Skill(definitions, "second_wind").PushDistance = 1f, "'second_wind' has PushDistance"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>
        /// A charge speed is finite and never negative, and only an active skill with one blow at one enemy that is no toggle, no
        /// shot and nobody's basic attack has one.
        /// </summary>
        [Test]
        public void Build_BadChargeSpeed_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (definitions => Skill(definitions, "whirlwind").ChargeSpeed = -1f, "'whirlwind' has ChargeSpeed"),
                (definitions => Skill(definitions, "whirlwind").ChargeSpeed = float.NaN, "'whirlwind' has ChargeSpeed"),
                (definitions => Skill(definitions, "whirlwind").ChargeSpeed = float.PositiveInfinity, "'whirlwind' has ChargeSpeed"),
                (definitions => (Skill(definitions, "toughness").Target, Skill(definitions, "toughness").ChargeSpeed) = (SkillTarget.Enemy, 10f), "'toughness' has ChargeSpeed"),
                (definitions => (Skill(definitions, "whirlwind").IsToggle, Skill(definitions, "whirlwind").ChargeSpeed) = (true, 10f), "'whirlwind' has ChargeSpeed"),
                (definitions => (Skill(definitions, "whirlwind").AreaRadius, Skill(definitions, "whirlwind").ChargeSpeed) = (1f, 10f), "'whirlwind' has ChargeSpeed"),
                (definitions => (Skill(definitions, "whirlwind").ProjectileSpeed, Skill(definitions, "whirlwind").ChargeSpeed) = (12f, 10f), "'whirlwind' has ChargeSpeed"),
                (definitions => (Skill(definitions, "whirlwind").HitCount, Skill(definitions, "whirlwind").HitIntervalTicks, Skill(definitions, "whirlwind").ChargeSpeed) = (2, 3, 10f), "'whirlwind' has ChargeSpeed"),
                (definitions => Skill(definitions, "slash").ChargeSpeed = 10f, "'slash' has ChargeSpeed"),
                (definitions => Skill(definitions, "battle_cry").ChargeSpeed = 10f, "'battle_cry' has ChargeSpeed"),
                (definitions => Skill(definitions, "second_wind").ChargeSpeed = 10f, "'second_wind' has ChargeSpeed"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>A potion's use is instant.</summary>
        [Test]
        public void Build_ChargeOfConsumable_Throws()
        {
            var consumable = Charging();
            consumable.Items.Find(item => item.Key == "rage_potion").UseSkill = ChargeContent.Charge;
            Assert.That(() => new ContentBlobBuilder().Build(consumable), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("the use skill of item 'rage_potion', so it can't charge"));
        }

        /// <summary>An enemy may charge by a skill, never by its basic attack; its kind says whether it does.</summary>
        [Test]
        public void Build_ChargeOfEnemy_OnlyAsASkill()
        {
            var definitions = new BoarContent().Add(new TestContent().Create());
            using (var blob = new ContentBlobBuilder().Build(definitions))
            {
                ref var content = ref blob.Value;
                Assert.That(content.Enemies[content.FindEnemy(new ContentId(BoarContent.Boar))].CanCharge, Is.True);
                Assert.That(content.Enemies[content.FindEnemy(new ContentId("rat_king"))].CanCharge, Is.False, "its skill is no charge");
                Assert.That(content.Enemies[content.FindEnemy(new ContentId("rat"))].CanCharge, Is.False);
            }

            definitions.Enemies.Find(enemy => enemy.Key == BoarContent.Boar).Skills.Clear();
            Rat(definitions).BasicAttackSkill = BoarContent.Charge;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'boar_charge'").And.Message.Contains("charge"));
        }

        [Test]
        public void Build_LeapAndHowl_InTheBlob()
        {
            using var blob = new ContentBlobBuilder().Build(Pack());

            ref var content = ref blob.Value;
            ref var leap = ref content.Skills[content.FindSkill(new ContentId(PackContent.Leap))];
            ref var howl = ref content.Skills[content.FindSkill(new ContentId(PackContent.Howl))];
            Assert.That((leap.PicksFarthest, leap.Summons, howl.PicksFarthest, howl.Summons), Is.EqualTo((true, false, false, true)));
            Assert.That((howl.SummonedEnemyId, howl.SummonCount), Is.EqualTo((new ContentId(PackContent.Wolf), PackContent.WolvesACall)));
            Assert.That((howl.SummonMinDistance, howl.SummonMaxDistance), Is.EqualTo((PackContent.MinDistance, PackContent.MaxDistance)));
            Assert.That(howl.HealthTriggers.ToArray(), Is.EqualTo(new[] { PackContent.FirstTrigger, PackContent.SecondTrigger }));
            Assert.That(leap.HealthTriggers.Length, Is.Zero);
            ref var leader = ref content.Enemies[content.FindEnemy(new ContentId(PackContent.Leader))];
            ref var wolf = ref content.Enemies[content.FindEnemy(new ContentId(PackContent.Wolf))];
            Assert.That((leader.SummonSkillId, leader.CanSummon, wolf.CanSummon), Is.EqualTo((new ContentId(PackContent.Howl), true, false)));
        }

        /// <summary>Only an enemy's active skill at one enemy that is nobody's basic attack picks the farthest.</summary>
        [Test]
        public void Build_BadPicksFarthest_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Message)[]
            {
                (d => Skill(d, "bite").PicksFarthest = true, "'bite' has PicksFarthest"),
                (d => Skill(d, PackContent.Howl).PicksFarthest = true, "'howl' has PicksFarthest"),
                (d => (Skill(d, PackContent.Leap).ChargeSpeed, Skill(d, PackContent.Leap).MinRange, Skill(d, PackContent.Leap).AreaRadius) = (0f, 0f, 1f), "'leap' has PicksFarthest"),
                (d => (Skill(d, "toughness").Target, Skill(d, "toughness").PicksFarthest) = (SkillTarget.Enemy, true), "'toughness' has PicksFarthest"),
                (d => Warrior(d).Skills.Add(PackContent.Leap), "'leap' is a skill of class 'warrior'"),
                (d => Warrior(d).Learnable.Add(new LearnableSkillDefinition { Skill = PackContent.Leap }), "'leap' is a skill of class 'warrior'"),
                (d => (Skill(d, PackContent.Leap).ChargeSpeed, d.Items.Find(item => item.Key == "rage_potion").UseSkill) = (0f, PackContent.Leap), "'leap' is the use skill of item 'rage_potion'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases, Pack);
        }

        /// <summary>
        /// A character is hit from beyond its search distance only by an enemy that lands beside it, and never from beyond the distance a
        /// character has from the start.
        /// </summary>
        [TestCase(8f, true, true, true)]
        [TestCase(8.5f, true, true, false)]
        [TestCase(8f, false, true, false)]
        [TestCase(8f, true, false, false)]
        public void Build_FarthestChargeBeyondMinSearchRadius(float range, bool picksFarthest, bool charges, bool isBuilt)
        {
            var rules = new DecisionRules { DefaultSearchRadius = 8f, MinSearchRadius = 5f, MaxSearchRadius = 20f };
            var definitions = Pack();
            var leap = Skill(definitions, PackContent.Leap);
            (leap.Range, leap.PicksFarthest, leap.ChargeSpeed) = (range, picksFarthest, charges ? leap.ChargeSpeed : 0f);

            if (isBuilt)
            {
                Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(definitions, default, rules).Dispose());
            }
            else
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions, default, rules), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'leap'").And.Message.Contains("SearchRadius"));
            }
        }

        /// <summary>The three fields of a call only together and in their bounds, on an enemy's Self skill that does nothing else.</summary>
        [Test]
        public void Build_BadSummon_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Message)[]
            {
                (d => Skill(d, PackContent.Howl).Summon = null, "'howl' has Summon"),
                (d => Skill(d, PackContent.Howl).SummonCount = 0, "'howl' has Summon"),
                (d => Skill(d, PackContent.Howl).SummonCount = -1, "'howl' has Summon"),
                (d => Skill(d, PackContent.Howl).SummonCount = 9, "'howl' has Summon"),
                (d => Triggers(d), "'howl' has Summon"),
                (d => Triggers(d, 100), "'howl' has Summon"),
                (d => Triggers(d, 0), "'howl' has Summon"),
                (d => Triggers(d, 50, 50), "'howl' has Summon"),
                (d => Triggers(d, 35, 70), "'howl' has Summon"),
                (d => Triggers(d, 90, 70, 50, 30, 10), "'howl' has Summon"),
                (d => (Skill(d, PackContent.Howl).Summon, Skill(d, PackContent.Howl).SummonCount) = (null, 0), "'howl' has Summon"),
                (d => Skill(d, PackContent.Howl).SummonMinDistance = -1f, "'howl' has Summon"),
                (d => Skill(d, PackContent.Howl).SummonMinDistance = PackContent.MaxDistance + 1f, "'howl' has Summon"),
                (d => Skill(d, PackContent.Howl).SummonMinDistance = float.NaN, "'howl' has Summon"),
                (d => (Skill(d, PackContent.Howl).SummonMinDistance, Skill(d, PackContent.Howl).SummonMaxDistance) = (0f, 0f), "'howl' has Summon"),
                (d => Skill(d, PackContent.Howl).SummonMaxDistance = float.PositiveInfinity, "'howl' has Summon"),
                (d => Skill(d, PackContent.Leap).SummonMinDistance = 1f, "'leap' has Summon"),
                (d => Skill(d, PackContent.Leap).SummonMaxDistance = 1f, "'leap' has Summon"),
                (d => Skill(d, PackContent.Howl).HealPercent = 10, "'howl' calls 'wolf'"),
                (d => Skill(d, PackContent.Howl).ManaAmount = 10, "'howl' calls 'wolf'"),
                (d => Skill(d, PackContent.Howl).Effect = "rage_fx", "'howl' calls 'wolf'"),
                (d => Skill(d, PackContent.Howl).IsPassive = true, "'howl'"),
                (d => (Skill(d, PackContent.Howl).Target, Skill(d, PackContent.Howl).Range) = (SkillTarget.Group, 5f), "'howl' calls 'wolf'"),
                (d => Skill(d, PackContent.Howl).Target = SkillTarget.Enemy, "'howl' calls 'wolf'"),
                (d => Kind(d, "rat").BasicAttackSkill = PackContent.Howl, "'howl' calls 'wolf'"),
                (d => Warrior(d).Skills.Add(PackContent.Howl), "'howl' is a skill of class 'warrior'"),
                (d => Warrior(d).Learnable.Add(new LearnableSkillDefinition { Skill = PackContent.Howl }), "'howl' is a skill of class 'warrior'"),
                (d => d.Items.Find(item => item.Key == "rage_potion").UseSkill = PackContent.Howl, "'howl' is the use skill of item 'rage_potion'"),
                (d => Kind(d, PackContent.Wolf).BodyRadius = 0.5f, "'leader' calls 'wolf'"),
                (d => Skill(d, PackContent.Howl).Summon = PackContent.Leader, "'leader' calls 'leader'"),
                (d => AddSecondHowl(d), "'leader' has two skills that call"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases, Pack);

            var dummies = new DummyContent().Add(Pack());
            Skill(dummies, PackContent.Howl).Summon = DummyContent.Dummy;
            Assert.That(() => new ContentBlobBuilder().Build(dummies), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'leader' calls '{DummyContent.Dummy}'"));

            var unknown = Pack();
            Skill(unknown, PackContent.Howl).Summon = "no_such";
            Assert.That(() => new ContentBlobBuilder().Build(unknown), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("no_such"));

            void Triggers(ContentDefinitions definitions, params int[] percents)
            {
                Skill(definitions, PackContent.Howl).HealthTriggers = new List<int>(percents);
            }

            void AddSecondHowl(ContentDefinitions definitions)
            {
                definitions.Skills.Add(new SkillDefinition { Key = "second_howl", Target = SkillTarget.Self, Summon = PackContent.Wolf, SummonCount = 1, SummonMaxDistance = 1f, HealthTriggers = new List<int> { 50 } });
                Kind(definitions, PackContent.Leader).Skills.Add("second_howl");
            }
        }

        /// <summary>Anywhere else nothing would clear away whom it called.</summary>
        [Test]
        public void Build_CallerOutsideABossLocation_Throws()
        {
            var definitions = Pack();
            definitions.Locations.Find(location => location.Key == "field").SpawnZones[0].Enemy = PackContent.Leader;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentException>().With.Message.Contains("'field'").And.Message.Contains("'leader'"));
        }

        /// <summary>The den of a leader that leaps and howls.</summary>
        private ContentDefinitions Pack()
        {
            var definitions = new PackContent().AddLeap(new PackContent().AddWithDen(new TestContent().Create()));
            Kind(definitions, PackContent.Leader).Skills.Add(PackContent.Leap);
            return definitions;
        }

        private EnemyDefinition Kind(ContentDefinitions definitions, string key)
        {
            return definitions.Enemies.Find(enemy => enemy.Key == key);
        }

        /// <summary>A charge strikes once and one enemy, so nothing upgrades it.</summary>
        [TestCase(1, 0f)]
        [TestCase(0, 1f)]
        public void Build_UpgradeOfCharge_Throws(int hits, float area)
        {
            var definitions = Charging();
            Skill(definitions, ChargeContent.Charge).HitIntervalTicks = 3;
            definitions.Skills.Add(new SkillDefinition { Key = "upgrade", IsPassive = true, UpgradedSkill = ChargeContent.Charge, ExtraHits = hits, ExtraAreaRadius = area });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("upgrades 'charge'"));
        }

        [Test]
        public void Build_ClassCastSpeedZero_Throws()
        {
            var definitions = new TestContent().Create();
            Warrior(definitions).BaseStats.CastSpeed = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("warrior"));
        }

        [Test]
        public void Build_EnemyCastSpeedZero_Throws()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).Stats.CastSpeed = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat"));
        }

        [Test]
        public void Build_LootEntryWithMinAboveMax_Throws()
        {
            var definitions = new TestContent().Create();
            var entry = definitions.LootTables[0].Entries[0];
            entry.Min = 3;
            entry.Max = 2;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("rat_loot"));
        }

        /// <summary>The roll's upper bound is Max + 1 (exclusive), so int.MaxValue would overflow it, as with GoldMax.</summary>
        [Test]
        public void Build_LootEntryWithMaxAtIntMax_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.LootTables[0].Entries[0].Max = int.MaxValue;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("rat_loot"));
        }

        [Test]
        public void Build_LootRolls_InTheBlobInContentOrder()
        {
            var definitions = new TestContent().Create();
            RatLoot(definitions).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1_000_000, Items = { "wooden_shield", "rusty_sword" } });
            RatLoot(definitions).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1, Items = { "iron_sword" } });

            using var blob = new ContentBlobBuilder().Build(definitions);
            var rolls = RollsOf(ref blob.Value, "rat");

            Assert.That(rolls.Select(roll => roll.ChancePerMillion), Is.EqualTo(new[] { 1_000_000, 1 }));
            Assert.That(rolls[0].Items, Is.EqualTo(new[] { new ContentId("wooden_shield"), new ContentId("rusty_sword") }));
            Assert.That(rolls[1].Items, Is.EqualTo(new[] { new ContentId("iron_sword") }));
        }

        [Test]
        public void Build_BadLootRoll_Throws()
        {
            AssertEachThrows<ArgumentOutOfRangeException>(new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => RatLoot(d).Rolls.Add(new LootRollDefinition { ChancePerMillion = 0, Items = { "rusty_sword" } }), "rat_loot"),
                (d => RatLoot(d).Rolls.Add(new LootRollDefinition { ChancePerMillion = -1, Items = { "rusty_sword" } }), "rat_loot"),
                (d => RatLoot(d).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1_000_001, Items = { "rusty_sword" } }), "rat_loot"),
                (d => RatLoot(d).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1000 }), "rat_loot"),
                (d => RatLoot(d).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1000, Items = { "rusty_sword", "wooden_shield", "rusty_sword" } }), "rusty_sword"),
            });
        }

        [Test]
        public void Build_LootRollWithUnknownItem_Throws()
        {
            AssertEachThrows<KeyNotFoundException>(new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => RatLoot(d).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1000, Items = { "rusty_sword", "no_such_item" } }), "rat_loot"),
                (d => RatLoot(d).Rolls.Add(new LootRollDefinition { ChancePerMillion = 1000, Items = { string.Empty } }), "rat_loot"),
            });
        }

        [Test]
        public void Build_UnitThatCanNotActOrMove_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Rat(d).Stats.AttackSpeed = 0, "rat"),
                (d => Rat(d).Stats.MoveSpeed = 0, "rat"),
                (d => Rat(d).Stats.MaxHp = 0, "rat"),
                (d => Rat(d).BodyRadius = 0f, "rat"),
                (d => Warrior(d).BaseStats.AttackSpeed = 0, "warrior"),
                (d => Warrior(d).BaseStats.MaxHp = 0, "warrior"),
                (d => Warrior(d).BodyRadius = 0.6f, "warrior"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>A hit is divided by the defense: a unit without one takes a hundred times the attack.</summary>
        [Test]
        public void Build_UnitWithoutDefense_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Rat(d).Stats.Defense = 0, "'rat'"),
                (d => Rat(d).Stats.MagicDefense = 0, "'rat'"),
                (d => Warrior(d).BaseStats.Defense = 0, "'warrior'"),
                (d => Warrior(d).BaseStats.MagicDefense = -1, "'warrior'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>The asset's whole points, as health is counted.</summary>
        [Test]
        public void Build_HealAmount_InHundredths()
        {
            var definitions = new TestContent().Create();
            var bandage = definitions.Skills.Find(skill => skill.Key == "drink_bandage");
            bandage.HealAmount = 30;
            using (var blob = new ContentBlobBuilder().Build(definitions))
            {
                Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("drink_bandage"))].AtLevel(1).HealAmount, Is.EqualTo(3000));
            }

            bandage.HealAmount = int.MaxValue / StatRules.Point + 1;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'drink_bandage'"));
        }

        [Test]
        public void Build_ClassRadiusHalfCell_Throws()
        {
            var definitions = new TestContent().Create();
            Warrior(definitions).BodyRadius = 0.5f;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("below 0.5"));
        }

        /// <summary>On open ground, so only the radius limit rejects it; just below the limit the same content builds.</summary>
        [Test]
        public void Build_EnemyRadiusAtWideLimit_Throws()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).BodyRadius = ContentBlobBuilder.MaxWideBodyRadius;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'rat'").And.Message.Contains("below 0.7"));

            Rat(definitions).BodyRadius = 0.69f;
            using var blob = new ContentBlobBuilder().Build(definitions);
            Assert.That(blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat"))].BodyRadius, Is.EqualTo(0.69f));
        }

        /// <summary>A wide enemy would spawn into a wall: a blocked cell or the map's edge touching its zone's cell, by a side or a corner.</summary>
        [TestCase(11, 10, 10, 10)]
        [TestCase(9, 9, 10, 10)]
        [TestCase(5, 5, 0, 10, Description = "the map's edge")]
        public void Build_WideEnemyZoneNextToWall_Throws(int blockedX, int blockedY, int zoneX, int zoneY)
        {
            var zoneCell = new int2(zoneX, zoneY);
            AssertWideEnemyThrows(zoneCell, zoneCell, new int2(blockedX, blockedY));
        }

        /// <summary>
        /// A gap one cell wide between two blocked cells, or between one and the map's edge (all blocked, so the gap is
        /// named at the cell before it).
        /// </summary>
        [TestCase(3, 4, 5, 4, 4, 4, Description = "west and east")]
        [TestCase(4, 3, 4, 5, 4, 4, Description = "north and south")]
        [TestCase(1, 4, 1, 4, 0, 3, Description = "the map's west edge")]
        [TestCase(4, 18, 4, 18, 3, 19, Description = "the map's north edge")]
        public void Build_WideEnemyRegionWithOneCellPassage_Throws(int firstX, int firstY, int secondX, int secondY, int cellX, int cellY)
        {
            AssertWideEnemyThrows(new int2(10, 10), new int2(cellX, cellY), new int2(firstX, firstY), new int2(secondX, secondY));
        }

        /// <summary>
        /// Blocked cells one row and two columns apart (or the transpose): no cell has both sides blocked, but the walls'
        /// nearest corners are one cell apart.
        /// </summary>
        [TestCase(3, 4, 5, 5, 4, 4)]
        [TestCase(3, 5, 5, 4, 4, 4)]
        [TestCase(4, 3, 5, 5, 4, 4)]
        [TestCase(5, 3, 4, 5, 4, 4)]
        public void Build_WideEnemyRegionWithStaggeredOneCellGap_Throws(int firstX, int firstY, int secondX, int secondY, int cellX, int cellY)
        {
            AssertWideEnemyThrows(new int2(10, 10), new int2(cellX, cellY), new int2(firstX, firstY), new int2(secondX, secondY));
        }

        [Test]
        public void Build_WideEnemyRegionTwoCellPassage_Builds()
        {
            var definitions = WideEnemyField(new int2(10, 10), new int2(3, 4), new int2(6, 4), new int2(14, 3), new int2(14, 6));

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.IsCreated, Is.True);
        }

        /// <summary>Blocked cells two rows and two columns apart: their corners are about 1.41 apart.</summary>
        [Test]
        public void Build_WideEnemyDiagonalGap_Builds()
        {
            var definitions = WideEnemyField(new int2(10, 10), new int2(3, 3), new int2(5, 5), new int2(14, 5), new int2(16, 3));

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.IsCreated, Is.True);
        }

        /// <summary>A one-cell room walled off from the zone's region: the wide enemy can't chase there.</summary>
        [Test]
        public void Build_WideEnemyOneCellPassageInAnotherRegion_Builds()
        {
            var definitions = WideEnemyField(new int2(10, 10), new int2(3, 4), new int2(5, 4), new int2(4, 3), new int2(4, 5));

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.IsCreated, Is.True);
        }

        [Test]
        public void Build_NarrowEnemyRegionWithOneCellPassage_Builds()
        {
            var definitions = WideEnemyField(new int2(10, 10), new int2(3, 4), new int2(5, 4), new int2(11, 10));
            Rat(definitions).BodyRadius = 0.49f;

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.IsCreated, Is.True);
        }

        [Test]
        public void Build_BadEnemyRewards_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => { Rat(d).GoldMin = 10; Rat(d).GoldMax = 5; }, "rat"),
                (d => Rat(d).GoldMin = -1, "rat"),
                (d => Rat(d).GoldMax = int.MaxValue, "rat"),
                (d => Rat(d).XpReward = -1, "rat"),
                (d => Rat(d).AggroRange = -1f, "rat"),
                (d => Rat(d).AggroRange = float.NaN, "rat"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_EnemyWithEqualGoldBounds_Valid()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).GoldMin = 0;
            Rat(definitions).GoldMax = 0;

            using var blob = new ContentBlobBuilder().Build(definitions);
            Assert.That(blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat"))].GoldMax, Is.EqualTo(0));
        }

        [Test]
        public void Build_BeastWithGold_Throws()
        {
            AssertEachThrows<ArgumentOutOfRangeException>(new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Rat(d).Kind = CreatureKind.Beast, "rat"),
                (d => (Rat(d).Kind, Rat(d).GoldMin, Rat(d).GoldMax) = (CreatureKind.Beast, 0, 1), "rat"),
            });
        }

        [Test]
        public void Build_BeastWithoutGold_Valid()
        {
            var definitions = new TestContent().Create();
            (Rat(definitions).Kind, Rat(definitions).GoldMin, Rat(definitions).GoldMax) = (CreatureKind.Beast, 0, 0);

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.IsCreated, Is.True);
        }

        [Test]
        public void Build_UnknownCreatureKind_Throws()
        {
            AssertEachThrows<ArgumentOutOfRangeException>(new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => (Rat(d).Kind, Rat(d).GoldMin, Rat(d).GoldMax) = ((CreatureKind)5, 0, 0), "rat"),
            });
        }

        /// <summary>Every enemy's kind: Humanoid is the default, so a new one that didn't state its own shows here.</summary>
        [Test]
        public void ShippedEnemies_CreatureKinds()
        {
            var kinds = new ShippedContent().Create().Enemies.Select(enemy => (enemy.Key, enemy.Kind));

            Assert.That(kinds, Is.EquivalentTo(new[]
            {
                ("rat", CreatureKind.Beast),
                ("rat_king", CreatureKind.Beast),
                ("wolf", CreatureKind.Beast),
                ("viper", CreatureKind.Beast),
                ("fox", CreatureKind.Beast),
                ("big_rat", CreatureKind.Beast),
                ("young_boar", CreatureKind.Beast),
                ("boar", CreatureKind.Beast),
                ("wild_dog", CreatureKind.Beast),
                ("spider", CreatureKind.Beast),
                ("bear", CreatureKind.Beast),
                ("pack_leader", CreatureKind.Beast),
                ("training_dummy", CreatureKind.Humanoid),
                ("bandit", CreatureKind.Humanoid),
                ("bandit_archer", CreatureKind.Humanoid),
                ("looter", CreatureKind.Humanoid),
            }));
        }

        [Test]
        public void Build_EnemyWithoutLootTable_Throws()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).LootTable = null;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'rat'"));
        }

        [Test]
        public void Build_EnemiesSharingLootTable_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Enemies.Find(enemy => enemy.Key == "rat_king").LootTable = Rat(definitions).LootTable;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'rat'").And.Message.Contains("'rat_king'"));
        }

        /// <summary>Every enemy type but a dummy has its own loot table (design rule), so one enemy's drops are tuned without touching another's.</summary>
        [Test]
        public void ShippedEnemies_EachHasItsOwnLootTable()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var owners = new Dictionary<ContentId, string>();

            foreach (var key in new[] { "rat", "rat_king", "wolf", "viper", "fox", "big_rat", "young_boar", "wild_dog", "boar", "bandit", "bandit_archer", "spider", "looter", "bear", "pack_leader" })
            {
                Assert.That(content.FindEnemy(new ContentId(key)), Is.GreaterThanOrEqualTo(0), $"{key} ships");
            }

            for (int i = 0; i < content.Enemies.Length; i++)
            {
                ref var enemy = ref content.Enemies[i];
                string key = enemy.Key.ToString();
                if (enemy.IsDummy)
                {
                    continue;
                }

                Assert.That(enemy.LootTableId, Is.Not.EqualTo(default(ContentId)), $"{key} has a loot table");
                Assert.That(content.FindLootTable(enemy.LootTableId), Is.GreaterThanOrEqualTo(0), $"{key}: its loot table ships");
                Assert.That(owners.TryAdd(enemy.LootTableId, key), Is.True, $"{key} shares its loot table with {(owners.TryGetValue(enemy.LootTableId, out var other) ? other : "")}");
            }
        }

        /// <summary>The chunk of an enemy has room for as many cooldowns as it has skills, the basic attack among them; more would lie outside it.</summary>
        [Test]
        public void ShippedEnemies_CooldownsFitTheChunk()
        {
            using var blob = BuildShipped();
            ref var enemies = ref blob.Value.Enemies;
            int room = TypeManager.GetTypeInfo<SkillCooldown>().BufferCapacity;

            for (int i = 0; i < enemies.Length; i++)
            {
                Assert.That(enemies[i].SkillIds.Length + 1, Is.LessThanOrEqualTo(room), enemies[i].Key.ToString());
            }
        }

        /// <summary>The bandit archer drops what the bandit does, its rolls with the same chances, and the bow it shoots (Yura, 2026-12-22) is in the starting rank's roll of both.</summary>
        [Test]
        public void ShippedBanditArcher_DropsTheBanditsLoot_AShortBowInIt()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var rolls = RollsOf(ref content, "bandit_archer");
            var bow = new ContentId("short_bow");
            var banditRolls = RollsOf(ref content, "bandit");

            Assert.That(content.Items[content.FindItem(bow)].Rank, Is.EqualTo(0));
            Assert.That(rolls.Count(roll => roll.Items.Contains(bow)), Is.EqualTo(1));
            Assert.That(rolls.Select(roll => roll.ChancePerMillion), Is.EqualTo(banditRolls.Select(roll => roll.ChancePerMillion)));
            Assert.That(rolls.Select(roll => roll.Items), Is.EqualTo(banditRolls.Select(roll => roll.Items)));
            Assert.That(LootOf(ref content, "bandit_archer"), Is.EqualTo(LootOf(ref content, "bandit")));
        }

        /// <summary>
        /// Whole items are worth something (Yura, 2026-12-27): one chance a kill for all of a rank together. A boss, known by its
        /// control immunity, drops them its own way. A roll may hold something else than equipment, but never beside it.
        /// </summary>
        [Test]
        public void ShippedEnemies_DropEquipmentOnlyByOneRareRollARank()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var chances = new Dictionary<int, int> { [0] = 1000, [1] = 100 };
            var enemies = new Dictionary<string, int[]>();

            for (int i = 0; i < content.Enemies.Length; i++)
            {
                if (content.Enemies[i].IsControlImmune)
                {
                    continue;
                }

                string key = content.Enemies[i].Key.ToString();
                foreach (var entry in LootOf(ref content, key))
                {
                    Assert.That(content.Items[content.FindItem(entry.ItemId)].Kind, Is.Not.EqualTo(ItemKind.Equipment), $"{key}: an entry drops equipment");
                }

                var ranks = new List<int>();
                foreach (var roll in RollsOf(ref content, key))
                {
                    var rolled = new List<int>();
                    foreach (var id in roll.Items)
                    {
                        ref var item = ref content.Items[content.FindItem(id)];
                        if (item.Kind == ItemKind.Equipment)
                        {
                            rolled.Add(item.Rank);
                        }
                    }

                    if (rolled.Count == 0)
                    {
                        continue;
                    }

                    Assert.That(rolled, Has.Count.EqualTo(roll.Items.Count), $"{key}: a roll mixes equipment with something else");
                    int rank = rolled[0];
                    Assert.That(rolled, Is.All.EqualTo(rank), $"{key}: a roll mixes ranks");
                    Assert.That(chances, Does.ContainKey(rank), $"{key}: rank {rank}");
                    Assert.That(roll.ChancePerMillion, Is.EqualTo(chances[rank]), $"{key}: rank {rank}");
                    ranks.Add(rank);
                }

                Assert.That(ranks, Is.Unique, $"{key}: one roll a rank");
                enemies.Add(key, ranks.ToArray());
            }

            Assert.That(enemies["rat"], Is.EqualTo(new[] { 0 }));
            Assert.That(enemies["wolf"], Is.EqualTo(new[] { 0 }));
            Assert.That(enemies["bandit"], Is.EqualTo(new[] { 0, 1 }));
            Assert.That(enemies["bandit_archer"], Is.EqualTo(new[] { 0, 1 }));
        }

        /// <summary>
        /// The demo's enemies get harder in this order, and a location's in its own: hit points, attack, experience and what a kill is
        /// worth on average strictly rise. Not compared are the bandits, who keep their numbers until their own location is made.
        /// </summary>
        [TestCase("rat", "young_boar", "boar", "wolf", "looter")]
        [TestCase("young_boar", "wild_dog", "boar")]
        public void ShippedEnemies_DifficultyOrder(params string[] order)
        {
            using var subscene = new SimulationSubscene();
            var economy = subscene.Find<SimConfigAuthoring>().CreateEconomyRules();
            using var blob = BuildShipped();
            ref var content = ref blob.Value;

            for (int i = 1; i < order.Length; i++)
            {
                int weaker = content.FindEnemy(new ContentId(order[i - 1]));
                int stronger = content.FindEnemy(new ContentId(order[i]));
                Assert.That(weaker, Is.GreaterThanOrEqualTo(0), $"{order[i - 1]} ships");
                Assert.That(stronger, Is.GreaterThanOrEqualTo(0), $"{order[i]} ships");
                string pair = $"{order[i - 1]} < {order[i]}";
                Assert.That(content.Enemies[stronger].Stats.MaxHp, Is.GreaterThan(content.Enemies[weaker].Stats.MaxHp), $"{pair}: MaxHp");
                Assert.That(content.Enemies[stronger].Stats.Attack, Is.GreaterThan(content.Enemies[weaker].Stats.Attack), $"{pair}: Attack");
                Assert.That(content.Enemies[stronger].XpReward, Is.GreaterThan(content.Enemies[weaker].XpReward), $"{pair}: experience");
                Assert.That(KillWorth(ref content, economy, order[i]), Is.GreaterThan(KillWorth(ref content, economy, order[i - 1])), $"{pair}: worth");
            }
        }

        [Test]
        public void ShippedRat_WorthLittle()
        {
            using var subscene = new SimulationSubscene();
            using var blob = BuildShipped();

            Assert.That(KillWorth(ref blob.Value, subscene.Find<SimConfigAuthoring>().CreateEconomyRules(), "rat"), Is.InRange(1.0, 3.0));
        }

        /// <summary>
        /// The outpost's beasts stand between the rat and the wolf in health and attack. A kill gives the experience the training counts
        /// on, so that its quests end at level 5.
        /// </summary>
        [Test]
        public void ShippedOutpostBeasts_BetweenTheRatAndTheWolf()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var rat = ref content.Enemies[content.FindEnemy(new ContentId("rat"))];
            ref var wolf = ref content.Enemies[content.FindEnemy(new ContentId("wolf"))];

            Assert.That(rat.XpReward, Is.EqualTo(20));
            foreach (var (key, radius, experience) in new[] { ("viper", 0.3f, 35), ("fox", 0.33f, 45), ("big_rat", 0.42f, 50) })
            {
                ref var beast = ref content.Enemies[content.FindEnemy(new ContentId(key))];
                Assert.That(beast.Stats.MaxHp, Is.GreaterThan(rat.Stats.MaxHp).And.LessThan(wolf.Stats.MaxHp), $"{key}: MaxHp");
                Assert.That(beast.Stats.Attack, Is.GreaterThan(rat.Stats.Attack).And.LessThan(wolf.Stats.Attack), $"{key}: Attack");
                Assert.That((beast.BodyRadius, beast.XpReward), Is.EqualTo((radius, experience)), key);
            }
        }

        /// <summary>What the training teaches on each: vipers poison, foxes help their own, only big rats attack first.</summary>
        [Test]
        public void ShippedOutpostBeasts_FightAsTheTrainingTeaches()
        {
            var enemies = new ShippedContent().Create().Enemies;

            var beasts = new[] { "rat", "viper", "fox", "big_rat" }.Select(key => enemies.Find(enemy => enemy.Key == key)).ToList();

            Assert.That(beasts.Select(beast => beast.Temperament), Is.EqualTo(new[] { Temperament.Passive, Temperament.Passive, Temperament.Passive, Temperament.Aggressive }));
            Assert.That(beasts.Select(beast => beast.Clan), Is.EqualTo(new[] { "", "", "foxes", "" }));
            Assert.That(beasts[2].AssistRange, Is.GreaterThan(0f), "a fox comes to help");
            Assert.That(beasts.Select(beast => beast.Skills), Is.EqualTo(new[] { new string[0], new[] { "poison_bite" }, new string[0], new string[0] }));
        }

        /// <summary>
        /// The fields' beasts, for a group whose companion starts at level 1: the boars are calm and alone, the dogs attack first and
        /// help each other.
        /// </summary>
        [TestCase("young_boar", 0.28f, 45, 3, 45, 60, 30)]
        [TestCase("wild_dog", 0.36f, 55, 5, 60, 65, 45)]
        [TestCase("boar", 0.45f, 110, 8, 85, 75, 85)]
        public void ShippedFieldsBeast_ItsNumbers(string key, float radius, int health, int attack, int defense, int magicDefense, int experience)
        {
            using var blob = BuildShipped();
            ref var beast = ref blob.Value.Enemies[blob.Value.FindEnemy(new ContentId(key))];

            Assert.That((beast.Stats.MaxHp, beast.Stats.Attack, beast.Stats.Defense, beast.Stats.MagicDefense), Is.EqualTo((health, attack, defense, magicDefense)));
            Assert.That((beast.BodyRadius, beast.XpReward, beast.GoldMax), Is.EqualTo((radius, experience, 0)));
            bool isDog = key == "wild_dog";
            Assert.That((beast.Temperament, beast.ClanId), Is.EqualTo(isDog ? (Temperament.Aggressive, new ContentId("wild_dogs")) : (Temperament.Passive, default)));
            Assert.That((beast.AggroRange, beast.LeashRange, beast.AssistRange), Is.EqualTo(isDog ? (6f, 15f, 5f) : (5f, 15f, 0f)));
            Assert.That(beast.CanCharge, Is.EqualTo(key == "boar"));
        }

        /// <summary>
        /// The old forest's enemies: wolves calm but together, spiders that attack first but each on its own, looters who do both, and
        /// the bear, calm and alone, with more than twice the health of any other.
        /// </summary>
        [TestCase("wolf", 0.39f, 130, 10, 100, 90, 110)]
        [TestCase("spider", 0.39f, 100, 10, 90, 90, 110)]
        [TestCase("looter", 0.3f, 150, 11, 130, 110, 130)]
        [TestCase("bear", 0.5f, 400, 18, 130, 120, 350)]
        public void ShippedForestEnemy_ItsNumbers(string key, float radius, int health, int attack, int defense, int magicDefense, int experience)
        {
            using var blob = BuildShipped();
            ref var enemy = ref blob.Value.Enemies[blob.Value.FindEnemy(new ContentId(key))];

            Assert.That((enemy.Stats.MaxHp, enemy.Stats.Attack, enemy.Stats.Defense, enemy.Stats.MagicDefense), Is.EqualTo((health, attack, defense, magicDefense)));
            Assert.That((enemy.BodyRadius, enemy.XpReward), Is.EqualTo((radius, experience)));
            Assert.That((enemy.GoldMin, enemy.GoldMax), Is.EqualTo(key == "looter" ? (5, 11) : (0, 0)));
            Assert.That((enemy.AggroRange, enemy.LeashRange, enemy.AssistRange), Is.EqualTo((6f, 15f, key is "wolf" or "looter" ? 5f : 0f)));
        }

        /// <summary>What each of them fights with: a spider has the viper's poison, a looter the bandit's slash, a bear its swipe besides its bite.</summary>
        [Test]
        public void ShippedForestEnemies_TheirSkills()
        {
            var enemies = new ShippedContent().Create().Enemies;

            Assert.That(SkillsOf("wolf"), Is.EqualTo(("wolf_bite", string.Empty)));
            Assert.That(SkillsOf("spider"), Is.EqualTo(("wolf_bite", "poison_bite")));
            Assert.That(SkillsOf("looter"), Is.EqualTo((SkillsOf("bandit").Basic, string.Empty)));
            Assert.That(SkillsOf("bear"), Is.EqualTo(("wolf_bite", "bear_swipe")));

            (string? Basic, string Others) SkillsOf(string key)
            {
                var enemy = enemies.Find(definition => definition.Key == key);
                return (enemy.BasicAttackSkill, string.Join(",", enemy.Skills));
            }
        }

        /// <summary>What no stun lands on is a boss, the training's dummies aside.</summary>
        [Test]
        public void ShippedBosses_ResistDebuffs()
        {
            var bosses = new ShippedContent().Create().Enemies.Where(enemy => enemy.IsControlImmune && !enemy.IsDummy).ToList();

            Assert.That(bosses.Select(boss => boss.Key), Is.SupersetOf(new[] { "rat_king", "pack_leader" }));
            foreach (var boss in bosses)
            {
                Assert.That(boss.Stats.DebuffResist, Is.Positive, boss.Key);
            }
        }

        /// <summary>The leader of the wolves attacks first and calls its clan from far, sees as far as it leaps, follows through its whole den, and nothing stuns it.</summary>
        [Test]
        public void ShippedPackLeader_ItsNumbers()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var leader = ref content.Enemies[content.FindEnemy(new ContentId("pack_leader"))];
            ref var wolf = ref content.Enemies[content.FindEnemy(new ContentId("wolf"))];
            ref var king = ref content.Enemies[content.FindEnemy(new ContentId("rat_king"))];

            Assert.That((leader.Stats.MaxHp, leader.Stats.Attack, leader.Stats.Defense, leader.Stats.MagicDefense), Is.EqualTo((15000, 18, 150, 130)));
            Assert.That((leader.XpReward, leader.GoldMax, leader.BodyRadius, leader.IsControlImmune), Is.EqualTo((1500, 0, 0.6f, true)));
            Assert.That((leader.AggroRange, leader.LeashRange, leader.AssistRange), Is.EqualTo((8f, 30f, 20f)));
            Assert.That(leader.Stats.DebuffResist, Is.EqualTo(king.Stats.DebuffResist));
            Assert.That((leader.Stats.MoveSpeed, leader.Stats.AttackSpeed, leader.Stats.BlockChance), Is.EqualTo((wolf.Stats.MoveSpeed, wolf.Stats.AttackSpeed, 0)), "as the wolf");
        }

        /// <summary>It bites, leaps at whoever stands farthest, who bleeds from it, and howls twice for four wolves that come from all around.</summary>
        [Test]
        public void ShippedPackLeader_ItsSkills()
        {
            var content = new ShippedContent().Create();
            var leader = content.Enemies.Find(enemy => enemy.Key == "pack_leader");
            Assert.That(leader.BasicAttackSkill, Is.EqualTo("leader_bite"));
            Assert.That(leader.Skills, Is.EqualTo(new[] { "leader_leap", "pack_howl" }));

            var bite = Skill(content, "leader_bite");
            Assert.That((bite.Target, bite.Range, bite.ImpactTicks, bite.CooldownTicks), Is.EqualTo((SkillTarget.Enemy, 0.6f, 5, 12)));
            Assert.That((bite.Kind, bite.DamagePercent, bite.MagicDamagePercent), Is.EqualTo((SkillKind.Physical, 100, 0)), "a blow a shield blocks");

            var leap = Skill(content, "leader_leap");
            Assert.That((leap.Target, leap.PicksFarthest, leap.MinRange, leap.Range, leap.ChargeSpeed), Is.EqualTo((SkillTarget.Enemy, true, 2f, 8f, 10f)));
            Assert.That((leap.ImpactTicks, leap.CooldownTicks, leap.DamagePercent, leap.Effect, leap.EffectChancePermille), Is.EqualTo((2, 100, 120, "bleeding", 1000)));

            var howl = Skill(content, "pack_howl");
            Assert.That((howl.Target, howl.ImpactTicks, howl.CooldownTicks, howl.DamagePercent), Is.EqualTo((SkillTarget.Self, 10, 0, 0)));
            Assert.That(howl.HealthTriggers, Is.EqualTo(new[] { 70, 35 }));
            Assert.That((howl.Summon, howl.SummonCount, howl.SummonMinDistance, howl.SummonMaxDistance), Is.EqualTo(("wolf", 4, 6f, 10f)));
        }

        /// <summary>A bear strikes everyone in front of it at once, harder than it bites.</summary>
        [Test]
        public void ShippedBearSwipe_EveryoneInFront()
        {
            var swipe = Skill(new ShippedContent().Create(), "bear_swipe");

            Assert.That((swipe.Target, swipe.ConeAngle, swipe.Range, swipe.MaxTargets), Is.EqualTo((SkillTarget.EnemiesInCone, 120, 1f, 0)));
            Assert.That((swipe.ImpactTicks, swipe.CooldownTicks, swipe.DamagePercent, swipe.Kind), Is.EqualTo((6, 60, 130, SkillKind.Physical)));
        }

        /// <summary>A boar charges from wherever it can't gore, harder than it gores and without a stun; its other blow is a plain one.</summary>
        [Test]
        public void ShippedBoar_ItsCharge()
        {
            var content = new ShippedContent().Create();
            var boar = content.Enemies.Find(enemy => enemy.Key == "boar");
            var gore = Skill(content, boar.BasicAttackSkill!);
            var charge = Skill(content, boar.Skills.Single());

            Assert.That((gore.Key, gore.DamagePercent, charge.Key), Is.EqualTo(("boar_gore", 100, "boar_charge")));
            Assert.That(charge.MinRange, Is.EqualTo(gore.Range));
            Assert.That((charge.Range, charge.ChargeSpeed, charge.CooldownTicks, charge.DamagePercent), Is.EqualTo((5f, 8f, 100, 150)));
            Assert.That(charge.Effect, Is.Null.Or.Empty, "no stun");
        }

        /// <summary>A big rat drops a potion now and then, of either kind, so that the training never needs the shop.</summary>
        [Test]
        public void ShippedBigRat_DropsPotionsNowAndThen()
        {
            using var blob = BuildShipped();

            var loot = LootOf(ref blob.Value, "big_rat");

            foreach (string potion in new[] { "heal_potion", "mana_potion" })
            {
                var entry = loot.Single(entry => entry.ItemId == new ContentId(potion));
                Assert.That(entry.ChancePermille, Is.InRange(1, 200), potion);
            }
        }

        /// <summary>What a kill brings on average, in gold: its gold and all it drops, the entries and the rolls, sold to the shop.</summary>
        private double KillWorth(ref ContentBlob content, EconomyRules economy, string enemyKey)
        {
            ref var enemy = ref content.Enemies[content.FindEnemy(new ContentId(enemyKey))];
            double worth = (enemy.GoldMin + enemy.GoldMax) / 2.0;
            foreach (var entry in LootOf(ref content, enemyKey))
            {
                worth += entry.ChancePermille / 1000.0 * (entry.Min + entry.Max) / 2.0 * PieceWorth(ref content, economy, entry.ItemId);
            }

            foreach (var (chancePerMillion, items) in RollsOf(ref content, enemyKey))
            {
                double listed = 0;
                foreach (var item in items)
                {
                    listed += PieceWorth(ref content, economy, item);
                }

                worth += chancePerMillion / 1_000_000.0 * listed / items.Count;
            }

            return worth;
        }

        /// <summary>One piece's share of a full stack's sale: the shop rounds a sale down, which one cheap piece alone would feel most.</summary>
        private double PieceWorth(ref ContentBlob content, EconomyRules economy, ContentId itemId)
        {
            ref var item = ref content.Items[content.FindItem(itemId)];
            return item.IsSellable ? economy.CalculateSellPrice(item.Price, item.MaxStack) / (double)item.MaxStack : 0;
        }

        private List<LootEntryBlob> LootOf(ref ContentBlob content, string enemyKey)
        {
            int enemy = content.FindEnemy(new ContentId(enemyKey));
            Assert.That(enemy, Is.GreaterThanOrEqualTo(0), $"{enemyKey} ships");
            ref var table = ref content.LootTables[content.FindLootTable(content.Enemies[enemy].LootTableId)];
            var entries = new List<LootEntryBlob>();
            for (int i = 0; i < table.Entries.Length; i++)
            {
                entries.Add(table.Entries[i]);
            }

            return entries;
        }

        private List<(int ChancePerMillion, List<ContentId> Items)> RollsOf(ref ContentBlob content, string enemyKey)
        {
            int enemy = content.FindEnemy(new ContentId(enemyKey));
            Assert.That(enemy, Is.GreaterThanOrEqualTo(0), $"{enemyKey} is in the content");
            ref var table = ref content.LootTables[content.FindLootTable(content.Enemies[enemy].LootTableId)];
            var rolls = new List<(int ChancePerMillion, List<ContentId> Items)>();
            for (int i = 0; i < table.Rolls.Length; i++)
            {
                rolls.Add((table.Rolls[i].ChancePerMillion, table.Rolls[i].ItemIds.ToArray().ToList()));
            }

            return rolls;
        }

        private LootTableDefinition RatLoot(ContentDefinitions definitions)
        {
            return definitions.LootTables.Find(table => table.Key == "rat_loot");
        }

        [Test]
        public void Build_BadSkillNumbers_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "battle_cry").DamagePercent = 50, "battle_cry"),
                (d => Skill(d, "drink_rage").DamagePercent = 10, "drink_rage"),
                (d => Skill(d, "slash").DamagePercent = -10, "slash"),
                (d => Skill(d, "slash").Range = -1f, "slash"),
                (d => Skill(d, "slash").CooldownTicks = -1, "slash"),
                (d => Skill(d, "slash").Range = float.NaN, "slash"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_SkillListedTwice_Throws()
        {
            var definitions = new TestContent().Create();
            Warrior(definitions).Skills.Add("battle_cry");

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'warrior' lists skill 'battle_cry' twice"));
        }

        [Test]
        public void Build_BadLocation_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Location(d, "arena").Size = new int2(0, 10), "arena"),
                (d => Location(d, "arena").Size = new int2(-2, -3), "arena"),
                (d => Location(d, "field").BlockedCells.Add(new int2(20, 10)), "field"),
                (d => Location(d, "arena").EntryPosition = new float2(10.5f, 1.5f), "arena"),
                (d => Location(d, "arena").EntryPosition = new float2(float.NaN, 1.5f), "arena"),
                (d => Location(d, "arena").BlockedCells.Add(new int2(1, 1)), "arena"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_BossLocation_KeepsItsKey_ItsEnemiesNeverComeAgain()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().CreateWithDen());

            ref var den = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId(TestContent.Den))];
            Assert.That((den.KeyItemId, den.IsBossLocation, den.SpawnZones[0].RespawnTicks), Is.EqualTo((new ContentId(TestContent.DenKey), true, 0)));
            ref var field = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("field"))];
            Assert.That((field.KeyItemId.IsNone, field.IsBossLocation), Is.EqualTo((true, false)));
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId(TestContent.DenKey))].Kind, Is.EqualTo(ItemKind.BossKey));
        }

        [Test]
        public void Build_BadBossLocation_Throws()
        {
            var cases = new (string Name, Action<ContentDefinitions, LocationDefinition> Break, string Words)[]
            {
                ("a key that isn't an item", (d, den) => den.KeyItem = "no_such_key", "no_such_key"),
                ("a key of another kind", (d, den) => den.KeyItem = "coal", "coal"),
                ("two locations of one key", (d, den) => { var arena = Location(d, "arena"); arena.KeyItem = TestContent.DenKey; arena.SpawnZones.Add(new TestContent().Zone("rat", 0, new int2(5, 5))); }, TestContent.DenKey),
                ("a key that opens nothing", (d, den) => d.Items.Add(new ItemDefinition { Key = "spare_key", Kind = ItemKind.BossKey, MaxStack = 99, IsSellable = false }), "spare_key"),
                ("the hub", (d, den) => { Location(d, "hub").IsHub = false; den.IsHub = true; }, TestContent.Den),
                ("an NPC", (d, den) => den.Npcs.Add(new NpcDefinition { Key = "guard", Cell = new int2(3, 3), Faces = new float2(-1f, 0f) }), TestContent.Den),
                ("a passage", (d, den) => den.Passages.Add(new PassageDefinition { Position = new float2(3.5f, 3.5f), Area = new PassageArea { Min = new float2(3f, 3f), Size = new float2(1f, 1f) }, Target = "field" }), TestContent.Den),
                ("nobody in it", (d, den) => den.SpawnZones.Clear(), TestContent.Den),
                ("an enemy that comes again", (d, den) => den.SpawnZones[0].RespawnTicks = 300, TestContent.Den),
            };

            foreach (var (name, change, words) in cases)
            {
                var definitions = new TestContent().CreateWithDen();
                change(definitions, Location(definitions, TestContent.Den));
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.InstanceOf<Exception>().With.Message.Contains($"'{words}'"), name);
            }
        }

        [Test]
        public void Build_LocationWalkability()
        {
            var definitions = new TestContent().Create();
            definitions.Locations.Find(l => l.Key == "arena").BlockedCells.Add(new int2(2, 3));
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var arena = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("arena"))];
            Assert.That(arena.Walkable[3 * 10 + 2], Is.False);
            Assert.That(arena.Walkable[0], Is.True);
        }

        [Test]
        public void Build_LowCells_OnlyThoseAreLow()
        {
            var definitions = new TestContent().Create();
            var definition = Location(definitions, "arena");
            definition.BlockedCells.Add(new int2(2, 3));
            new TestContent().AddLow(definition, new int2(4, 3), new int2(0, 9));

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var arena = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("arena"))];
            Assert.That(arena.IsLow.Length, Is.EqualTo(arena.Walkable.Length));
            for (int c = 0; c < arena.IsLow.Length; c++)
            {
                Assert.That(arena.IsLow[c], Is.EqualTo(c == 34 || c == 90), $"cell {c}");
                Assert.That(arena.Walkable[c], Is.EqualTo(c != 32 && c != 34 && c != 90), $"cell {c}");
            }
        }

        /// <summary>An NPC blocks its cell as something low, and splits what it stands between into regions as a wall does.</summary>
        [Test]
        public void Build_Npc_ItsCellBlockedAndLow()
        {
            var definitions = new TestContent().Create();
            var definition = Location(definitions, "arena");
            for (int x = 0; x < 10; x++)
            {
                if (x != 4)
                {
                    definition.BlockedCells.Add(new int2(x, 5));
                }
            }

            new DummyContent().Stand(definition, new int2(4, 5));

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var arena = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("arena"))];
            Assert.That(arena.Npcs.Length, Is.EqualTo(1));
            Assert.That((arena.Npcs[0].Id, arena.Npcs[0].Cell, arena.Npcs[0].Faces), Is.EqualTo((new ContentId(DummyContent.Npc), new int2(4, 5), new float2(-1f, 0f))));
            Assert.That((arena.Walkable[54], arena.IsLow[54]), Is.EqualTo((false, true)));
            Assert.That((arena.Walkable[44], arena.IsLow[44]), Is.EqualTo((true, false)));
            Assert.That(arena.Regions[44], Is.Not.EqualTo(arena.Regions[64]));
        }

        /// <summary>An NPC stands on free ground of its own, outside the hub, and looks somewhere.</summary>
        [Test]
        public void Build_BadNpc_Throws()
        {
            foreach (var (location, cells, spoil) in new (string, int2[], Action<LocationDefinition>?)[]
            {
                ("arena", new[] { new int2(4, 4) }, arena => arena.BlockedCells.Add(new int2(4, 4))),
                ("arena", new[] { new int2(10, 4) }, null),
                ("arena", new[] { new int2(4, 4), new int2(4, 4) }, null),
                // The entry's.
                ("arena", new[] { new int2(1, 1) }, null),
                // The rat's zone.
                ("field", new[] { new int2(10, 10) }, null),
                ("hub", new[] { new int2(4, 4) }, null),
                ("arena", new[] { new int2(4, 4) }, arena => arena.Npcs[0].Faces = float2.zero),
                ("arena", new[] { new int2(4, 4) }, arena => arena.Npcs[0].Faces = new float2(float.NaN, 1f)),
                ("arena", new[] { new int2(4, 4) }, arena => arena.Npcs[0].Key = ""),
            })
            {
                var definitions = new TestContent().Create();
                var definition = Location(definitions, location);
                foreach (var cell in cells)
                {
                    new DummyContent().Stand(definition, cell);
                }

                spoil?.Invoke(definition);

                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains($"'{location}'").And.Message.Contains("NPC"));
            }
        }

        [Test]
        public void Build_Passages_InContentOrder()
        {
            var definitions = new TestContent().Create();
            var definition = Location(definitions, "field");
            // Partly past the map's edge.
            var stairs = new PassageArea { Min = new float2(-2f, 3f), Size = new float2(3f, 1.5f) };
            definition.Passages.Add(new PassageDefinition { Position = new float2(8.5f, 3f), Area = stairs, Target = "cellar", IsFoundByWalking = true });
            definition.Passages.Add(new PassageDefinition { Position = new float2(2f, 9.5f), Area = _cell, Target = "hub" });

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var passages = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("field"))].Passages;
            Assert.That(passages.Length, Is.EqualTo(2));
            Assert.That((passages[0].Position, passages[0].Area.Min, passages[0].Area.Size, passages[0].Target, passages[0].IsFoundByWalking), Is.EqualTo((new float2(8.5f, 3f), stairs.Min, stairs.Size, new ContentId("cellar"), true)));
            Assert.That((passages[1].Position, passages[1].Target, passages[1].IsFoundByWalking), Is.EqualTo((new float2(2f, 9.5f), new ContentId("hub"), false)));
        }

        /// <summary>A passage leads somewhere else from ground a group can walk to from the entry, and nobody finds the hub by walking.</summary>
        [Test]
        public void Build_BadPassage_Throws()
        {
            var cellar = new PassageDefinition { Position = new float2(8.5f, 3f), Area = _cell, Target = "cellar", IsFoundByWalking = true };
            foreach (var (location, passage, block) in new (string, PassageDefinition, int2[])[]
            {
                ("hub", new PassageDefinition { Position = new float2(4.5f, 4.5f), Area = _cell, Target = "field" }, new int2[0]),
                ("field", new PassageDefinition { Position = cellar.Position, Area = _cell, Target = "" }, new int2[0]),
                ("field", new PassageDefinition { Position = cellar.Position, Area = _cell, Target = "nowhere" }, new int2[0]),
                ("field", new PassageDefinition { Position = cellar.Position, Area = _cell, Target = "field" }, new int2[0]),
                ("field", new PassageDefinition { Position = cellar.Position, Area = _cell, Target = "hub", IsFoundByWalking = true }, new int2[0]),
                ("field", new PassageDefinition { Position = new float2(float.NaN, 3f), Area = _cell, Target = "cellar" }, new int2[0]),
                ("field", new PassageDefinition { Position = new float2(20f, 3f), Area = _cell, Target = "cellar" }, new int2[0]),
                ("field", WithArea(default, default), new int2[0]),
                ("field", WithArea(default, new float2(1f, 0f)), new int2[0]),
                ("field", WithArea(default, new float2(-1f, 1f)), new int2[0]),
                ("field", WithArea(new float2(float.NaN, 0f), 1f), new int2[0]),
                ("field", WithArea(default, new float2(1f, float.PositiveInfinity)), new int2[0]),
                ("field", cellar, new[] { new int2(8, 3) }),
                // Free ground with walls all round it.
                ("field", cellar, new[] { new int2(7, 3), new int2(9, 3), new int2(8, 2), new int2(8, 4) }),
            })
            {
                var definitions = new TestContent().Create();
                var definition = Location(definitions, location);
                definition.Passages.Add(passage);
                definition.BlockedCells.AddRange(block);

                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains($"'{location}'").And.Message.Contains("Passage"), $"{location} to '{passage.Target}' at {passage.Position}, {passage.Area.Size} at {passage.Area.Min}");
            }

            PassageDefinition WithArea(float2 min, float2 size)
            {
                return new PassageDefinition { Position = cellar.Position, Area = new PassageArea { Min = min, Size = size }, Target = "cellar" };
            }
        }

        /// <summary>A low cell is a kind of blocked cell: one that isn't blocked, or lies outside the map, is a mistake of whoever made the definition.</summary>
        [TestCase(4, 3)]
        [TestCase(10, 3)]
        [TestCase(-1, 3)]
        public void Build_LowCellNotBlocked_Throws(int x, int y)
        {
            var definitions = new TestContent().Create();
            Location(definitions, "arena").LowCells.Add(new int2(x, y));

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'arena'").And.Message.Contains(new int2(x, y).ToString()));
        }

        [Test]
        public void Build_ZoneWithoutWalkableCell_Throws()
        {
            AssertZoneThrows(zone => zone.Cells.Clear());
        }

        [Test]
        public void Build_ZoneCellBlocked_Throws()
        {
            AssertZoneThrows(zone => zone.Cells.Add(new int2(3, 3)), field => field.BlockedCells.Add(new int2(3, 3)));
            AssertZoneThrows(zone => zone.Cells.Add(new int2(20, 3)));
            AssertZoneThrows(zone => zone.Cells.Add(new int2(-1, 3)));
        }

        [Test]
        public void Build_ZoneCountBelowOne_Throws()
        {
            AssertZoneThrows(zone => zone.Count = 0);
            AssertZoneThrows(zone => zone.Count = -1);
        }

        [Test]
        public void Build_ZoneRespawnTicksBelowOne_Throws()
        {
            AssertZoneThrows(zone => zone.RespawnTicks = 0);
        }

        [Test]
        public void Build_ZoneOverMaxEnemies_Throws()
        {
            AssertZoneThrows(zone => zone.Count = ContentBlobBuilder.MaxZoneEnemies + 1);
        }

        [Test]
        public void Build_ZoneOfMaxEnemies_Builds()
        {
            var definitions = new TestContent().Create();
            var zone = new TestContent().Zone("rat", 100, new int2(3, 3));
            zone.Count = ContentBlobBuilder.MaxZoneEnemies;
            Location(definitions, "field").SpawnZones.Add(zone);

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.Value.Locations[blob.Value.FindLocation(new ContentId("field"))].SpawnZones[1].Count, Is.EqualTo(ContentBlobBuilder.MaxZoneEnemies));
        }

        [Test]
        public void Build_ZoneUnknownEnemy_Throws()
        {
            AssertZoneThrows(zone => zone.Enemy = "wolf");
            AssertZoneThrows(zone => zone.Enemy = string.Empty);
        }

        [Test]
        public void Build_ZoneCellsSortedAndDistinct()
        {
            var definitions = new TestContent().Create();
            Location(definitions, "field").SpawnZones.Add(new TestContent().Zone("rat_king", 300, new int2(3, 2), new int2(1, 5), new int2(2, 2), new int2(3, 2), new int2(0, 5)));

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var zone = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("field"))].SpawnZones[1];
            var cells = new int2[zone.Cells.Length];
            for (int c = 0; c < cells.Length; c++)
            {
                cells[c] = zone.Cells[c];
            }

            Assert.That(cells, Is.EqualTo(new[] { new int2(2, 2), new int2(3, 2), new int2(0, 5), new int2(1, 5) }));
            Assert.That(zone.EnemyId, Is.EqualTo(new ContentId("rat_king")));
            Assert.That(zone.Count, Is.EqualTo(1));
            Assert.That(zone.RespawnTicks, Is.EqualTo(300));
        }

        [Test]
        public void Build_ZoneInHub_Throws()
        {
            var definitions = new TestContent().Create();
            Location(definitions, "hub").SpawnZones.Add(new TestContent().Zone("rat", 100, new int2(3, 3)));

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'hub'").And.Message.Contains("zone 0"));
        }

        /// <summary>Adds a valid second zone to the field, breaks it, and expects the bake to name the field and zone 1.</summary>
        private void AssertZoneThrows(System.Action<SpawnZoneDefinition> breakZone, System.Action<LocationDefinition>? breakField = null)
        {
            var definitions = new TestContent().Create();
            var field = Location(definitions, "field");
            var zone = new TestContent().Zone("rat", 100, new int2(4, 4));
            field.SpawnZones.Add(zone);
            breakZone(zone);
            breakField?.Invoke(field);

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'field'").And.Message.Contains("zone 1"));
        }

        /// <summary>The test content with the rat wide and its field zone on one cell, among the blocked cells.</summary>
        private ContentDefinitions WideEnemyField(int2 zoneCell, params int2[] blocked)
        {
            var definitions = new TestContent().Create();
            Rat(definitions).BodyRadius = 0.6f;
            var field = Location(definitions, "field");
            field.SpawnZones[0].Cells = new List<int2> { zoneCell };
            field.BlockedCells.AddRange(blocked);
            return definitions;
        }

        /// <summary>Expects the bake to name the field, the wide rat and the cell it does not fit.</summary>
        private void AssertWideEnemyThrows(int2 zoneCell, int2 namedCell, params int2[] blocked)
        {
            var definitions = WideEnemyField(zoneCell, blocked);

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException
                .With.Message.Contains("'field'").And.Message.Contains("'rat'").And.Message.Contains(namedCell.ToString()));
        }

        /// <summary>A former key means the item that names it; a living item's id, or one nobody names, means itself.</summary>
        [Test]
        public void Build_FormerKeys_Baked()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rusty_sword").FormerKeys.AddRange(new[] { "old_sword", "older_sword" });
            definitions.Items.Find(item => item.Key == "great_axe").FormerKeys.Add("old_axe");

            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;

            foreach (var (saved, current) in new[] { ("old_sword", "rusty_sword"), ("older_sword", "rusty_sword"), ("old_axe", "great_axe"), ("great_axe", "great_axe"), ("nothing", "nothing") })
            {
                Assert.That(content.CurrentItem(new ContentId(saved)), Is.EqualTo(new ContentId(current)), saved);
            }

            Assert.That(content.CurrentItem(default), Is.EqualTo(default(ContentId)));
            Assert.That(content.FindItem(new ContentId("old_sword")), Is.Negative, "only a save is read by former keys");
        }

        /// <summary>A former key means one item: it is no living item's and stands once.</summary>
        [TestCase("rusty_sword", "great_axe")]
        [TestCase("rusty_sword", "rusty_sword")]
        [TestCase("rusty_sword", "old_axe")]
        [TestCase("great_axe", "old_axe")]
        public void Build_FormerKeyTaken_Throws(string item, string formerKey)
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(candidate => candidate.Key == "great_axe").FormerKeys.Add("old_axe");
            definitions.Items.Find(candidate => candidate.Key == item).FormerKeys.Add(formerKey);

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains($"'{formerKey}'"));
        }

        /// <summary>The weapon type decides the hands: a weapon's authored equipment type must agree with it.</summary>
        [Test]
        public void Build_WeaponItem_EquipmentDisagreesWithType_Throws()
        {
            var definitions = new TestContent().Create();
            var sword = Item(definitions, "rusty_sword");
            sword.Weapon = WeaponType.TwoHandedAxe;
            Assert.That(sword.Equipment, Is.EqualTo(EquipmentType.OneHandedWeapon), "precondition");

            AssertItemThrows(definitions, "rusty_sword");
        }

        [Test]
        public void Build_WeaponOrShieldWithoutWeaponType_Throws()
        {
            foreach (var key in new[] { "rusty_sword", "great_axe", "wooden_shield" })
            {
                var definitions = new TestContent().Create();
                Item(definitions, key).Weapon = WeaponType.None;
                AssertItemThrows(definitions, key);
            }
        }

        [Test]
        public void Build_WeaponTypeOnNonWeapon_Throws()
        {
            foreach (var key in new[] { "leather_cap", "copper_ring", "cloth_cloak", "rat_tail" })
            {
                var definitions = new TestContent().Create();
                Item(definitions, key).Weapon = WeaponType.OneHandedSword;
                AssertItemThrows(definitions, key);
            }
        }

        /// <summary>A level never makes a weapon worse, so its attacks stay above 0 at every level.</summary>
        [Test]
        public void Build_EnhancementLoweringAWeaponsAttack_Throws([Values(StatType.Attack, StatType.MagicAttack)] StatType stat)
        {
            var definitions = new TestContent().Create();
            Item(definitions, "iron_sword").EnhancementModifiers.Add(new StatModifier { Stat = stat, Flat = -5 });

            AssertItemThrows(definitions, "iron_sword");
        }

        /// <summary>A weapon gives its holder's base attacks and speed, so it has all three.</summary>
        [Test]
        public void Build_WeaponWithoutItsNumbers_Throws()
        {
            foreach (var key in new[] { "rusty_sword", "great_axe" })
            {
                foreach (int speed in new[] { 0, -10 })
                {
                    var slow = new TestContent().Create();
                    Item(slow, key).AttackSpeed = speed;
                    AssertItemThrows(slow, key);
                }

                foreach (var stat in new[] { StatType.Attack, StatType.MagicAttack })
                {
                    var without = new TestContent().Create();
                    Item(without, key).Modifiers.RemoveAll(modifier => modifier.Stat == stat);
                    AssertItemThrows(without, key);

                    var percent = new TestContent().Create();
                    Item(percent, key).Modifiers.RemoveAll(modifier => modifier.Stat == stat);
                    Item(percent, key).Modifiers.Add(new StatModifier { Stat = stat, Percent = 10 });
                    AssertItemThrows(percent, key);
                }
            }
        }

        /// <summary>A shield is no weapon: alone in the hands it leaves them bare.</summary>
        [Test]
        public void Build_AttackSpeedOnNoWeapon_Throws()
        {
            foreach (var key in new[] { "wooden_shield", "leather_cap", "copper_ring", "rat_tail" })
            {
                var definitions = new TestContent().Create();
                Item(definitions, key).AttackSpeed = 100;
                AssertItemThrows(definitions, key);
            }
        }

        /// <summary>A shield is what it blocks with, and its defense counts only on a hit it blocks.</summary>
        [TestCase(StatType.BlockChance)]
        [TestCase(StatType.BlockDefense)]
        public void Build_ShieldWithoutItsBlock_Throws(StatType stat)
        {
            var without = new TestContent().Create();
            Item(without, "wooden_shield").Modifiers.RemoveAll(modifier => modifier.Stat == stat);
            AssertItemThrows(without, "wooden_shield");

            var negative = new TestContent().Create();
            Item(negative, "wooden_shield").Modifiers.Add(new StatModifier { Stat = stat, Flat = -5 });
            AssertItemThrows(negative, "wooden_shield");
        }

        [Test]
        public void Build_ShieldWithDefense_Throws([Values] bool isEnhancement, [Values] bool isPercent)
        {
            var definitions = EnhanceableShield();
            var defense = new StatModifier { Stat = StatType.Defense, Flat = isPercent ? 0 : 1, Percent = isPercent ? 1 : 0 };
            var shield = Item(definitions, "wooden_shield");
            (isEnhancement ? shield.EnhancementModifiers : shield.Modifiers).Add(defense);

            AssertRefusedWith(definitions, "wooden_shield", "Defense");
        }

        [Test]
        public void Build_EnhancementRaisesAShieldsBlock_Built()
        {
            using var blob = new ContentBlobBuilder().Build(EnhanceableShield());

            ref var shield = ref blob.Value.Items[blob.Value.FindItem(new ContentId("wooden_shield"))];
            Assert.That((shield.EnhancementModifiers[0].Stat, shield.EnhancementModifiers[0].Flat), Is.EqualTo((StatType.BlockDefense, 3)));
        }

        /// <summary>Only a held shield blocks, so what makes a block possible stands on shields alone; and it is a number of points.</summary>
        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(-1, 0)]
        public void Build_BlockDefenseOnAnythingButAShield_Throws(int percent, int flat)
        {
            AssertModifierRefusedEverywhere(new StatModifier { Stat = StatType.BlockDefense, Flat = flat, Percent = percent });
        }

        /// <summary>Chances add up in points, so a percent of one would be something else than it says.</summary>
        [Test]
        public void Build_PercentOfBlockChance_Throws()
        {
            AssertModifierRefusedEverywhere(new StatModifier { Stat = StatType.BlockChance, Flat = 50, Percent = 10 });
        }

        /// <summary>A raise has the modifiers of the first level in other numbers, so one of its own may be a percent.</summary>
        [Test]
        public void Build_PercentOfBlockChanceInARaise_Throws()
        {
            var definitions = new TestContent().Create();
            var passive = Skill(definitions, "toughness");
            passive.PassiveModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.BlockChance, Flat = 50 } };
            passive.Raises.Add(new SkillLevelDefinition { Level = 2, GoldCost = 400, PassiveModifiers = { new StatModifier { Stat = StatType.BlockChance, Flat = 60, Percent = 10 } } });

            AssertRefusedWith(definitions, "toughness", "BlockChance");
        }

        [Test]
        public void Build_PercentOfABlockOnAShield_Throws([Values(StatType.BlockChance, StatType.BlockDefense)] StatType stat, [Values] bool isEnhancement)
        {
            var definitions = EnhanceableShield();
            var shield = Item(definitions, "wooden_shield");
            (isEnhancement ? shield.EnhancementModifiers : shield.Modifiers).Add(new StatModifier { Stat = stat, Percent = 10 });

            AssertRefusedWith(definitions, "wooden_shield", stat.ToString());
        }

        /// <summary>A passive, a buff, a set and any item may raise the chance of whoever holds a shield.</summary>
        [Test]
        public void Build_FlatBlockChance_AnywhereBuilt()
        {
            foreach (var (place, _, modifiers) in ModifierPlaces(out var definitions))
            {
                modifiers.Add(new StatModifier { Stat = StatType.BlockChance, Flat = 150 });
                Assert.That(() => new ContentBlobBuilder().Build(definitions).Dispose(), Throws.Nothing, place);
            }
        }

        /// <summary>A class blocks by its shield.</summary>
        [Test]
        public void Build_BaseBlockOnAClass_Throws([Values(StatType.BlockChance, StatType.BlockDefense)] StatType stat)
        {
            var definitions = new TestContent().Create();
            definitions.Classes.Find(definition => definition.Key == "warrior").BaseStats.Set(stat, 1);

            AssertRefusedWith(definitions, "warrior", stat.ToString());
        }

        /// <summary>An enemy has no shield to take off: it blocks with both numbers or has neither.</summary>
        [TestCase(0, 0, false)]
        [TestCase(200, 50, false)]
        [TestCase(200, 0, true)]
        [TestCase(0, 50, true)]
        [TestCase(-1, -1, true)]
        [TestCase(1001, 50, true)]
        public void Build_EnemyBlock_BothOrNeither(int chance, int defense, bool isRefused)
        {
            var definitions = new TestContent().Create();
            var rat = definitions.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.BlockChance, rat.Stats.BlockDefense) = (chance, defense);

            if (isRefused)
            {
                AssertRefusedWith(definitions, "rat", "BlockChance");
                return;
            }

            using var blob = new ContentBlobBuilder().Build(definitions);
            var stats = blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat"))].Stats;
            Assert.That((stats.BlockChance, stats.BlockDefense), Is.EqualTo((chance, defense)));
        }

        [Test]
        public void Build_AttackSpeed_InTheBlob()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "great_axe").AttackSpeed = 80;

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var content = ref blob.Value;
            Assert.That(content.Items[content.FindItem(new ContentId("great_axe"))].AttackSpeed, Is.EqualTo(80));
            Assert.That(content.Items[content.FindItem(new ContentId("wooden_shield"))].AttackSpeed, Is.Zero);
            Assert.That(content.Classes[0].CharacterStats, Is.EqualTo(new TestContent().NeutralStats()));
        }

        /// <summary>A class nobody gave base stats would count as far below neutral in all of them.</summary>
        [Test]
        public void Build_ClassBaseStatBelowOne_Throws([Values(StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence, StatType.Wisdom, StatType.Willpower)] StatType stat)
        {
            var definitions = new TestContent().Create();
            definitions.Classes.Find(definition => definition.Key == "warrior").CharacterStats.Set(stat, 0);

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains(stat.ToString()));
        }

        /// <summary>The base stats are left out: the growth's block can't hold one.</summary>
        private static IEnumerable<StatType> StatsWithoutGrowth => Enum.GetValues(typeof(StatType)).Cast<StatType>()
            .Where(stat => !default(BaseStatBlock).Holds(stat) && stat != StatType.MaxHp && stat != StatType.MaxMana);

        /// <summary>Attacks and defenses grow by the config's LevelBonusPercent, and nothing else grows.</summary>
        [Test]
        public void Build_GrowthOfAnythingButHealthAndMana_Throws([ValueSource(nameof(StatsWithoutGrowth))] StatType stat)
        {
            var definitions = new TestContent().Create();
            definitions.Classes.Find(definition => definition.Key == "warrior").GrowthPerLevel.Set(stat, 1);

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("GrowthPerLevel"));
        }

        /// <summary>
        /// An enemy has no base stats, so an effect that lands on one and changes one would do nothing: a skill used on enemies
        /// that no enemy has, and an enemy's skill on its own side. An enemy's debuff lands on characters and may.
        /// </summary>
        [TestCase("whirlwind", "rage_fx", null, true)]
        [TestCase("battle_cry", "battle_cry_fx", "rat", true)]
        [TestCase("battle_cry", "battle_cry_fx", null, false)]
        [TestCase("poison_bite", "poison", "rat", false)]
        public void Build_EffectChangingAnEnemysBaseStat_Throws(string skillKey, string effectKey, string? enemyKey, bool isRefused)
        {
            var definitions = new TestContent().Create();
            Skill(definitions, skillKey).Effect = effectKey;
            foreach (var enemy in definitions.Enemies)
            {
                enemy.Skills.Remove(skillKey);
                if (enemy.Key == enemyKey)
                {
                    enemy.Skills.Add(skillKey);
                }
            }

            var valid = new ContentBlobBuilder().Build(definitions);
            valid.Dispose();
            definitions.Effects.Find(effect => effect.Key == effectKey).Modifiers.Add(new StatModifier { Stat = StatType.Strength, Flat = -5 });

            if (isRefused)
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{skillKey}'").And.Message.Contains($"'{effectKey}'").And.Message.Contains("Strength"));
                return;
            }

            using var blob = new ContentBlobBuilder().Build(definitions);
            Assert.That(blob.IsCreated, Is.True);
        }

        /// <summary>Only the helmet, the armor, the gloves and the boots carry an armor type (Yura, 2026-12-20).</summary>
        [Test]
        public void Build_ArmorTypeOutsideHelmetArmorGlovesBoots_Throws()
        {
            foreach (var key in new[] { "cloth_cloak", "copper_ring", "wooden_shield", "rat_tail" })
            {
                var definitions = new TestContent().Create();
                Item(definitions, key).Armor = ArmorType.Light;
                AssertItemThrows(definitions, key);
            }
        }

        /// <summary>The helmet and the armor each need an armor type (Yura, 2026-12-20).</summary>
        [Test]
        public void Build_HelmetOrArmorWithoutArmorType_Throws()
        {
            foreach (var key in new[] { "leather_cap", "cloth_armor", "iron_helmet" })
            {
                var definitions = new TestContent().Create();
                Item(definitions, key).Armor = ArmorType.None;
                AssertItemThrows(definitions, key);
            }
        }

        /// <summary>Gloves and boots may go with any armor (Yura): without a type, or with one as any armor piece.</summary>
        [Test]
        public void Build_GlovesAndBoots_WithATypeOrWithout([Values(EquipmentType.Gloves, EquipmentType.Boots)] EquipmentType equipment, [Values] ArmorType armor)
        {
            var definitions = new TestContent().Create();
            definitions.Items.Add(new ItemDefinition { Key = "piece", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = equipment, Armor = armor, Price = 100 });

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var content = ref blob.Value;
            Assert.That(content.Items[content.FindItem(new ContentId("piece"))].Armor, Is.EqualTo(armor));
        }

        /// <summary>An item holds one type; several bits (a skill's "any of these") or an unknown bit are refused.</summary>
        [Test]
        public void Build_TypeWithSeveralBits_Throws()
        {
            var weapon = new TestContent().Create();
            Item(weapon, "rusty_sword").Weapon = WeaponType.OneHandedSword | WeaponType.OneHandedAxe;
            AssertItemThrows(weapon, "rusty_sword");

            // On an item that takes no weapon type at all, so only the bits check can refuse it for its bits.
            var nonWeapon = new TestContent().Create();
            Item(nonWeapon, "copper_ring").Weapon = WeaponType.OneHandedSword | WeaponType.OneHandedAxe;
            Assert.That(() => new ContentBlobBuilder().Build(nonWeapon), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'copper_ring'").And.Message.Contains("at most one known type"));

            var armor = new TestContent().Create();
            Item(armor, "leather_cap").Armor = ArmorType.Light | ArmorType.Heavy;
            AssertItemThrows(armor, "leather_cap");

            var unknown = new TestContent().Create();
            Item(unknown, "cloth_armor").Armor = (ArmorType)8;
            AssertItemThrows(unknown, "cloth_armor");
        }

        [Test]
        public void Build_ItemTypes_Baked()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var content = ref blob.Value;
            ref var axe = ref content.Items[content.FindItem(new ContentId("great_axe"))];
            ref var shield = ref content.Items[content.FindItem(new ContentId("wooden_shield"))];
            ref var helmet = ref content.Items[content.FindItem(new ContentId("iron_helmet"))];
            ref var cloak = ref content.Items[content.FindItem(new ContentId("cloth_cloak"))];

            Assert.That((axe.Weapon, axe.Armor), Is.EqualTo((WeaponType.TwoHandedAxe, ArmorType.None)));
            Assert.That((shield.Weapon, shield.Armor), Is.EqualTo((WeaponType.Shield, ArmorType.None)));
            Assert.That((helmet.Weapon, helmet.Armor), Is.EqualTo((WeaponType.None, ArmorType.Heavy)));
            Assert.That((cloak.Weapon, cloak.Armor), Is.EqualTo((WeaponType.None, ArmorType.None)));
        }

        /// <summary>Only buffs have exclusive groups (Yura, 2026-12-21, M3 answer 5).</summary>
        [Test]
        public void Build_GroupOnDebuff_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Effects.Find(effect => effect.Key == "poison").ExclusiveGroup = "venom";
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("poison"));
        }

        /// <summary>
        /// An item's EffectPriority is the level its use skill's buff counts at: at least 1, and above 1 only on a consumable
        /// whose use skill applies an effect (the heal potion's and a trophy's would mean nothing).
        /// </summary>
        [Test]
        public void Build_PriorityWithoutBuff_Throws([Values("heal_potion", "rat_tail")] string itemKey, [Values(0, 2)] int priority)
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == itemKey).EffectPriority = priority;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(itemKey));
        }

        [Test]
        public void Build_PriorityBelowOne_OnBuffPotion_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rage_potion").EffectPriority = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rage_potion"));
        }

        /// <summary>An effect on a unit holds its level and strength in two bytes each (ActiveEffect.MaxStrength), so no content goes above.</summary>
        [Test]
        public void Build_EffectAboveWhatAUnitHolds_Throws([Values] bool isItem)
        {
            Assert.That(() => new ContentBlobBuilder().Build(WithStrength(ActiveEffect.MaxStrength)).Dispose(), Throws.Nothing);
            Assert.That(() => new ContentBlobBuilder().Build(WithStrength(ActiveEffect.MaxStrength + 1)), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(isItem ? "rage_potion" : "battle_cry"));

            ContentDefinitions WithStrength(int strength)
            {
                var definitions = new TestContent().Create();
                if (isItem)
                {
                    definitions.Items.Find(item => item.Key == "rage_potion").EffectPriority = strength;
                }
                else
                {
                    Skill(definitions, "battle_cry").Raises.Add(new SkillLevelDefinition { Level = 4, CooldownTicks = 150, EffectPowerPercent = strength });
                }

                return definitions;
            }
        }

        /// <summary>A group is baked as the id of its name; an effect without one has none. An item's priority is baked as set, 1 by default.</summary>
        [Test]
        public void Build_EffectGroups_Baked()
        {
            using var blob = new ContentBlobBuilder().Build(new ExclusiveContent().Create());
            ref var content = ref blob.Value;

            Assert.That(content.Effects[content.FindEffect(new ContentId("battle_cry_fx"))].GroupId, Is.EqualTo(new ContentId(ExclusiveContent.AttackGroup)));
            Assert.That(content.Effects[content.FindEffect(new ContentId("rage_fx"))].GroupId, Is.EqualTo(new ContentId(ExclusiveContent.AttackGroup)));
            Assert.That(content.Effects[content.FindEffect(new ContentId(ExclusiveContent.GuardEffect))].GroupId, Is.EqualTo(new ContentId("defense")));
            Assert.That(content.Effects[content.FindEffect(new ContentId("poison"))].GroupId.IsNone, Is.True);
            Assert.That(content.Items[content.FindItem(new ContentId("rage_potion"))].EffectPriority, Is.EqualTo(ExclusiveContent.PotionPriority));
            Assert.That(content.Items[content.FindItem(new ContentId("heal_potion"))].EffectPriority, Is.EqualTo(1));
            Assert.That(content.Items[content.FindItem(new ContentId("rat_tail"))].EffectPriority, Is.EqualTo(1));
        }

        /// <summary>The basic attack takes no requirement (M2 [builder]): a character can always swing.</summary>
        [Test]
        public void Build_RequirementOnBasicAttack_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").Weapons = WeaponType.OneHandedSword;

            AssertSkillThrows(definitions, "slash");
        }

        /// <summary>
        /// The skills a class, an enemy or an item names as its basic attack know it (Plan 06 M5), and no other skill; a bow
        /// names its shot.
        /// </summary>
        [Test]
        public void Build_IsBasicAttack_OfClassesEnemiesAndItems()
        {
            using var blob = new ContentBlobBuilder().Build(new BowContent().Create());
            ref var content = ref blob.Value;

            var basic = new List<ContentId>();
            for (int i = 0; i < content.Skills.Length; i++)
            {
                if (content.Skills[i].IsBasicAttack)
                {
                    basic.Add(content.Skills[i].Id);
                }
            }

            Assert.That(basic, Is.EquivalentTo(new[] { new ContentId("slash"), new ContentId("bite"), new ContentId(BowContent.Shot) }));
            Assert.That(content.Items[content.FindItem(new ContentId(BowContent.ShortBow))].BasicAttackSkillId, Is.EqualTo(new ContentId(BowContent.Shot)));
            Assert.That(content.Items[content.FindItem(new ContentId("rusty_sword"))].BasicAttackSkillId.IsNone, Is.True);
        }

        /// <summary>
        /// A bow of either type names its shot and nothing else does; the shot flies to an enemy, hits physically (every
        /// bow's basic shot does, a magic bow's too) and obeys the rules of every basic attack: no weapon or armor type, no
        /// raises, no mana cost, no toggle.
        /// </summary>
        [Test]
        public void Build_BadBowAttack_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Item(d, BowContent.ShortBow).BasicAttackSkill = null, "'short_bow'"),
                (d => Item(d, BowContent.RuneBow).BasicAttackSkill = null, "'rune_bow'"),
                (d => Item(d, BowContent.RuneBow).BasicAttackSkill = "", "'rune_bow'"),
                (d => Item(d, "rusty_sword").BasicAttackSkill = BowContent.Shot, "'rusty_sword'"),
                (d => Item(d, "wooden_shield").BasicAttackSkill = BowContent.Shot, "'wooden_shield'"),
                (d => Item(d, "copper_ring").BasicAttackSkill = BowContent.Shot, "'copper_ring'"),
                (d => Item(d, "rage_potion").BasicAttackSkill = BowContent.Shot, "'rage_potion'"),
                (d => Item(d, "rat_tail").BasicAttackSkill = BowContent.Shot, "'rat_tail'"),
                (d => Item(d, BowContent.ShortBow).BasicAttackSkill = "slash", "'short_bow'"),
                (d => Skill(d, BowContent.Shot).ProjectileSpeed = 0f, "'bow_shot'"),
                (d => Skill(d, BowContent.Shot).Kind = SkillKind.Magic, "'bow_shot'"),
                (d => Skill(d, BowContent.Shot).MagicDamagePercent = 50, "'bow_shot'"),
                (d => (Skill(d, BowContent.Shot).DamagePercent, Skill(d, BowContent.Shot).Effect) = (0, "poison"), "'bow_shot'"),
                (d => Skill(d, BowContent.Shot).Weapons = WeaponType.PhysicalBow, "'bow_shot'"),
                (d => Skill(d, BowContent.Shot).Raises.Add(new SkillLevelDefinition { CooldownTicks = 30, DamagePercent = 300 }), "'bow_shot'"),
                (d => Skill(d, BowContent.Shot).ManaCost = 1, "'bow_shot'"),
                (d => Skill(d, BowContent.Shot).IsToggle = true, "'bow_shot'"),
            };

            for (int i = 0; i < cases.Length; i++)
            {
                var definitions = new BowContent().Create();
                cases[i].Break(definitions);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(cases[i].Key), $"case {i}");
            }

            var unknown = new BowContent().Create();
            Item(unknown, BowContent.ShortBow).BasicAttackSkill = "no_such_skill";
            Assert.That(() => new ContentBlobBuilder().Build(unknown), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("'short_bow'"));
        }

        /// <summary>A spear names its own basic attack too: a blow of physical damage alone, where a bow's flies.</summary>
        [Test]
        public void Build_BadSpearAttack_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Item(d, TestContent.Spear).BasicAttackSkill = null, "'spear'"),
                (d => Item(d, TestContent.Spear).BasicAttackSkill = "", "'spear'"),
                (d => Item(d, "rusty_sword").BasicAttackSkill = TestContent.SpearJab, "'rusty_sword'"),
                (d => Skill(d, TestContent.SpearJab).ProjectileSpeed = 12f, "'spear'"),
                (d => Skill(d, TestContent.SpearJab).MagicDamagePercent = 50, "'spear'"),
                (d => Skill(d, TestContent.SpearJab).Kind = SkillKind.Magic, "'spear'"),
                (d => (Skill(d, TestContent.SpearJab).DamagePercent, Skill(d, TestContent.SpearJab).Effect) = (0, "poison"), "'spear'"),
            };

            for (int i = 0; i < cases.Length; i++)
            {
                var definitions = new TestContent().CreateWithGuardian();
                cases[i].Break(definitions);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(cases[i].Key), $"case {i}");
            }

            using var blob = new ContentBlobBuilder().Build(new TestContent().CreateWithGuardian());
            ref var content = ref blob.Value;
            Assert.That(content.Items[content.FindItem(new ContentId(TestContent.Spear))].BasicAttackSkillId, Is.EqualTo(new ContentId(TestContent.SpearJab)));
            Assert.That(content.Skills[content.FindSkill(new ContentId(TestContent.SpearJab))].IsBasicAttack, Is.True);
        }

        /// <summary>
        /// A basic attack, whoever's it is, is no class's or enemy's ordinary skill: used as one it would share the basic
        /// attack's cooldown and crits. A class may list its own (the characters don't know it as a skill), and an enemy may
        /// share another's as its own basic attack.
        /// </summary>
        [Test]
        public void Build_BasicAttackAsOrdinarySkill_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Warrior(d).Skills.Add(BowContent.Shot), "'bow_shot'"),
                (d => Warrior(d).Skills.Add("bite"), "'bite'"),
                (d => Warrior(d).Learnable.Add(new LearnableSkillDefinition { Skill = BowContent.Shot, Level = 1 }), "'bow_shot'"),
                (d => Warrior(d).Learnable.Add(new LearnableSkillDefinition { Skill = "bite", Level = 1 }), "'bite'"),
                (d => Rat(d).Skills.Add(BowContent.Shot), "'bow_shot'"),
                (d => Rat(d).Skills.Add("slash"), "'slash'"),
                (d => Rat(d).Skills.Add("bite"), "'bite'"),
            };

            for (int i = 0; i < cases.Length; i++)
            {
                var definitions = new BowContent().Create();
                cases[i].Break(definitions);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(cases[i].Key), $"case {i}");
            }

            var shared = new BowContent().Create();
            Rat(shared).BasicAttackSkill = BowContent.Shot;
            Assert.That(() => new ContentBlobBuilder().Build(shared).Dispose(), Throws.Nothing, "an enemy's own basic attack may be a bow's");
        }

        /// <summary>A consumable's use skill takes no requirement (M2 [builder]): a potion works in any hands.</summary>
        [Test]
        public void Build_RequirementOnConsumableUseSkill_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "drink_rage").Weapons = WeaponType.OneHandedSword;

            AssertSkillThrows(definitions, "drink_rage");
        }

        /// <summary>Enemies hold no equipment, so their skills (and basic attacks) take no requirement (M2 [builder]).</summary>
        [Test]
        public void Build_RequirementOnEnemySkill_Throws()
        {
            foreach (var key in new[] { "bite", "poison_bite" })
            {
                var definitions = new TestContent().Create();
                Skill(definitions, key).Weapons = WeaponType.OneHandedAxe;
                AssertSkillThrows(definitions, key);
            }
        }

        /// <summary>
        /// A passive that changes slots takes no requirement (M2 [builder]): taking a weapon off must not drop the off hand's
        /// weapon or shrink a full inventory.
        /// </summary>
        [Test]
        public void Build_RequirementOnDualWieldOrSlotPassive_Throws()
        {
            var dualWield = new TestContent().Create();
            Skill(dualWield, "dual_wield").Weapons = WeaponType.OneHandedSword;
            AssertSkillThrows(dualWield, "dual_wield");

            var packMule = new TestContent().Create();
            Skill(packMule, "pack_mule").Armors = ArmorType.Light;
            AssertSkillThrows(packMule, "pack_mule");

            var beside = new TestContent().CreateWithGuardian();
            Skill(beside, TestContent.SpearAndShield).Weapons = WeaponType.Spear;
            AssertSkillThrows(beside, TestContent.SpearAndShield);
        }

        /// <summary>Active skills are bound only to weapon types (Yura, 2026-12-21).</summary>
        [Test]
        public void Build_ArmorRequirementOnActiveSkill_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "whirlwind").Armors = ArmorType.Heavy;

            AssertSkillThrows(definitions, "whirlwind");
        }

        /// <summary>A requirement holds only known type bits; several of them mean "any of these". 1024 was the wand and stays unused.</summary>
        [Test]
        public void Build_SkillRequirementUnknownBit_Throws()
        {
            foreach (int bit in new[] { 1024, 2048 })
            {
                var weapon = new TestContent().Create();
                Skill(weapon, "whirlwind").Weapons = WeaponType.OneHandedSword | (WeaponType)bit;
                AssertSkillThrows(weapon, "whirlwind");
            }

            var armor = new TestContent().Create();
            Skill(armor, "toughness").Armors = ArmorType.Heavy | (ArmorType)8;
            AssertSkillThrows(armor, "toughness");
        }

        [Test]
        public void Build_SkillRequirements_Baked()
        {
            var definitions = new TestContent().Create();
            var swordsAndAxes = WeaponType.OneHandedSword | WeaponType.TwoHandedAxe;
            Skill(definitions, "whirlwind").Weapons = swordsAndAxes;
            Skill(definitions, "toughness").Weapons = WeaponType.Shield;
            Skill(definitions, "toughness").Armors = ArmorType.Light | ArmorType.Heavy;
            Skill(definitions, "battle_cry").Weapons = WeaponType.OneHandedStaff;

            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            ref var whirlwind = ref content.Skills[content.FindSkill(new ContentId("whirlwind"))];
            ref var toughness = ref content.Skills[content.FindSkill(new ContentId("toughness"))];
            ref var cry = ref content.Skills[content.FindSkill(new ContentId("battle_cry"))];
            ref var slash = ref content.Skills[content.FindSkill(new ContentId("slash"))];

            Assert.That((whirlwind.Weapons, whirlwind.Armors), Is.EqualTo((swordsAndAxes, ArmorType.None)));
            Assert.That((toughness.Weapons, toughness.Armors), Is.EqualTo((WeaponType.Shield, ArmorType.Light | ArmorType.Heavy)));
            Assert.That((cry.Weapons, cry.Armors), Is.EqualTo((WeaponType.OneHandedStaff, ArmorType.None)), "a class's starting skill may be bound");
            Assert.That((slash.Weapons, slash.Armors), Is.EqualTo((WeaponType.None, ArmorType.None)));
        }

        /// <summary>
        /// A skill without raises (Plan 06 M3 Task 2) bakes one level from its own fields, with effect power 100 and no needs
        /// (learning's are on the class); any level asked for is clamped to it.
        /// </summary>
        [Test]
        public void Build_SkillWithoutRaises_OneLevelFromItsFields()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "spark").MagicDamagePercent = 40;
            Skill(definitions, "drink_bandage").HealPercent = 5;

            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            ref var spark = ref content.Skills[content.FindSkill(new ContentId("spark"))];
            ref var bandage = ref content.Skills[content.FindSkill(new ContentId("drink_bandage"))];
            ref var toughness = ref content.Skills[content.FindSkill(new ContentId("toughness"))];

            Assert.That((spark.MaxLevel, bandage.MaxLevel, toughness.MaxLevel), Is.EqualTo((1, 1, 1)));
            ref var attack = ref spark.AtLevel(1);
            Assert.That((attack.CooldownTicks, attack.DamagePercent, attack.MagicDamagePercent, attack.HealPercent, attack.HealAmount, attack.EffectPowerPercent), Is.EqualTo((20, 100, 40, 0, 0, 100)));
            Assert.That((attack.Needs.Level, attack.Needs.GoldCost, attack.Needs.BookItemId), Is.EqualTo((0, 0, default(ContentId))), "level 1's needs are the class's");
            Assert.That((attack.Damages, attack.Heals, spark.Damages, spark.Heals), Is.EqualTo((true, false, true, false)));

            ref var heal = ref bandage.AtLevel(1);
            Assert.That((heal.HealPercent, heal.HealAmount, heal.Heals, heal.Damages, bandage.Heals), Is.EqualTo((5, PointReads.Hundredths(30), true, false, true)));

            ref var passive = ref toughness.AtLevel(1);
            Assert.That(passive.PassiveModifiers.Length, Is.EqualTo(1));
            var modifier = passive.PassiveModifiers[0];
            Assert.That((modifier.Stat, modifier.Percent, modifier.SourceSkillId), Is.EqualTo((StatType.MaxHp, 10, new ContentId("toughness"))));

            Assert.That((spark.AtLevel(0).DamagePercent, spark.AtLevel(5).MagicDamagePercent), Is.EqualTo((100, 40)), "clamped to 1…MaxLevel");
        }

        /// <summary>
        /// Raises bake as levels 2 and up, in the order listed, with their needs and values; a raised passive's modifiers are
        /// tagged with the skill only, like level 1's.
        /// </summary>
        [Test]
        public void Build_SkillRaises_LevelsInOrder()
        {
            var definitions = new TestContent().Create();
            var whirlwind = Skill(definitions, "whirlwind");
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 7, GoldCost = 400, CooldownTicks = 90, DamagePercent = 175 });
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 9, GoldCost = 800, Book = "rare_spellbook", CooldownTicks = 80, DamagePercent = 200 });
            Skill(definitions, "battle_cry").Raises.Add(new SkillLevelDefinition { Level = 4, GoldCost = 100, CooldownTicks = 150, EffectPowerPercent = 125 });
            Skill(definitions, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 5, CooldownTicks = 300, HealPercent = 35, HealAmount = 12 });
            Skill(definitions, "toughness").Raises.Add(new SkillLevelDefinition
            {
                Level = 3,
                PassiveModifiers = { new StatModifier { Stat = StatType.MaxHp, Percent = 15, SourceItemId = new ContentId("rusty_sword") } },
            });

            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            ref var baked = ref content.Skills[content.FindSkill(new ContentId("whirlwind"))];
            Assert.That(baked.MaxLevel, Is.EqualTo(3));
            ref var first = ref baked.AtLevel(1);
            ref var second = ref baked.AtLevel(2);
            ref var third = ref baked.AtLevel(3);
            Assert.That((first.CooldownTicks, first.DamagePercent, first.Needs.Level, first.Needs.GoldCost), Is.EqualTo((100, 150, 0, 0)));
            Assert.That((second.CooldownTicks, second.DamagePercent, second.EffectPowerPercent), Is.EqualTo((90, 175, 100)));
            Assert.That((second.Needs.Level, second.Needs.GoldCost, second.Needs.BookItemId), Is.EqualTo((7, 400, default(ContentId))));
            Assert.That((third.CooldownTicks, third.DamagePercent), Is.EqualTo((80, 200)));
            Assert.That((third.Needs.Level, third.Needs.GoldCost, third.Needs.BookItemId), Is.EqualTo((9, 800, new ContentId("rare_spellbook"))));
            Assert.That(baked.AtLevel(4).DamagePercent, Is.EqualTo(200), "clamped to MaxLevel");

            ref var cry = ref content.Skills[content.FindSkill(new ContentId("battle_cry"))];
            Assert.That((cry.AtLevel(1).EffectPowerPercent, cry.AtLevel(2).EffectPowerPercent), Is.EqualTo((100, 125)));

            ref var wind = ref content.Skills[content.FindSkill(new ContentId("second_wind"))];
            Assert.That((wind.AtLevel(2).HealPercent, wind.AtLevel(2).HealAmount, wind.AtLevel(2).Heals), Is.EqualTo((35, PointReads.Hundredths(12), true)));

            ref var toughness = ref content.Skills[content.FindSkill(new ContentId("toughness"))];
            Assert.That(toughness.AtLevel(2).PassiveModifiers.Length, Is.EqualTo(1));
            var modifier = toughness.AtLevel(2).PassiveModifiers[0];
            Assert.That((modifier.Stat, modifier.Percent, modifier.SourceSkillId), Is.EqualTo((StatType.MaxHp, 15, new ContentId("toughness"))));
            Assert.That(modifier.SourceItemId.IsNone, Is.True, "tagged with the skill only");
        }

        /// <summary>
        /// Every level has level 1's shape (M3 [builder]): it damages, heals, applies its effect and has a cooldown on every
        /// level or on none (a raise that forgets its cooldown fails), and a passive's modifiers name the same stats in the
        /// same order.
        /// </summary>
        [Test]
        public void Build_RaiseChangesShape_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100 }), "'whirlwind'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100, DamagePercent = 160, HealAmount = 10 }), "'whirlwind'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100, DamagePercent = 160, EffectPowerPercent = 150 }), "'whirlwind'"),
                (d => Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 300 }), "'second_wind'"),
                (d => Skill(d, "battle_cry").Raises.Add(new SkillLevelDefinition { CooldownTicks = 150, EffectPowerPercent = 0 }), "'battle_cry'"),
                (d => Skill(d, "toughness").Raises.Add(new SkillLevelDefinition { PassiveModifiers = { new StatModifier { Stat = StatType.Attack, Percent = 15 } } }), "'toughness'"),
                (d => Skill(d, "toughness").Raises.Add(new SkillLevelDefinition()), "'toughness'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { DamagePercent = 160 }), "'whirlwind'"),
                (d => Skill(d, "toughness").Raises.Add(new SkillLevelDefinition { CooldownTicks = 10, PassiveModifiers = { new StatModifier { Stat = StatType.MaxHp, Percent = 15 } } }), "'toughness'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>
        /// A skill without levels never comes from the bake, but its AtLevel reads through a pointer: the editor's checks
        /// refuse an empty list as BlobArray's own indexer refuses an index out of range.
        /// </summary>
        [Test]
        public void AtLevel_NoLevels_Throws()
        {
            var builder = new BlobBuilder(Allocator.Temp);
            ref var root = ref builder.ConstructRoot<SkillBlob>();
            builder.Allocate(ref root.Levels, 0);
            using var skill = builder.CreateBlobAssetReference<SkillBlob>(Allocator.Temp);
            builder.Dispose();

            Assert.That(() => { skill.Value.AtLevel(1); }, Throws.TypeOf<IndexOutOfRangeException>());
        }

        /// <summary>A raise's needs and values are never negative, its character level at least 1 and its heal percent at most 100.</summary>
        [Test]
        public void Build_RaiseNegativeValue_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { DamagePercent = 160, CooldownTicks = -1 }), "'whirlwind'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100, DamagePercent = 160, GoldCost = -1 }), "'whirlwind'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100, DamagePercent = 160, Level = 0 }), "'whirlwind'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100, DamagePercent = 160, MagicDamagePercent = -1 }), "'whirlwind'"),
                (d =>
                {
                    Skill(d, "spark").MagicDamagePercent = 10;
                    Skill(d, "spark").Raises.Add(new SkillLevelDefinition { CooldownTicks = 20, DamagePercent = -1, MagicDamagePercent = 20 });
                }, "'spark'"),
                (d => Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 300, HealPercent = 40, HealAmount = -1 }), "'second_wind'"),
                (d => Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 300, HealPercent = 101 }), "'second_wind'"),
                (d => Skill(d, "battle_cry").Raises.Add(new SkillLevelDefinition { CooldownTicks = 150, EffectPowerPercent = -10 }), "'battle_cry'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>Needs never go down: a level needs a character level at least the previous raise's.</summary>
        [Test]
        public void Build_RaiseNeedsLevelBelowPrevious_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 9, CooldownTicks = 100, DamagePercent = 175 });
            Skill(definitions, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 200 });
            AssertSkillThrows(definitions, "whirlwind");

            var equal = new TestContent().Create();
            Skill(equal, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 175 });
            Skill(equal, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 200 });
            using var blob = new ContentBlobBuilder().Build(equal);
            Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("whirlwind"))].MaxLevel, Is.EqualTo(3), "an equal level is no step down");
        }

        /// <summary>A raise's book is a known SkillBook item, as learning's is.</summary>
        [Test]
        public void Build_RaiseBookNotABook_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100, DamagePercent = 175, Book = "rusty_sword" });
            AssertSkillThrows(definitions, "whirlwind");

            var unknown = new TestContent().Create();
            Skill(unknown, "whirlwind").Raises.Add(new SkillLevelDefinition { CooldownTicks = 100, DamagePercent = 175, Book = "no_such_book" });
            Assert.That(() => new ContentBlobBuilder().Build(unknown), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("'whirlwind'"));
        }

        /// <summary>A passive that adds slots or allows dual wield has one level (M3 [builder]).</summary>
        [Test]
        public void Build_RaisesOnSlotOrDualWieldPassive_Throws()
        {
            var packMule = new TestContent().Create();
            Skill(packMule, "pack_mule").Raises.Add(new SkillLevelDefinition());
            AssertSkillThrows(packMule, "pack_mule");

            var dualWield = new TestContent().Create();
            Skill(dualWield, "dual_wield").Raises.Add(new SkillLevelDefinition());
            AssertSkillThrows(dualWield, "dual_wield");

            var beside = new TestContent().CreateWithGuardian();
            Skill(beside, TestContent.SpearAndShield).Raises.Add(new SkillLevelDefinition());
            AssertSkillThrows(beside, TestContent.SpearAndShield);
        }

        /// <summary>A shield stands beside two-handed melee weapons only: one hand leaves room for it anyway, and a bow has none.</summary>
        [Test]
        public void Build_ShieldBeside_TwoHandedMeleeTypesOnly()
        {
            foreach (var types in new[] { WeaponType.Spear, WeaponType.TwoHandedSword | WeaponType.TwoHandedAxe | WeaponType.TwoHandedStaff })
            {
                var definitions = new TestContent().Create();
                Skill(definitions, "dual_wield").ShieldBeside = types;
                using var blob = new ContentBlobBuilder().Build(definitions);
                Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("dual_wield"))].ShieldBeside, Is.EqualTo(types));
            }

            foreach (var type in new[] { WeaponType.OneHandedSword, WeaponType.OneHandedAxe, WeaponType.OneHandedStaff, WeaponType.Shield, WeaponType.PhysicalBow, WeaponType.MagicBow, (WeaponType)1024 })
            {
                var definitions = new TestContent().Create();
                Skill(definitions, "dual_wield").ShieldBeside = WeaponType.Spear | type;
                AssertRefusedWith(definitions, "dual_wield", "ShieldBeside");
            }
        }

        /// <summary>A pair has a weapon in each hand.</summary>
        [Test]
        public void Build_PairedWeapons_OneHandedTypesOnly()
        {
            foreach (var types in new[] { WeaponType.OneHandedSword, WeaponType.OneHandedAxe | WeaponType.OneHandedStaff })
            {
                var definitions = new TestContent().Create();
                Skill(definitions, "dual_wield").PairedWeapons = types;
                using var blob = new ContentBlobBuilder().Build(definitions);
                Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("dual_wield"))].PairedWeapons, Is.EqualTo(types));
            }

            foreach (var type in new[] { WeaponType.TwoHandedSword, WeaponType.TwoHandedAxe, WeaponType.Spear, WeaponType.Shield, WeaponType.PhysicalBow, WeaponType.MagicBow, WeaponType.TwoHandedStaff, (WeaponType)1024 })
            {
                var definitions = new TestContent().Create();
                Skill(definitions, "dual_wield").PairedWeapons = WeaponType.OneHandedSword | type;
                AssertRefusedWith(definitions, "dual_wield", "PairedWeapons");
            }
        }

        [Test]
        public void Build_Parry_BakedAndChangesStats()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());

            ref var parry = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId(TestContent.Parry))];
            Assert.That((parry.NeedsPair, parry.ParryChancePermille, parry.CounterChancePermille), Is.EqualTo((true, 150, 500)));
            Assert.That(parry.ChangesStats, Is.True, "learning it counts the chances, though it has no modifiers");
            ref var dualWield = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("dual_wield"))];
            Assert.That((dualWield.NeedsPair, dualWield.ParryChancePermille, dualWield.ChangesStats), Is.EqualTo((false, 0, false)));
        }

        /// <summary>A pair of any one-handed types, or of several; without a type there would be nothing to ask of the hands.</summary>
        [Test]
        public void Build_NeedsPair_OnlyOnAPassiveOfOneHandedWeapons()
        {
            AssertBakes(skill => skill.Weapons = WeaponType.OneHandedAxe | WeaponType.OneHandedStaff);

            AssertParryRefused(skill => skill.Weapons = WeaponType.None, "NeedsPair");
            AssertParryRefused(skill => skill.Weapons = WeaponType.OneHandedSword | WeaponType.TwoHandedSword, "NeedsPair");
            AssertParryRefused(skill => skill.Weapons = WeaponType.Shield, "NeedsPair");

            var active = new TestContent().Create();
            (Skill(active, "whirlwind").Weapons, Skill(active, "whirlwind").NeedsPair) = (WeaponType.OneHandedSword, true);
            AssertRefusedWith(active, "whirlwind", "NeedsPair");
        }

        [Test]
        public void Build_ParryAndCounterChance_InPermille_EachWithWhatItNeeds()
        {
            AssertBakes(skill => (skill.ParryChancePermille, skill.CounterChancePermille) = (1000, 1000));
            AssertBakes(skill => skill.CounterChancePermille = 0);
            AssertBakes(skill => (skill.ParryChancePermille, skill.CounterChancePermille) = (0, 0));

            AssertParryRefused(skill => skill.ParryChancePermille = -1, "ParryChancePermille");
            AssertParryRefused(skill => skill.ParryChancePermille = 1001, "ParryChancePermille");
            AssertParryRefused(skill => skill.NeedsPair = false, "ParryChancePermille");
            AssertParryRefused(skill => skill.CounterChancePermille = -1, "CounterChancePermille");
            AssertParryRefused(skill => skill.CounterChancePermille = 1001, "CounterChancePermille");
            AssertParryRefused(skill => skill.ParryChancePermille = 0, "CounterChancePermille");
            AssertParryRefused(skill => skill.Raises.Add(new SkillLevelDefinition()), "ParryChancePermille");
        }

        private void AssertBakes(Action<SkillDefinition> edit)
        {
            var definitions = new TestContent().Create();
            edit(Skill(definitions, TestContent.Parry));
            Assert.That(() => new ContentBlobBuilder().Build(definitions).Dispose(), Throws.Nothing);
        }

        private void AssertParryRefused(Action<SkillDefinition> edit, string field)
        {
            var definitions = new TestContent().Create();
            edit(Skill(definitions, TestContent.Parry));
            AssertRefusedWith(definitions, TestContent.Parry, field);
        }

        [Test]
        public void Build_ShieldBesideOnActiveSkill_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "whirlwind").ShieldBeside = WeaponType.Spear;

            AssertSkillThrows(definitions, "whirlwind");
        }

        /// <summary>
        /// A basic attack, an enemy's skill and a consumable's use skill keep one level (Yura's answers 1 and 7, M3 [builder]):
        /// nobody raises them, and they count as level 1.
        /// </summary>
        [Test]
        public void Build_RaisesOnBasicAttackOrEnemyOrConsumableSkill_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "slash").Raises.Add(new SkillLevelDefinition { CooldownTicks = 10, DamagePercent = 120 }), "'slash'"),
                (d => Skill(d, "bite").Raises.Add(new SkillLevelDefinition { CooldownTicks = 12, DamagePercent = 120 }), "'bite'"),
                (d => Skill(d, "poison_bite").Raises.Add(new SkillLevelDefinition { CooldownTicks = 50, DamagePercent = 60 }), "'poison_bite'"),
                (d => Skill(d, "drink_rage").Raises.Add(new SkillLevelDefinition { CooldownTicks = 30 }), "'drink_rage'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>
        /// Each level bakes its own mana cost (Plan 06 M4), in any relation to the others: more, less or none; a skill that
        /// names none is free.
        /// </summary>
        [Test]
        public void Build_ManaCost_OfEachLevel()
        {
            var definitions = new TestContent().Create();
            var whirlwind = Skill(definitions, "whirlwind");
            whirlwind.ManaCost = 8;
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 175, ManaCost = 12 });
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 9, CooldownTicks = 100, DamagePercent = 200, ManaCost = 5 });
            whirlwind.Raises.Add(new SkillLevelDefinition { Level = 11, CooldownTicks = 100, DamagePercent = 225 });

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var content = ref blob.Value;
            ref var baked = ref content.Skills[content.FindSkill(new ContentId("whirlwind"))];
            Assert.That((baked.AtLevel(1).ManaCost, baked.AtLevel(2).ManaCost, baked.AtLevel(3).ManaCost, baked.AtLevel(4).ManaCost), Is.EqualTo((8, 12, 5, 0)));
            Assert.That(content.Skills[content.FindSkill(new ContentId("battle_cry"))].AtLevel(1).ManaCost, Is.Zero);
        }

        /// <summary>
        /// A cost is never negative, and only a skill a character uses with its own mana has one: not a passive, a basic
        /// attack, an enemy's skill or a consumable's use skill. A raise that changes only the cost still changes nothing.
        /// </summary>
        [Test]
        public void Build_BadManaCost_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "whirlwind").ManaCost = -1, "'whirlwind'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 175, ManaCost = -1 }), "'whirlwind'"),
                (d => Skill(d, "toughness").ManaCost = 1, "'toughness'"),
                (d => Skill(d, "toughness").Raises.Add(new SkillLevelDefinition { Level = 3, ManaCost = 1, PassiveModifiers = { new StatModifier { Stat = StatType.MaxHp, Percent = 15 } } }), "'toughness'"),
                (d => Skill(d, "slash").ManaCost = 1, "'slash'"),
                (d => Skill(d, "bite").ManaCost = 1, "'bite'"),
                (d => Skill(d, "poison_bite").ManaCost = 1, "'poison_bite'"),
                (d => Skill(d, "drink_rage").ManaCost = 1, "'drink_rage'"),
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 150, ManaCost = 5 }), "'whirlwind'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>A toggle bakes its flag, its group, each level's drain, and its effect as endless (Plan 06 M4 Task 5).</summary>
        [Test]
        public void Build_Toggle_Baked()
        {
            var definitions = new ToggleContent().Create();
            Skill(definitions, ToggleContent.Guard).Raises[0].ManaDrain = 0;

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var content = ref blob.Value;
            ref var guard = ref content.Skills[content.FindSkill(new ContentId(ToggleContent.Guard))];
            Assert.That((guard.IsToggle, guard.ToggleGroupId), Is.EqualTo((true, new ContentId(ToggleContent.Group))));
            Assert.That((guard.AtLevel(1).ManaDrain, guard.AtLevel(2).ManaDrain, guard.AtLevel(3).ManaDrain), Is.EqualTo((50, 0, 50)));
            Assert.That(content.Skills[content.FindSkill(new ContentId(ToggleContent.BladeFocus))].ToggleGroupId.IsNone, Is.True);
            Assert.That(content.Effects[content.FindEffect(guard.EffectId)].FullTicks, Is.EqualTo(ActiveEffect.Endless));
            ref var cry = ref content.Skills[content.FindSkill(new ContentId("battle_cry"))];
            Assert.That((cry.IsToggle, cry.ToggleGroupId.IsNone, content.Effects[content.FindEffect(cry.EffectId)].FullTicks), Is.EqualTo((false, true, 100)));
        }

        /// <summary>
        /// A toggle is an active skill on its user with an endless buff of its own, outside the exclusive groups, and nothing a
        /// use would have; only a toggle has a group or a drain, and only its effect is endless; and it is no skill used where
        /// nobody switches it.
        /// </summary>
        [Test]
        public void Build_BadToggle_Throws()
        {
            const string toggle = "'" + ToggleContent.Guard + "'";
            const string effect = "'" + ToggleContent.GuardEffect + "'";
            const string focus = "'" + ToggleContent.BladeFocus + "'";
            var cases = new (Action<SkillDefinition, ContentDefinitions> Break, string Key)[]
            {
                ((guard, d) => guard.IsPassive = true, toggle),
                ((guard, d) => guard.Target = SkillTarget.Enemy, toggle),
                ((guard, d) => (guard.Target, guard.Range) = (SkillTarget.Group, 5f), toggle),
                ((guard, d) => (guard.HealPercent, guard.Raises[0].HealPercent, guard.Raises[1].HealPercent) = (10, 10, 10), toggle),
                ((guard, d) => (guard.ManaPercent, guard.Raises[0].ManaPercent, guard.Raises[1].ManaPercent) = (10, 10, 10), toggle),
                ((guard, d) => guard.ManaCost = 1, toggle),
                ((guard, d) => guard.Raises[1].ManaCost = 1, toggle),
                ((guard, d) => (guard.CooldownTicks, guard.Raises[0].CooldownTicks, guard.Raises[1].CooldownTicks) = (10, 10, 10), toggle),
                ((guard, d) => guard.ImpactTicks = 1, toggle),
                ((guard, d) => guard.ManaDrain = -1, toggle),
                ((guard, d) => guard.Raises[0].ManaDrain = -1, toggle),
                ((guard, d) =>
                {
                    guard.Effect = null;
                    guard.Raises.Clear();
                }, toggle),
                ((guard, d) => Effect(d, ToggleContent.GuardEffect).DurationTicks = 10, toggle),
                ((guard, d) => Effect(d, ToggleContent.GuardEffect).IsDebuff = true, toggle),
                ((guard, d) => Effect(d, ToggleContent.GuardEffect).ExclusiveGroup = "defense", toggle),
                ((guard, d) => (Effect(d, ToggleContent.GuardEffect).HitAttackPercent, Effect(d, ToggleContent.GuardEffect).HitIntervalTicks) = (40, 10), toggle),
                ((guard, d) => (Effect(d, ToggleContent.GuardEffect).HitMagicAttackPercent, Effect(d, ToggleContent.GuardEffect).HitIntervalTicks) = (40, 10), toggle),
                ((guard, d) => Skill(d, "battle_cry").Effect = ToggleContent.GuardEffect, effect),
                ((guard, d) => Skill(d, ToggleContent.BladeFocus).Effect = ToggleContent.GuardEffect, effect),
                ((guard, d) => Skill(d, "whirlwind").ToggleGroup = ToggleContent.Group, "'whirlwind'"),
                ((guard, d) => Skill(d, "whirlwind").ManaDrain = 50, "'whirlwind'"),
                ((guard, d) => Skill(d, "battle_cry").Raises[0].ManaDrain = 50, "'battle_cry'"),
                ((guard, d) => Effect(d, "battle_cry_fx").DurationTicks = 0, "'battle_cry_fx'"),
                ((guard, d) => d.Effects.Add(new EffectDefinition { Key = "unused_fx", DurationTicks = 0 }), "'unused_fx'"),
                ((guard, d) => Effect(d, "battle_cry_fx").DurationTicks = -1, "'battle_cry_fx'"),
                ((guard, d) => d.Classes[0].BasicAttackSkill = ToggleContent.BladeFocus, focus),
                ((guard, d) => d.Enemies.Find(enemy => enemy.Key == "rat_king").Skills.Add(ToggleContent.BladeFocus), focus),
                ((guard, d) => Item(d, "rage_potion").UseSkill = ToggleContent.BladeFocus, focus),
            };

            for (int i = 0; i < cases.Length; i++)
            {
                var definitions = new ToggleContent().Create();
                // Without its weapon need, so the fixed skills' cases reach the toggle's own refusal.
                Skill(definitions, ToggleContent.BladeFocus).Weapons = WeaponType.None;
                Assert.That(() => new ContentBlobBuilder().Build(definitions).Dispose(), Throws.Nothing, $"precondition of case {i}");
                cases[i].Break(Skill(definitions, ToggleContent.Guard), definitions);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(cases[i].Key), $"case {i}");
            }
        }

        /// <summary>Each level bakes its own mana restore (Plan 06 M4), and a change of it alone is a change worth a raise.</summary>
        [Test]
        public void Build_ManaRestore_OfEachLevel()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "second_wind").ManaPercent = 10;
            Skill(definitions, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 3, CooldownTicks = 300, HealPercent = 30, ManaPercent = 25 });

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var baked = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("second_wind"))];
            Assert.That((baked.AtLevel(1).ManaPercent, baked.AtLevel(2).ManaPercent, baked.RestoresMana), Is.EqualTo((10, 25, true)));
            Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("battle_cry"))].RestoresMana, Is.False);
        }

        /// <summary>
        /// A mana restore is 0…100 percent, on every level or on none, and only on an active skill for the user's own side.
        /// </summary>
        [Test]
        public void Build_BadManaRestore_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "second_wind").ManaPercent = -1, "'second_wind'"),
                (d => Skill(d, "second_wind").ManaPercent = 101, "'second_wind'"),
                (d => Skill(d, "whirlwind").ManaPercent = 10, "'whirlwind'"),
                (d => Skill(d, "toughness").ManaPercent = 10, "'toughness'"),
                (d =>
                {
                    Skill(d, "second_wind").ManaPercent = 10;
                    Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 3, CooldownTicks = 300, HealPercent = 40 });
                }, "'second_wind'"),
                (d => Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 3, CooldownTicks = 300, HealPercent = 40, ManaPercent = 10 }), "'second_wind'"),
                (d =>
                {
                    Skill(d, "second_wind").ManaPercent = 10;
                    Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 3, CooldownTicks = 300, HealPercent = 40, ManaPercent = 101 });
                }, "'second_wind'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        /// <summary>A flat restore bakes on every level, alone or beside the percent, makes the skill one that restores mana, and its change alone is worth a raise.</summary>
        [Test]
        public void Build_ManaAmount_OfEachLevel()
        {
            var definitions = new ManaTransferContent().Add(new TestContent().Create());
            (Skill(definitions, "second_wind").ManaPercent, Skill(definitions, "second_wind").ManaAmount) = (10, 5);
            foreach (var raise in Skill(definitions, ManaTransferContent.Transfer).Raises)
            {
                raise.ManaCost = ManaTransferContent.ManaCost;
            }

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var transfer = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId(ManaTransferContent.Transfer))];
            Assert.That((transfer.AtLevel(1).ManaAmount, transfer.AtLevel(2).ManaAmount, transfer.AtLevel(3).ManaAmount), Is.EqualTo((20, 30, 40)));
            Assert.That((transfer.RestoresMana, transfer.AtLevel(1).ManaPercent), Is.EqualTo((true, 0)));
            ref var wind = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("second_wind"))];
            Assert.That((wind.AtLevel(1).ManaPercent, wind.AtLevel(1).ManaAmount), Is.EqualTo((10, 5)));
        }

        /// <summary>The points are ≥ 0 and held to what the percent is held to.</summary>
        [Test]
        public void Build_BadManaAmount_Throws()
        {
            const string transfer = "'" + ManaTransferContent.Transfer + "'";
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, ManaTransferContent.Transfer).ManaAmount = -1, transfer),
                (d => Skill(d, ManaTransferContent.Transfer).Raises[1].ManaAmount = -1, transfer),
                (d => Skill(d, ManaTransferContent.Transfer).ManaAmount = 0, transfer),
                (d => Skill(d, ManaTransferContent.Transfer).Raises[0].ManaAmount = 0, transfer),
                (d => Skill(d, ManaTransferContent.Transfer).Raises[0].ManaAmount = ManaTransferContent.ManaAmount, transfer + " level 2 changes nothing"),
                (d => Skill(d, "whirlwind").ManaAmount = 10, "'whirlwind' restores"),
                (d => Skill(d, "toughness").ManaAmount = 10, "'toughness' restores"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases, () => new ManaTransferContent().Add(new TestContent().Create()));
        }

        /// <summary>Who may not get a skill and how many must need it (Plan 07 M3) are baked as they are; any other skill asks for one and skips nobody.</summary>
        [Test]
        public void Build_KnowersAndLeastInNeed_Copied()
        {
            using var blob = new ContentBlobBuilder().Build(new ManaTransferContent().Add(new TestContent().Create()));

            ref var content = ref blob.Value;
            ref var transfer = ref content.Skills[content.FindSkill(new ContentId(ManaTransferContent.Transfer))];
            ref var groupHeal = ref content.Skills[content.FindSkill(new ContentId(ManaTransferContent.GroupHeal))];
            Assert.That((transfer.SkipsItsKnowers, transfer.LeastInNeed), Is.EqualTo((true, 1)));
            Assert.That((groupHeal.SkipsItsKnowers, groupHeal.LeastInNeed), Is.EqualTo((false, 2)));
        }

        /// <summary>Only an active Ally skill skips those who know it; only an active Group skill that heals waits for more than one in need.</summary>
        [Test]
        public void Build_BadKnowersOrLeastInNeed_Throws()
        {
            const string group = "'" + ManaTransferContent.GroupHeal + "' has LeastInNeed";
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, ManaTransferContent.GroupHeal).SkipsItsKnowers = true, "'" + ManaTransferContent.GroupHeal + "' has SkipsItsKnowers"),
                (d => Skill(d, "second_wind").SkipsItsKnowers = true, "'second_wind' has SkipsItsKnowers"),
                (d => Skill(d, "whirlwind").SkipsItsKnowers = true, "'whirlwind' has SkipsItsKnowers"),
                (d => (Skill(d, "toughness").Target, Skill(d, "toughness").SkipsItsKnowers) = (SkillTarget.Ally, true), "'toughness' has SkipsItsKnowers"),
                (d => Skill(d, ManaTransferContent.GroupHeal).LeastInNeed = 0, group),
                (d => Skill(d, ManaTransferContent.GroupHeal).LeastInNeed = -1, group),
                (d => Skill(d, ManaTransferContent.AllyHeal).LeastInNeed = 2, "'" + ManaTransferContent.AllyHeal + "' has LeastInNeed"),
                (d => Skill(d, "battle_cry").LeastInNeed = 2, "'battle_cry' has LeastInNeed"),
                (d => Skill(d, "second_wind").LeastInNeed = 2, "'second_wind' has LeastInNeed"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases, () => new ManaTransferContent().Add(new TestContent().Create()));
        }

        /// <summary>
        /// A skill that raises a dead member (Plan 06 M7) has a revive percent of 1…100 on every level and a reach, does nothing
        /// else and is an ordinary active skill of a character; any other skill has no revive percent.
        /// </summary>
        [Test]
        public void Build_BadRevive_Throws()
        {
            const string key = ReviveContent.Resurrection;
            string quoted = $"'{key}'";
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, key).RevivePercent = 0, quoted),
                (d => Skill(d, key).RevivePercent = -1, quoted),
                (d => Skill(d, key).RevivePercent = 101, quoted),
                (d => Skill(d, key).Raises[1].RevivePercent = 0, quoted),
                (d => Skill(d, key).Raises[1].RevivePercent = 101, quoted),
                (d => Skill(d, key).Raises[0].RevivePercent = ReviveContent.Percent, quoted),
                (d => Skill(d, key).Range = 0f, quoted),
                (d => Skill(d, key).IsPassive = true, quoted),
                (d => Skill(d, key).IsToggle = true, quoted),
                (d => SetAllLevels(Skill(d, key), level => level.DamagePercent = 10, skill => skill.DamagePercent = 10), quoted),
                (d => SetAllLevels(Skill(d, key), level => level.HealPercent = 10, skill => skill.HealPercent = 10), quoted),
                (d => SetAllLevels(Skill(d, key), level => level.HealAmount = 10, skill => skill.HealAmount = 10), quoted),
                (d => SetAllLevels(Skill(d, key), level => level.ManaPercent = 10, skill => skill.ManaPercent = 10), quoted),
                (d => Skill(d, key).Effect = "battle_cry_fx", quoted),
                (d => Skill(d, key).ProjectileSpeed = 5f, quoted),
                (d => Skill(d, key).AreaRadius = 2f, quoted),
                (d => Skill(d, "whirlwind").RevivePercent = 30, "'whirlwind'"),
                (d => Skill(d, "second_wind").RevivePercent = 30, "'second_wind'"),
                (d => Skill(d, "toughness").RevivePercent = 30, "'toughness'"),
                (d => Skill(d, "battle_cry").Raises.Add(new SkillLevelDefinition { Level = 2, CooldownTicks = 100, RevivePercent = 30 }), "'battle_cry'"),
                (d =>
                {
                    MakePlain(Skill(d, key));
                    d.Enemies.Find(enemy => enemy.Key == "rat").Skills.Add(key);
                }, "'rat'"),
                (d =>
                {
                    MakePlain(Skill(d, key));
                    d.Enemies.Find(enemy => enemy.Key == "rat").BasicAttackSkill = key;
                }, "'rat'"),
                (d =>
                {
                    MakePlain(Skill(d, key));
                    d.Classes.Find(definition => definition.Key == "warrior").BasicAttackSkill = key;
                }, "'warrior'"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases, () => new ReviveContent().Add(new TestContent().Create()));

            void SetAllLevels(SkillDefinition skill, Action<SkillLevelDefinition> setLevel, Action<SkillDefinition> setFirst)
            {
                setFirst(skill);
                skill.Raises.ForEach(setLevel);
            }

            // Without what a skill in fixed hands may not have anyway: raises, a mana cost and a weapon type.
            void MakePlain(SkillDefinition skill)
            {
                skill.Raises.Clear();
                skill.ManaCost = 0;
                skill.Weapons = WeaponType.None;
            }
        }

        /// <summary>
        /// A skill's level 2 needs a character level at least the one every class's Learnable entry for it needs, so a skill
        /// is never raised below the level it is learned at; the error names the skill and the class. The warrior learns
        /// whirlwind from level 5, the cleric second_wind from 1 and the warrior from 3.
        /// </summary>
        [Test]
        public void Build_RaiseNeedsLevelBelowLearning_Throws()
        {
            var below = new TestContent().Create();
            Skill(below, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 4, CooldownTicks = 100, DamagePercent = 175 });
            Assert.That(() => new ContentBlobBuilder().Build(below), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'whirlwind'").And.Message.Contains("'warrior'"));

            var belowOneClass = new TestContent().Create();
            Skill(belowOneClass, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 2, CooldownTicks = 300, HealPercent = 40 });
            Assert.That(() => new ContentBlobBuilder().Build(belowOneClass), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'second_wind'").And.Message.Contains("'warrior'"));

            var equal = new TestContent().Create();
            Skill(equal, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 5, CooldownTicks = 100, DamagePercent = 175 });
            Skill(equal, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 3, CooldownTicks = 300, HealPercent = 40 });
            using var blob = new ContentBlobBuilder().Build(equal);
            Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("whirlwind"))].MaxLevel, Is.EqualTo(2), "the learning level itself");
        }

        /// <summary>
        /// Each raise changes at least one value its tooltip shows against the level before it (a damage percent, the heal, the
        /// effect's strength, the cooldown, a passive modifier), so nobody pays for nothing.
        /// </summary>
        [Test]
        public void Build_RaiseChangesNothing_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "whirlwind").Raises.Add(new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 150 }), "'whirlwind'"),
                (d => Skill(d, "whirlwind").Raises.AddRange(new[]
                {
                    new SkillLevelDefinition { Level = 7, CooldownTicks = 100, DamagePercent = 175 },
                    new SkillLevelDefinition { Level = 9, CooldownTicks = 100, DamagePercent = 175 },
                }), "'whirlwind'"),
                (d => Skill(d, "battle_cry").Raises.Add(new SkillLevelDefinition { Level = 4, CooldownTicks = 150 }), "'battle_cry'"),
                (d => Skill(d, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 4, CooldownTicks = 300, HealPercent = 30 }), "'second_wind'"),
                (d => Skill(d, "toughness").Raises.Add(new SkillLevelDefinition { Level = 3, PassiveModifiers = { new StatModifier { Stat = StatType.MaxHp, Percent = 10 } } }), "'toughness'"),
            };

            for (int i = 0; i < cases.Length; i++)
            {
                var definitions = new TestContent().Create();
                cases[i].Break(definitions);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(cases[i].Key).And.Message.Contains("changes nothing"), $"case {i}");
            }

            var flatOnly = new TestContent().Create();
            Skill(flatOnly, "toughness").Raises.Add(new SkillLevelDefinition { Level = 3, PassiveModifiers = { new StatModifier { Stat = StatType.MaxHp, Percent = 10, Flat = 5 } } });
            Assert.That(() => new ContentBlobBuilder().Build(flatOnly), Throws.Nothing, "a modifier's flat part is a change");
        }

        /// <summary>
        /// A set (Plan 06 M2 Task 5) bakes its key, its items in content order, its body armor's type and its steps with their
        /// modifiers tagged with the set only; its items name it, every other item none.
        /// </summary>
        [Test]
        public void Build_Set_Baked()
        {
            var definitions = new TestContent().Create();
            var set = AddSet(definitions, "robe_set", "cloth_hood", "cloth_armor");
            set.Steps[0].Modifiers[0] = new StatModifier { Stat = StatType.Defense, Flat = 2, SourceItemId = new ContentId("cloth_hood"), SourceSkillId = new ContentId("slash"), SourceEffectId = new ContentId("rage") };

            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            var id = new ContentId("robe_set");
            int index = content.FindSet(id);
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            ref var baked = ref content.Sets[index];
            Assert.That((baked.Id, baked.Key.ToString()), Is.EqualTo((id, "robe_set")));
            Assert.That((baked.ItemIds.Length, baked.ItemIds[0], baked.ItemIds[1]), Is.EqualTo((2, new ContentId("cloth_hood"), new ContentId("cloth_armor"))));
            Assert.That(baked.Armor, Is.EqualTo(ArmorType.Robe), "its armor's");
            Assert.That(baked.Steps.Length, Is.EqualTo(1));
            Assert.That((baked.Steps[0].Pieces, baked.Steps[0].Modifiers.Length), Is.EqualTo((2, 1)));
            var modifier = baked.Steps[0].Modifiers[0];
            Assert.That((modifier.Stat, modifier.Flat, modifier.SourceSetId), Is.EqualTo((StatType.Defense, 2, id)));
            Assert.That(modifier.SourceItemId.IsNone && modifier.SourceSkillId.IsNone && modifier.SourceEffectId.IsNone, Is.True, "tagged with the set only");
            Assert.That(content.FindSet(new ContentId("no_such_set")), Is.EqualTo(-1));

            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                bool isPiece = item.Id == new ContentId("cloth_hood") || item.Id == new ContentId("cloth_armor");
                Assert.That(item.SetIds.ToArray(), Is.EqualTo(isPiece ? new[] { id } : Array.Empty<ContentId>()), item.Key.ToString());
            }
        }

        /// <summary>An item in several sets names them by their body armors' types, robe, light, heavy, whatever order the content lists them in.</summary>
        [Test]
        public void Build_ItemInSeveralSets_NamesThemByArmorType()
        {
            var definitions = WithSharedGloves();
            AddSet(definitions, "heavy_set", "iron_helmet", "plate", "gloves");
            AddSet(definitions, "robe_set", "cloth_hood", "cloth_armor", "gloves");
            AddSet(definitions, "light_set", "leather_cap", "jerkin", "gloves");

            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;

            Assert.That(content.Items[content.FindItem(new ContentId("gloves"))].SetIds.ToArray(), Is.EqualTo(new[] { new ContentId("robe_set"), new ContentId("light_set"), new ContentId("heavy_set") }));
            Assert.That(content.Items[content.FindItem(new ContentId("plate"))].SetIds.ToArray(), Is.EqualTo(new[] { new ContentId("heavy_set") }));
        }

        /// <summary>Sets that share an item each have a body armor, of different types, which break the ties between them; an armor itself is never shared.</summary>
        [Test]
        public void Build_SharedItem_WithoutArmorsOfDifferentTypes_Throws()
        {
            var cases = new (string[] First, string[] Second, string Item)[]
            {
                (new[] { "cloth_hood", "cloth_armor", "gloves" }, new[] { "leather_cap", "gloves" }, "gloves"),
                (new[] { "leather_cap", "gloves" }, new[] { "cloth_hood", "cloth_armor", "gloves" }, "gloves"),
                (new[] { "iron_helmet", "plate", "gloves" }, new[] { "other_plate", "gloves" }, "gloves"),
                (new[] { "cloth_hood", "cloth_armor" }, new[] { "leather_cap", "cloth_armor" }, "cloth_armor"),
            };

            foreach (var (first, second, item) in cases)
            {
                var definitions = WithSharedGloves();
                AddSet(definitions, "first_set", first);
                AddSet(definitions, "second_set", second);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>()
                    .With.Message.Contains("'second_set'").And.Message.Contains("'first_set'").And.Message.Contains($"'{item}'"), string.Join(", ", second));
            }
        }

        /// <summary>Sets that share an item have the same first step, pieces and modifiers, so that the shared pieces give the same whichever set counts them.</summary>
        [Test]
        public void Build_SharedItem_FirstStepsDiffer_Throws()
        {
            var changes = new (string Name, Action<SetStepDefinition> Apply)[]
            {
                ("pieces", step => step.Pieces = 2),
                ("stat", step => step.Modifiers[0] = new StatModifier { Stat = StatType.MaxHp, Flat = 1 }),
                ("flat", step => step.Modifiers[0] = new StatModifier { Stat = StatType.Defense, Flat = 2 }),
                ("percent", step => step.Modifiers[0] = new StatModifier { Stat = StatType.Defense, Flat = 1, Percent = 1 }),
                ("one more", step => step.Modifiers.Add(new StatModifier { Stat = StatType.MaxHp, Flat = 1 })),
            };

            foreach (var (name, apply) in changes)
            {
                var definitions = WithSharedGloves();
                AddSet(definitions, "robe_set", "cloth_hood", "cloth_armor", "gloves");
                apply(AddSet(definitions, "light_set", "leather_cap", "jerkin", "gloves").Steps[0]);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>()
                    .With.Message.Contains("'robe_set'").And.Message.Contains("'light_set'").And.Message.Contains("first step"), name);
            }
        }

        /// <summary>
        /// Two sets that share an item may not both reach a step after the first, whose bonuses differ: each such step needs all its
        /// set's pieces, a body armor of its own among them. A set that shares no item may have any.
        /// </summary>
        [TestCase("robe_set")]
        [TestCase("light_set")]
        public void Build_SharedItem_LaterStepForAPartOfTheSet_Throws(string stepped)
        {
            var definitions = WithSharedGloves();
            AddSet(definitions, "robe_set", "cloth_hood", "cloth_armor", "gloves").Steps[0].Pieces = 1;
            AddSet(definitions, "light_set", "leather_cap", "jerkin", "gloves").Steps[0].Pieces = 1;
            var later = new SetStepDefinition { Pieces = 2, Modifiers = { new StatModifier { Stat = StatType.MaxHp, Flat = 5 } } };
            definitions.Sets.Find(set => set.Key == stepped).Steps.Add(later);
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Message.Contains($"'{stepped}'").And.Message.Contains("'gloves'").And.Message.Contains("step of 2"));

            later.Pieces = 3;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.Nothing, "all its pieces");

            later.Pieces = 2;
            definitions.Sets.RemoveAll(set => set.Key != stepped);
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.Nothing, "shares no item");
        }

        /// <summary>A step needs at least a piece, and steps come in ascending order (no two for one count).</summary>
        [Test]
        public void Build_SetStepPiecesNotAscending_Throws()
        {
            var zero = new TestContent().Create();
            AddSet(zero, "robe_set", "cloth_hood", "cloth_armor").Steps[0].Pieces = 0;
            AssertSetThrows(zero, "robe_set");

            foreach (var pieces in new[] { 1, 2 })
            {
                var descending = new TestContent().Create();
                var set = AddSet(descending, "robe_set", "cloth_hood", "cloth_armor");
                set.Steps.Add(new SetStepDefinition { Pieces = pieces, Modifiers = { new StatModifier { Stat = StatType.MaxHp, Flat = 5 } } });
                AssertSetThrows(descending, "robe_set");
            }
        }

        /// <summary>A step can't need more pieces than the set has.</summary>
        [Test]
        public void Build_SetStepUnreachable_Throws()
        {
            var definitions = new TestContent().Create();
            AddSet(definitions, "robe_set", "cloth_hood", "cloth_armor").Steps[0].Pieces = 3;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'robe_set'").And.Message.Contains("1 to 2 pieces"));
        }

        /// <summary>A set has one piece for a slot at most, so that all of it can be worn at once.</summary>
        [Test]
        public void Build_SetWithTwoPiecesForASlot_Throws()
        {
            var definitions = new TestContent().Create();
            AddSet(definitions, "head_set", "cloth_hood", "leather_cap", "cloth_armor");

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'head_set'").And.Message.Contains("'leather_cap'").And.Message.Contains("slot"));
        }

        /// <summary>Set bonuses exist only on armor pieces (Yura, 2026-12-21): a weapon, a shield, a cloak or a ring in a set is refused.</summary>
        [Test]
        public void Build_SetWithNonArmorPiece_Throws()
        {
            foreach (var key in new[] { "rusty_sword", "wooden_shield", "cloth_cloak", "copper_ring", "rat_tail" })
            {
                var definitions = new TestContent().Create();
                AddSet(definitions, "odd_set", "cloth_hood", key);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'odd_set'").And.Message.Contains($"'{key}'"), key);
            }
        }

        /// <summary>
        /// A set needs two items or more, each once and known, and steps, each with a modifier (a step that gives nothing is a
        /// typo); a set key is unique like any content key.
        /// </summary>
        [Test]
        public void Build_SetWithoutStepsOrRepeatedItem_Throws()
        {
            var oneItem = new TestContent().Create();
            AddSet(oneItem, "robe_set", "cloth_hood").Steps[0].Pieces = 1;
            AssertSetThrows(oneItem, "robe_set");

            var twice = new TestContent().Create();
            AddSet(twice, "robe_set", "cloth_hood", "cloth_hood");
            Assert.That(() => new ContentBlobBuilder().Build(twice), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'robe_set'").And.Message.Contains("twice"));

            var noSteps = new TestContent().Create();
            AddSet(noSteps, "robe_set", "cloth_hood", "cloth_armor").Steps.Clear();
            AssertSetThrows(noSteps, "robe_set");

            var emptyStep = new TestContent().Create();
            AddSet(emptyStep, "robe_set", "cloth_hood", "cloth_armor").Steps[0].Modifiers.Clear();
            AssertSetThrows(emptyStep, "robe_set");

            var unknown = new TestContent().Create();
            AddSet(unknown, "robe_set", "cloth_hood", "no_such_item");
            Assert.That(() => new ContentBlobBuilder().Build(unknown), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("'robe_set'"));

            var duplicate = new TestContent().Create();
            AddSet(duplicate, "robe_set", "cloth_hood", "cloth_armor");
            AddSet(duplicate, "robe_set", "leather_cap", "iron_helmet");
            Assert.That(() => new ContentBlobBuilder().Build(duplicate), Throws.ArgumentException.With.Message.Contains("'robe_set'"));
        }

        /// <summary>The test content with gloves for any armor, a light body armor and two heavy ones.</summary>
        private ContentDefinitions WithSharedGloves()
        {
            var definitions = new TestContent().Create();
            foreach (var (key, equipment, armor) in new[]
            {
                ("gloves", EquipmentType.Gloves, ArmorType.None), ("jerkin", EquipmentType.Armor, ArmorType.Light),
                ("plate", EquipmentType.Armor, ArmorType.Heavy), ("other_plate", EquipmentType.Armor, ArmorType.Heavy),
            })
            {
                definitions.Items.Add(new ItemDefinition { Key = key, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = equipment, Armor = armor, Price = 100 });
            }

            return definitions;
        }

        /// <summary>A set of the items with one step: as many pieces as items, Defense +1.</summary>
        private SetDefinition AddSet(ContentDefinitions definitions, string key, params string[] items)
        {
            var set = new SetDefinition { Key = key, Items = new List<string>(items) };
            set.Steps.Add(new SetStepDefinition { Pieces = items.Length, Modifiers = { new StatModifier { Stat = StatType.Defense, Flat = 1 } } });
            definitions.Sets.Add(set);
            return set;
        }

        private void AssertSetThrows(ContentDefinitions definitions, string key)
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'"), key);
        }

        private EffectDefinition Effect(ContentDefinitions definitions, string key)
        {
            return definitions.Effects.Find(effect => effect.Key == key);
        }

        private void AssertSkillThrows(ContentDefinitions definitions, string key)
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'"), key);
        }

        private ItemDefinition Item(ContentDefinitions definitions, string key)
        {
            return definitions.Items.Find(item => item.Key == key);
        }

        private void AssertItemThrows(ContentDefinitions definitions, string key)
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'"), key);
        }

        private void AssertRefusedWith(ContentDefinitions definitions, string key, string field)
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains($"'{key}'").And.Message.Contains(field), key);
        }

        /// <summary>Everything but a shield that has modifiers: what it is, the key a refusal names and the list itself.</summary>
        private List<(string Place, string Key, List<StatModifier> Modifiers)> ModifierPlaces(out ContentDefinitions definitions)
        {
            definitions = new TestContent().Create();
            var set = AddSet(definitions, "robe_set", "cloth_hood", "cloth_armor");
            return new List<(string, string, List<StatModifier>)>
            {
                ("an armor", "leather_cap", Item(definitions, "leather_cap").Modifiers),
                ("a weapon", "rusty_sword", Item(definitions, "rusty_sword").Modifiers),
                ("an enhancement", "iron_helmet", Item(definitions, "iron_helmet").EnhancementModifiers),
                ("an effect", "battle_cry_fx", Effect(definitions, "battle_cry_fx").Modifiers),
                ("a set", "robe_set", set.Steps[0].Modifiers),
                ("a passive", "toughness", Skill(definitions, "toughness").PassiveModifiers),
            };
        }

        private void AssertModifierRefusedEverywhere(StatModifier modifier)
        {
            foreach (var (_, key, modifiers) in ModifierPlaces(out var definitions))
            {
                modifiers.Add(modifier);
                AssertRefusedWith(definitions, key, modifier.Stat.ToString());
                modifiers.Remove(modifier);
            }

            Assert.That(() => new ContentBlobBuilder().Build(CleanPlaces()).Dispose(), Throws.Nothing, "precondition: without it all is built");

            ContentDefinitions CleanPlaces()
            {
                ModifierPlaces(out var clean);
                return clean;
            }
        }

        /// <summary>The test's shield, of a rank that can be enhanced: each level adds 3 to its block defense.</summary>
        private ContentDefinitions EnhanceableShield()
        {
            var definitions = new TestContent().Create();
            var shield = Item(definitions, "wooden_shield");
            (shield.Rank, shield.MaxEnhancementLevel) = (1, 5);
            shield.EnhancementModifiers.Add(new StatModifier { Stat = StatType.BlockDefense, Flat = 3 });
            return definitions;
        }

        private ContentDefinitions Charging()
        {
            return new ChargeContent().Add(new StunContent().Add(new TestContent().Create()));
        }

        private ContentDefinitions Areas()
        {
            return new AreaContent().Add(new TestContent().Create());
        }

        /// <summary>The skill, made one that hits every enemy around its user.</summary>
        private SkillDefinition Around(ContentDefinitions definitions, string key)
        {
            var skill = Skill(definitions, key);
            skill.Target = SkillTarget.EnemiesAround;
            return skill;
        }

        /// <summary>The skill, made one that hits every enemy in a cone of 90 degrees.</summary>
        private SkillDefinition Cone(ContentDefinitions definitions, string key)
        {
            var skill = Skill(definitions, key);
            (skill.Target, skill.ConeAngle) = (SkillTarget.EnemiesInCone, 90);
            return skill;
        }

        private void AssertEachThrows<TException>((Action<ContentDefinitions> Break, string Key)[] cases, Func<ContentDefinitions>? create = null) where TException : Exception
        {
            for (int i = 0; i < cases.Length; i++)
            {
                var definitions = create != null ? create() : new TestContent().Create();
                cases[i].Break(definitions);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<TException>().With.Message.Contains(cases[i].Key), $"case {i}");
            }
        }

        private string[] KeysOf(ref BlobArray<AppearanceOptionBlob> options)
        {
            var keys = new string[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                keys[i] = options[i].Key.ToString();
            }

            return keys;
        }

        private BlobAssetReference<ContentBlob> BuildShipped()
        {
            return new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(new ShippedContent().LoadCatalog().Assets));
        }

        private Temperament TemperamentOf(ref ContentBlob content, string enemy)
        {
            return content.Enemies[content.FindEnemy(new ContentId(enemy))].Temperament;
        }

        private ContentId ClanOf(ref ContentBlob content, string enemy)
        {
            return content.Enemies[content.FindEnemy(new ContentId(enemy))].ClanId;
        }

        private EnemyDefinition Rat(ContentDefinitions definitions)
        {
            return definitions.Enemies.Find(enemy => enemy.Key == "rat");
        }

        private ClassDefinition Warrior(ContentDefinitions definitions)
        {
            return definitions.Classes.Find(characterClass => characterClass.Key == "warrior");
        }

        /// <summary>The test content with a passive that gives Whirlwind, whose hits may repeat, more hits and area.</summary>
        private ContentDefinitions Upgraded(int hits, float area)
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "whirlwind").HitIntervalTicks = 3;
            definitions.Skills.Add(new SkillDefinition { Key = "upgrade", IsPassive = true, UpgradedSkill = "whirlwind", ExtraHits = hits, ExtraAreaRadius = area });
            return definitions;
        }

        /// <summary>A raise that is good but for the upgrade: it changes a modifier.</summary>
        private void RaiseUpgrade(ContentDefinitions definitions)
        {
            var upgrade = Skill(definitions, "upgrade");
            upgrade.PassiveModifiers.Add(new StatModifier { Stat = StatType.MaxHp, Flat = 1 });
            upgrade.Raises.Add(new SkillLevelDefinition { PassiveModifiers = { new StatModifier { Stat = StatType.MaxHp, Flat = 2 } } });
        }

        /// <summary>The skill, made to land two hits.</summary>
        private SkillDefinition Twice(ContentDefinitions definitions, string key)
        {
            var skill = Skill(definitions, key);
            (skill.HitCount, skill.HitIntervalTicks) = (2, 3);
            return skill;
        }

        private (int Count, int IntervalTicks) HitsOf(ref ContentBlob content, string key)
        {
            ref var skill = ref content.Skills[content.FindSkill(new ContentId(key))];
            return (skill.HitCount, skill.HitIntervalTicks);
        }

        private SkillDefinition Skill(ContentDefinitions definitions, string key)
        {
            return definitions.Skills.Find(skill => skill.Key == key);
        }

        private LocationDefinition Location(ContentDefinitions definitions, string key)
        {
            return definitions.Locations.Find(location => location.Key == key);
        }
    }
}
