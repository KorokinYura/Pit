using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using VContainer;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.Presentation
{
    public sealed class ContentAssetIndexTests
    {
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
        public void Index_FindsEveryShippedAssetByItsContentId()
        {
            var catalog = new ShippedContent().LoadCatalog();
            var index = new ContentAssetIndex(catalog);

            int classes = 0, enemies = 0, items = 0, skills = 0, locations = 0;
            foreach (var asset in catalog.Assets)
            {
                var id = new ContentId(asset.name);
                switch (asset)
                {
                    case ClassAsset classAsset:
                        Assert.That(index.TryGetClass(id, out var foundClass), Is.True, asset.name);
                        Assert.That(foundClass, Is.SameAs(classAsset));
                        classes++;
                        break;
                    case EnemyAsset enemy:
                        Assert.That(index.TryGetEnemy(id, out var foundEnemy), Is.True, asset.name);
                        Assert.That(foundEnemy, Is.SameAs(enemy));
                        enemies++;
                        break;
                    case ItemAsset item:
                        Assert.That(index.TryGetItem(id, out var foundItem), Is.True, asset.name);
                        Assert.That(foundItem, Is.SameAs(item));
                        items++;
                        break;
                    case SkillAsset skill:
                        Assert.That(index.TryGetSkill(id, out var foundSkill), Is.True, asset.name);
                        Assert.That(foundSkill, Is.SameAs(skill));
                        skills++;
                        break;
                    case LocationAsset location:
                        Assert.That(index.TryGetLocation(id, out var foundLocation), Is.True, asset.name);
                        Assert.That(foundLocation, Is.SameAs(location));
                        locations++;
                        break;
                }
            }

            Assert.That(classes, Is.GreaterThan(0), "a class was looked up");
            Assert.That(enemies, Is.GreaterThan(0), "an enemy was looked up");
            Assert.That(items, Is.GreaterThan(0), "an item was looked up");
            Assert.That(skills, Is.GreaterThan(0), "a skill was looked up");
            Assert.That(locations, Is.GreaterThan(0), "a location was looked up");
        }

        [Test]
        public void EnemyIds_InTheCatalogsOrder()
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(Create<EnemyAsset>("wolf"));
            catalog.Assets.Add(Create<ItemAsset>("sword"));
            catalog.Assets.Add(Create<EnemyAsset>("bat"));

            Assert.That(new ContentAssetIndex(catalog).EnemyIds, Is.EqualTo(new[] { new ContentId("wolf"), new ContentId("bat") }));
        }

        [Test]
        public void Index_DuplicateNameInOneKind_ThrowsNamingIt()
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(Create<ItemAsset>("sword"));
            catalog.Assets.Add(Create<ItemAsset>("sword"));

            var error = Assert.Throws<ArgumentException>(() => new ContentAssetIndex(catalog));
            Assert.That(error.Message, Does.Contain("'sword'"));
        }

        [Test]
        public void Index_SecondAppearanceAsset_ThrowsNamingIt()
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(Create<AppearanceAsset>("appearance"));
            catalog.Assets.Add(Create<AppearanceAsset>("another_appearance"));

            var error = Assert.Throws<ArgumentException>(() => new ContentAssetIndex(catalog));
            Assert.That(error.Message, Does.Contain("'another_appearance'"));
        }

        [TestCase("hairstyle")]
        [TestCase("both bodies' hairstyle")]
        [TestCase("beard")]
        [TestCase("skin tone")]
        public void Index_AppearanceKeyListedTwice_ThrowsNamingIt(string kind)
        {
            var appearance = Create<AppearanceAsset>("appearance");
            switch (kind)
            {
                case "hairstyle":
                    appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "twice" });
                    appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "twice" });
                    break;
                case "both bodies' hairstyle":
                    appearance.MaleHairstyles.Add(new AppearanceOption { Key = "twice" });
                    appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "twice" });
                    kind = "hairstyle";
                    break;
                case "beard":
                    appearance.Beards.Add(new AppearanceOption { Key = "twice" });
                    appearance.Beards.Add(new AppearanceOption { Key = "twice" });
                    break;
                default:
                    appearance.SkinTones.Add(new SkinTone { Key = "twice" });
                    appearance.SkinTones.Add(new SkinTone { Key = "twice" });
                    break;
            }

            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(appearance);

            var error = Assert.Throws<ArgumentException>(() => new ContentAssetIndex(catalog));
            Assert.That(error.Message, Does.Contain($"{kind} 'twice'"));
        }

        [Test]
        public void Index_AppearanceOptions_FoundByKey()
        {
            var appearance = Create<AppearanceAsset>("appearance");
            var hair = new AppearanceOption { Key = "hair_short" };
            var beard = new AppearanceOption { Key = "beard_full" };
            var skin = new SkinTone { Key = "skin_dark" };
            appearance.MaleHairstyles.Add(hair);
            appearance.Beards.Add(beard);
            appearance.SkinTones.Add(skin);
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(appearance);

            var index = new ContentAssetIndex(catalog);

            Assert.That(index.Appearance, Is.SameAs(appearance));
            Assert.That(index.TryGetHairstyle(new ContentId("hair_short"), out var foundHair) && foundHair == hair, Is.True);
            Assert.That(index.TryGetBeard(new ContentId("beard_full"), out var foundBeard) && foundBeard == beard, Is.True);
            Assert.That(index.TryGetSkinTone(new ContentId("skin_dark"), out var foundSkin) && foundSkin == skin, Is.True);
            // Each kind has its own lookup.
            Assert.That(index.TryGetBeard(new ContentId("hair_short"), out _), Is.False);
        }

        /// <summary>Decision 59: both bodies' hairstyles are found by their ids in one lookup, with their names.</summary>
        [Test]
        public void Index_BothListsIndexed()
        {
            var appearance = Create<AppearanceAsset>("appearance");
            var shaved = new AppearanceOption { Key = "hair_shaved", DisplayName = "Shaved" };
            var bob = new AppearanceOption { Key = "hair_bob", DisplayName = "Bob" };
            appearance.MaleHairstyles.Add(shaved);
            appearance.FemaleHairstyles.Add(bob);
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(appearance);

            var index = new ContentAssetIndex(catalog);

            Assert.That(index.TryGetHairstyle(new ContentId("hair_shaved"), out var men) && men == shaved, Is.True, "a men's hairstyle");
            Assert.That(index.TryGetHairstyle(new ContentId("hair_bob"), out var women) && women == bob, Is.True, "a women's hairstyle");
            Assert.That(index.HairstyleName(new ContentId("hair_shaved")), Is.EqualTo("Shaved"));
            Assert.That(index.HairstyleName(new ContentId("hair_bob")), Is.EqualTo("Bob"));
        }

        /// <summary>Decision 51: an option's DisplayName; without one its key (an unknown id: the id), one warning per option.</summary>
        [Test]
        public void OptionNames_FallBackToKey_OneWarning()
        {
            var appearance = Create<AppearanceAsset>("appearance");
            appearance.MaleHairstyles.Add(new AppearanceOption { Key = "hair_short", DisplayName = "Short" });
            appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "hair_bare" });
            appearance.Beards.Add(new AppearanceOption { Key = "beard_full", DisplayName = "Full beard" });
            appearance.Beards.Add(new AppearanceOption { Key = "beard_bare", DisplayName = " " });
            appearance.SkinTones.Add(new SkinTone { Key = "skin_dark", DisplayName = "Dark" });
            appearance.SkinTones.Add(new SkinTone { Key = "skin_bare" });
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(appearance);
            var index = new ContentAssetIndex(catalog);
            var unknown = new ContentId("no_such_option");

            Assert.That(index.HairstyleName(new ContentId("hair_short")), Is.EqualTo("Short"));
            Assert.That(index.BeardName(new ContentId("beard_full")), Is.EqualTo("Full beard"));
            Assert.That(index.SkinToneName(new ContentId("skin_dark")), Is.EqualTo("Dark"));
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("hairstyle 'hair_bare'"));
            LogAssert.Expect(LogType.Warning, new Regex("beard 'beard_bare'"));
            LogAssert.Expect(LogType.Warning, new Regex("skin tone 'skin_bare'"));
            LogAssert.Expect(LogType.Warning, new Regex(unknown.Value.ToString()));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(index.HairstyleName(new ContentId("hair_bare")), Is.EqualTo("hair_bare"));
                Assert.That(index.BeardName(new ContentId("beard_bare")), Is.EqualTo("beard_bare"));
                Assert.That(index.SkinToneName(new ContentId("skin_bare")), Is.EqualTo("skin_bare"));
                Assert.That(index.HairstyleName(unknown), Is.EqualTo(unknown.ToString()), "no option, so no key to show");
            }

            LogAssert.NoUnexpectedReceived();
            var bare = new ContentId("hair_bare");
            var named = new ContentId("hair_short");
            Assert.That(() => { index.HairstyleName(bare); }, Is.Not.AllocatingGCMemory(), "the editor reads names when it draws");
            Assert.That(() => { index.HairstyleName(named); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// Decision 49: the usable names, trimmed, in the asset's order; a blank one or one longer than a
        /// FixedString64Bytes holds is skipped, with one warning naming the asset.
        /// </summary>
        [Test]
        public void NameLists_BlankOrTooLongSkipped_OneWarning()
        {
            var appearance = Create<AppearanceAsset>("appearance");
            string tooLong = new string('ж', 31);
            string longest = new string('ж', 30) + "a";
            appearance.MaleNames.AddRange(new[] { " Aldric ", "", "   ", tooLong, "Bran" });
            appearance.FemaleNames.AddRange(new[] { longest, null!, "Wynn" });
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(appearance);

            LogAssert.Expect(LogType.Warning, new Regex("'appearance'"));
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.MaleNames, Is.EqualTo(new[] { "Aldric", "Bran" }));
            Assert.That(index.FemaleNames, Is.EqualTo(new[] { longest, "Wynn" }), "61 bytes fit");
            LogAssert.NoUnexpectedReceived();
            Assert.That(new ContentAssetIndex(Create<ContentCatalog>("empty")).MaleNames, Is.Empty, "no appearance asset: no names");
        }

        [Test]
        public void Index_EmptyEntry_ThrowsNamingItsIndex()
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(Create<ItemAsset>("sword"));
            catalog.Assets.Add(null!);

            var error = Assert.Throws<ArgumentException>(() => new ContentAssetIndex(catalog));
            Assert.That(error.Message, Does.Contain("entry 1"));
        }

        [Test]
        public void Index_UnknownId_False()
        {
            var index = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            var unknown = new ContentId("no_such_asset");
            // A known key of another kind is unknown too: each kind has its own lookup.
            var warrior = new ContentId("warrior");

            Assert.That(index.TryGetClass(unknown, out _), Is.False);
            Assert.That(index.TryGetEnemy(unknown, out _), Is.False);
            Assert.That(index.TryGetItem(unknown, out _), Is.False);
            Assert.That(index.TryGetSkill(unknown, out _), Is.False);
            Assert.That(index.TryGetLocation(unknown, out _), Is.False);
            Assert.That(index.TryGetEnemy(warrior, out _), Is.False);
        }

        [Test]
        public void ContentAssetIndex_ItemIcon_ById()
        {
            using var rig = new PresentationRig();
            var sword = Create<ItemAsset>("sword");
            sword.Icon = rig.CreateSprite(Color.white, Vector2.one);
            sword.Description = "Cuts.";
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(sword);
            catalog.Assets.Add(Create<ItemAsset>("plain"));
            // The skill of the same key doesn't answer for the item.
            catalog.Assets.Add(Create<SkillAsset>("sword"));

            var index = new ContentAssetIndex(catalog);

            Assert.That(index.ItemIcon(new ContentId("sword")), Is.SameAs(sword.Icon));
            Assert.That(index.ItemDescription(new ContentId("sword")), Is.EqualTo("Cuts."));
            Assert.That(index.ItemIcon(new ContentId("plain")), Is.Null, "no icon");
            Assert.That(index.ItemDescription(new ContentId("plain")), Is.Empty);
            Assert.That(index.ItemIcon(new ContentId("no_such_item")), Is.Null, "no item");
            Assert.That(index.ItemDescription(new ContentId("no_such_item")), Is.Empty);
        }

        [Test]
        public void ContentAssetIndex_SkillIcon_ById()
        {
            using var rig = new PresentationRig();
            var slash = Create<SkillAsset>("slash");
            slash.Icon = rig.CreateSprite(Color.white, Vector2.one);
            slash.Description = "Strikes.";
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(slash);
            catalog.Assets.Add(Create<SkillAsset>("plain"));
            catalog.Assets.Add(Create<ItemAsset>("slash"));

            var index = new ContentAssetIndex(catalog);

            Assert.That(index.SkillIcon(new ContentId("slash")), Is.SameAs(slash.Icon));
            Assert.That(index.SkillDescription(new ContentId("slash")), Is.EqualTo("Strikes."));
            Assert.That(index.SkillIcon(new ContentId("plain")), Is.Null, "no icon");
            Assert.That(index.SkillDescription(new ContentId("plain")), Is.Empty);
            Assert.That(index.SkillIcon(new ContentId("no_such_skill")), Is.Null, "no skill");
            Assert.That(index.SkillDescription(new ContentId("no_such_skill")), Is.Empty);
        }

        /// <summary>The upgrade's words, by the upgrade's id; a blank one names nothing. Every read of a character's skills asks.</summary>
        [Test]
        public void ContentAssetIndex_UpgradedName_ByUpgrade_AllocatesNothing()
        {
            var upgrade = Create<SkillAsset>("second_spin");
            upgrade.UpgradedName = "Double spin";
            var blank = Create<SkillAsset>("blank");
            blank.UpgradedName = " ";
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { upgrade, blank, Create<SkillAsset>("slash") });
            var index = new ContentAssetIndex(catalog);
            var id = new ContentId("second_spin");

            Assert.That(index.UpgradedName(id), Is.EqualTo("Double spin"));
            Assert.That(index.UpgradedName(new ContentId("blank")), Is.Empty);
            Assert.That(index.UpgradedName(new ContentId("slash")), Is.Empty, "no upgrade");
            Assert.That(index.UpgradedName(new ContentId("no_such_skill")), Is.Empty);
            Assert.That(() => { index.UpgradedName(id); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void MissingDisplayName_FallsBackToKey_WarnsOnce()
        {
            var sword = Create<ItemAsset>("sword");
            sword.DisplayName = "Sharp sword";
            var slash = Create<SkillAsset>("slash");
            slash.DisplayName = "Slash";
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { sword, slash, Create<ItemAsset>("nameless_item"), Create<SkillAsset>("nameless_skill") });
            var index = new ContentAssetIndex(catalog);
            var unknown = new ContentId("no_such_asset");

            Assert.That(index.ItemName(new ContentId("sword")), Is.EqualTo("Sharp sword"));
            Assert.That(index.SkillName(new ContentId("slash")), Is.EqualTo("Slash"));
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("item 'nameless_item'"));
            LogAssert.Expect(LogType.Warning, new Regex("skill 'nameless_skill'"));
            LogAssert.Expect(LogType.Warning, new Regex(unknown.Value.ToString()));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(index.ItemName(new ContentId("nameless_item")), Is.EqualTo("nameless_item"));
                Assert.That(index.SkillName(new ContentId("nameless_skill")), Is.EqualTo("nameless_skill"));
                Assert.That(index.ItemName(unknown), Is.EqualTo(unknown.ToString()), "no asset, so no key to show");
            }

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void MotionAndHolderTint_ById_StrikeAndWhiteForUnknown()
        {
            var shot = Create<SkillAsset>("shot");
            shot.Motion = SwingMotion.PowerShot;
            var frost = Create<EffectAsset>("frost");
            frost.HolderTint = Color.cyan;
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(shot);
            catalog.Assets.Add(Create<SkillAsset>("blow"));
            catalog.Assets.Add(frost);
            catalog.Assets.Add(Create<EffectAsset>("rage"));
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.Motion(new ContentId("shot")), Is.EqualTo(SwingMotion.PowerShot));
            Assert.That(index.Motion(new ContentId("blow")), Is.EqualTo(SwingMotion.Strike), "the default");
            Assert.That(index.Motion(new ContentId("no_such_skill")), Is.EqualTo(SwingMotion.Strike));
            Assert.That(index.HolderTint(new ContentId("frost")), Is.EqualTo(Color.cyan));
            Assert.That(index.HolderTint(new ContentId("rage")), Is.EqualTo(Color.white), "the default");
            Assert.That(index.HolderTint(new ContentId("no_such_effect")), Is.EqualTo(Color.white));
        }

        /// <summary>As a tick's clip.</summary>
        [Test]
        public void EffectMarkClip_HalfFilled_NoneWithOneWarning_EmptySilent()
        {
            var broken = Create<EffectAsset>("dazed");
            broken.MarkClip = new SpriteClip { Frames = new Sprite[] { null! } };
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(broken);
            catalog.Assets.Add(Create<EffectAsset>("rage"));
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.EffectMarkClip(new ContentId("rage")), Is.Null);
            Assert.That(index.EffectMarkClip(new ContentId("no_such_effect")), Is.Null);
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("'dazed'.*MarkClip"));
            Assert.That(index.EffectMarkClip(new ContentId("dazed")), Is.Null);
            Assert.That(index.EffectMarkClip(new ContentId("dazed")), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A half-filled clip is a mistake to be told of; an effect without one, or an unknown id, is not.</summary>
        [Test]
        public void TickClip_HalfFilled_NoneWithOneWarning_EmptySilent()
        {
            var broken = Create<EffectAsset>("bleeding");
            broken.TickClip = new SpriteClip { Frames = new Sprite[] { null! } };
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(broken);
            catalog.Assets.Add(Create<EffectAsset>("rage"));
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.TickClip(new ContentId("rage")), Is.Null);
            Assert.That(index.TickClip(new ContentId("no_such_effect")), Is.Null);
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("'bleeding'.*TickClip"));
            Assert.That(index.TickClip(new ContentId("bleeding")), Is.Null);
            Assert.That(index.TickClip(new ContentId("bleeding")), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void LandingClip_HalfFilled_NoneWithOneWarning_EmptySilent()
        {
            var broken = Create<EffectAsset>("blessing");
            broken.LandingClip = new AreaClip { Ground = Frames(3), Strips = new[] { new AreaStrip { Frames = Frames(2) } } };
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(broken);
            catalog.Assets.Add(Create<EffectAsset>("rage"));
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.LandingClip(new ContentId("rage")), Is.Null);
            Assert.That(index.LandingClip(new ContentId("no_such_effect")), Is.Null);
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("'blessing'.*LandingClip.*different lengths"));
            Assert.That(index.LandingClip(new ContentId("blessing")), Is.Null);
            Assert.That(index.LandingClip(new ContentId("blessing")), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void CastHitAndStruckClips_HalfFilled_NoneWithOneWarning_EmptySilent()
        {
            var broken = Create<SkillAsset>("bolt");
            broken.CastClip = new Sprite[] { null! };
            broken.HitClip = new SpriteClip { Frames = new Sprite[] { null! } };
            broken.StruckClip = new AreaClip { Ground = new Sprite[] { null! } };
            broken.CastCircle = new Sprite[] { null! };
            broken.FallClip = new SpriteClip { Frames = new Sprite[] { null! } };
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(broken);
            catalog.Assets.Add(Create<SkillAsset>("jab"));
            var index = new ContentAssetIndex(catalog);

            foreach (string key in new[] { "jab", "no_such_skill" })
            {
                Assert.That((index.CastClip(new ContentId(key)), index.HitClip(new ContentId(key))), Is.EqualTo(((Sprite[]?)null, (SpriteClip?)null)), key);
                Assert.That(index.StruckClip(new ContentId(key)), Is.Null, key);
                Assert.That((index.CastCircle(new ContentId(key)), index.FallClip(new ContentId(key))), Is.EqualTo(((Sprite[]?)null, (SpriteClip?)null)), key);
            }

            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("'bolt'.*CastClip"));
            LogAssert.Expect(LogType.Warning, new Regex("'bolt'.*HitClip"));
            LogAssert.Expect(LogType.Warning, new Regex("'bolt'.*StruckClip"));
            LogAssert.Expect(LogType.Warning, new Regex("'bolt'.*CastCircle"));
            LogAssert.Expect(LogType.Warning, new Regex("'bolt'.*FallClip"));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(index.CastClip(new ContentId("bolt")), Is.Null);
                Assert.That(index.HitClip(new ContentId("bolt")), Is.Null);
                Assert.That(index.StruckClip(new ContentId("bolt")), Is.Null);
                Assert.That(index.CastCircle(new ContentId("bolt")), Is.Null);
                Assert.That(index.FallClip(new ContentId("bolt")), Is.Null);
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Every blow asks for both, and few skills have one: the answer is given at once, and nothing is kept of it.</summary>
        [Test]
        public void HitAndStruckClips_Empty_FirstAskAllocatesNothing()
        {
            var index = IndexOf(Create<SkillAsset>("jab"));
            var id = new ContentId("jab");

            Assert.That(() => { index.HitClip(id); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { index.StruckClip(id); }, Is.Not.AllocatingGCMemory());
            Assert.That((index.HitClip(id), index.StruckClip(id)), Is.EqualTo(((SpriteClip?)null, (AreaClip?)null)));
        }

        [Test]
        public void AreaClip_HalfFilled_NoneWithOneWarning_EmptySilent([Values] bool isGround)
        {
            var broken = Create<SkillAsset>("nova");
            broken.AreaClip = isGround ? new AreaClip { Ground = new Sprite[] { null! } } : new AreaClip { Strips = new[] { new AreaStrip { Frames = new Sprite[] { null! } } } };
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(broken);
            catalog.Assets.Add(Create<SkillAsset>("jab"));
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.AreaClip(new ContentId("jab")), Is.Null);
            Assert.That(index.AreaClip(new ContentId("no_such_skill")), Is.Null);
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("'nova'.*AreaClip"));
            Assert.That(index.AreaClip(new ContentId("nova")), Is.Null);
            Assert.That(index.AreaClip(new ContentId("nova")), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Its parts would run out of step.</summary>
        [Test]
        public void AreaClip_PartsOfDifferentLengths_NoneWithOneWarning([Values] bool isGroundLonger)
        {
            var nova = Create<SkillAsset>("nova");
            nova.AreaClip = new AreaClip { Ground = Frames(isGroundLonger ? 3 : 2), Strips = new[] { new AreaStrip { Frames = Frames(isGroundLonger ? 2 : 3) } } };
            var index = IndexOf(nova);

            LogAssert.Expect(LogType.Warning, new Regex("'nova'.*different lengths"));
            Assert.That(index.AreaClip(new ContentId("nova")), Is.Null);

            nova.AreaClip.Ground = nova.AreaClip.Strips[0].Frames;
            Assert.That(IndexOf(nova).AreaClip(new ContentId("nova")), Is.SameAs(nova.AreaClip), "as long as each other");
        }

        /// <summary>A clip has hundreds of frames, so they are looked through once, not at every landed area.</summary>
        [Test]
        public void AreaAndConeClips_LookedThroughOnce()
        {
            var nova = Create<SkillAsset>("nova");
            nova.AreaClip = new AreaClip { Ground = Frames(2) };
            nova.ConeClips = Enumerable.Range(0, SkillAsset.DrawnConeWays).Select(_ => new AreaClip { Ground = Frames(2) }).ToArray();
            var index = IndexOf(nova);
            var id = new ContentId("nova");
            Assert.That((index.AreaClip(id), index.ConeClip(id, 1)), Is.EqualTo((nova.AreaClip, nova.ConeClips[1])));

            nova.AreaClip.Ground[1] = null!;
            nova.ConeClips[1].Ground[1] = null!;

            Assert.That((index.AreaClip(id), index.ConeClip(id, 1)), Is.EqualTo((nova.AreaClip, nova.ConeClips[1])));
        }

        /// <summary>The same for the clips asked for of every cast and every holder.</summary>
        [Test]
        public void SpellAndWaitingClips_LookedThroughOnce()
        {
            var falling = Create<SkillAsset>("falling");
            falling.CastCircle = Frames(2);
            falling.FallClip = new SpriteClip { Frames = Frames(2) };
            var spikes = Create<EffectAsset>("spikes");
            spikes.WaitingShots = Enumerable.Range(0, 2).Select(_ => new WaitingShot { Clip = new SpriteClip { Frames = Frames(2) } }).ToArray();
            var blessing = Create<EffectAsset>("blessing");
            blessing.LandingClip = new AreaClip { Ground = Frames(2) };
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(falling);
            catalog.Assets.Add(spikes);
            catalog.Assets.Add(blessing);
            var index = new ContentAssetIndex(catalog);
            var id = new ContentId("falling");
            var effect = new ContentId("spikes");
            Assert.That((index.CastCircle(id), index.FallClip(id), index.WaitingShots(effect)), Is.EqualTo((falling.CastCircle, falling.FallClip, spikes.WaitingShots)));

            Assert.That(index.LandingClip(new ContentId("blessing")), Is.SameAs(blessing.LandingClip));

            blessing.LandingClip.Ground[1] = null!;
            falling.CastCircle[1] = null!;
            falling.FallClip.Frames[1] = null!;
            spikes.WaitingShots[1].Clip.Frames[1] = null!;

            Assert.That((index.CastCircle(id), index.FallClip(id), index.WaitingShots(effect)), Is.EqualTo((falling.CastCircle, falling.FallClip, spikes.WaitingShots)));
            Assert.That(index.LandingClip(new ContentId("blessing")), Is.SameAs(blessing.LandingClip));
        }

        private ContentAssetIndex IndexOf(SkillAsset skill)
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(skill);
            return new ContentAssetIndex(catalog);
        }

        private Sprite[] Frames(int count)
        {
            var arrow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Projectiles/arrow.png");
            return Enumerable.Repeat(arrow, count).ToArray();
        }

        /// <summary>A cone needs every one of its drawn ways: fewer clips, or a half-filled one among them, show nothing and are told of once.</summary>
        [TestCase(SkillAsset.DrawnConeWays - 1)]
        [TestCase(SkillAsset.DrawnConeWays)]
        public void ConeClip_WaysMissingOrHalfFilled_NoneWithOneWarning_EmptySilent(int clips)
        {
            var broken = Create<SkillAsset>("arc");
            broken.ConeClips = new AreaClip[clips];
            for (int i = 0; i < clips; i++)
            {
                broken.ConeClips[i] = new AreaClip { Ground = new Sprite[] { null! } };
            }

            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(broken);
            catalog.Assets.Add(Create<SkillAsset>("jab"));
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.ConeClip(new ContentId("jab"), 0), Is.Null);
            Assert.That(index.ConeClip(new ContentId("no_such_skill"), 0), Is.Null);
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("'arc'.*ConeClips"));
            Assert.That(index.ConeClip(new ContentId("arc"), 0), Is.Null);
            Assert.That(index.ConeClip(new ContentId("arc"), 1), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void MissingDisplayName_ItemAndSkillOfOneKey_WarnOnceEach()
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(Create<ItemAsset>("twin"));
            catalog.Assets.Add(Create<SkillAsset>("twin"));
            var index = new ContentAssetIndex(catalog);
            var twin = new ContentId("twin");

            LogAssert.Expect(LogType.Warning, new Regex("item 'twin'"));
            LogAssert.Expect(LogType.Warning, new Regex("skill 'twin'"));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(index.ItemName(twin), Is.EqualTo("twin"));
                Assert.That(index.SkillName(twin), Is.EqualTo("twin"));
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>The catalog lists no NPC: its locations name them.</summary>
        [Test]
        public void Npcs_FoundThroughTheirLocations()
        {
            var guard = Create<NpcAsset>("guard");
            var field = Create<LocationAsset>("field");
            field.Npcs.Add(new LocationAsset.NpcPlace { Npc = guard });
            field.Npcs.Add(new LocationAsset.NpcPlace { Npc = guard });
            field.Npcs.Add(new LocationAsset.NpcPlace());
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(field);

            var index = new ContentAssetIndex(catalog);

            Assert.That(index.TryGetNpc(new ContentId("guard"), out var found), Is.True);
            Assert.That(found, Is.SameAs(guard));
            Assert.That(index.TryGetNpc(new ContentId("field"), out _), Is.False);
        }

        [Test]
        public void ClassLines_AsWritten_NoneForAnUnknownClass()
        {
            var catalog = Create<ContentCatalog>("catalog");
            var archer = Create<ClassAsset>("archer");
            archer.Lines.AddRange(new[] { "Shoots.", "Runs." });
            catalog.Assets.Add(archer);
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.ClassLines(new ContentId("archer")), Is.EqualTo(new[] { "Shoots.", "Runs." }));
            Assert.That(index.ClassLines(new ContentId("nobody")), Is.Empty);
        }

        [Test]
        public void LocationAndClassNames_FallBackToKey_WarnOnce()
        {
            var field = Create<LocationAsset>("field");
            field.DisplayName = "Green field";
            var warrior = Create<ClassAsset>("warrior");
            warrior.DisplayName = "Warrior";
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { field, warrior, Create<LocationAsset>("twin"), Create<ClassAsset>("twin") });
            var index = new ContentAssetIndex(catalog);
            var twin = new ContentId("twin");
            var unknown = new ContentId("no_such_asset");

            Assert.That(index.LocationName(new ContentId("field")), Is.EqualTo("Green field"));
            Assert.That(index.ClassName(new ContentId("warrior")), Is.EqualTo("Warrior"));
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("location 'twin'"));
            LogAssert.Expect(LogType.Warning, new Regex("class 'twin'"));
            LogAssert.Expect(LogType.Warning, new Regex(unknown.Value.ToString()));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(index.LocationName(twin), Is.EqualTo("twin"));
                Assert.That(index.ClassName(twin), Is.EqualTo("twin"));
                Assert.That(index.LocationName(unknown), Is.EqualTo(unknown.ToString()), "no asset, so no key to show");
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>
        /// The item card names an armor piece's set (Plan 06 M2 Task 6) by the set's asset; which items a set holds is the
        /// baked content's (ContentFacts).
        /// </summary>
        [Test]
        public void Sets_NamedOrFallBack()
        {
            var hood = Create<ItemAsset>("hood");
            var boots = Create<ItemAsset>("boots");
            var set = Create<SetAsset>("robe_set");
            set.DisplayName = "Robe set";
            set.Items.AddRange(new[] { hood, boots });
            var nameless = Create<SetAsset>("nameless_set");
            nameless.Items.Add(Create<ItemAsset>("gloves"));
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { hood, set, boots, nameless, nameless.Items[0], Create<ItemAsset>("ring") });
            var index = new ContentAssetIndex(catalog);
            var setId = new ContentId("robe_set");

            Assert.That(index.SetName(setId), Is.EqualTo("Robe set"));
            LogAssert.NoUnexpectedReceived();
            LogAssert.Expect(LogType.Warning, new Regex("set 'nameless_set'"));
            Assert.That(index.SetName(new ContentId("nameless_set")), Is.EqualTo("nameless_set"));
            Assert.That(index.SetName(new ContentId("nameless_set")), Is.EqualTo("nameless_set"), "warned once");
        }

        [Test]
        public void Effects_NameIconAndKind_FallBackWhenMissing()
        {
            var poison = Create<EffectAsset>("poison");
            poison.DisplayName = "Poison";
            poison.Description = "Hurts.";
            poison.IsDebuff = true;
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { poison, Create<EffectAsset>("nameless"), Create<ClassAsset>("warrior") });
            var index = new ContentAssetIndex(catalog);
            var id = new ContentId("poison");
            var unknown = new ContentId("no_such_effect");

            Assert.That(index.EffectName(id), Is.EqualTo("Poison"));
            Assert.That(index.EffectDescription(id), Is.EqualTo("Hurts."));
            Assert.That(index.IsDebuff(id), Is.True);
            Assert.That(index.EffectIcon(id), Is.Null, "none given");
            Assert.That(index.EffectMark(id), Is.Null, "none given");
            Assert.That(index.ClassIcon(new ContentId("warrior")), Is.Null);
            LogAssert.Expect(LogType.Warning, new Regex("effect 'nameless'"));
            Assert.That(index.EffectName(new ContentId("nameless")), Is.EqualTo("nameless"));
            Assert.That(index.IsDebuff(unknown), Is.False);
            Assert.That(index.EffectDescription(unknown), Is.Empty);
            Assert.That(index.EffectIcon(unknown), Is.Null);
            Assert.That(index.EffectMark(unknown), Is.Null);
            Assert.That(index.ClassIcon(unknown), Is.Null);
        }

        [Test]
        public void QuestAndEnemyName_MissingFallsBackToKey_WarnsOnce()
        {
            var hunt = Create<QuestAsset>("rat_hunt");
            hunt.DisplayName = "Rat hunt";
            hunt.Description = "Thin out the rats.";
            var rat = Create<EnemyAsset>("rat");
            rat.DisplayName = "Rat";
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { hunt, rat, Create<QuestAsset>("twin"), Create<EnemyAsset>("twin") });
            var index = new ContentAssetIndex(catalog);
            var twin = new ContentId("twin");
            var unknown = new ContentId("no_such_asset");

            Assert.That(index.QuestName(new ContentId("rat_hunt")), Is.EqualTo("Rat hunt"));
            Assert.That(index.QuestDescription(new ContentId("rat_hunt")), Is.EqualTo("Thin out the rats."));
            Assert.That(index.EnemyName(new ContentId("rat")), Is.EqualTo("Rat"));
            Assert.That(index.TryGetQuest(new ContentId("rat_hunt"), out var found), Is.True);
            Assert.That(found, Is.SameAs(hunt));
            Assert.That(index.TryGetQuest(unknown, out _), Is.False);
            Assert.That(index.QuestDescription(twin), Is.Empty, "no description");
            Assert.That(index.QuestDescription(unknown), Is.Empty);
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(LogType.Warning, new Regex("quest 'twin'"));
            LogAssert.Expect(LogType.Warning, new Regex("enemy 'twin'"));
            LogAssert.Expect(LogType.Warning, new Regex(unknown.Value.ToString()));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(index.QuestName(twin), Is.EqualTo("twin"));
                Assert.That(index.EnemyName(twin), Is.EqualTo("twin"));
                Assert.That(index.QuestName(unknown), Is.EqualTo(unknown.ToString()), "no asset, so no key to show");
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>The windows' rows follow the catalog, never the content blob, which sorts by the ids' hashes.</summary>
        [Test]
        public void QuestIdsAndRecipeIds_InCatalogOrder()
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[]
            {
                Create<QuestAsset>("veteran"), Create<RecipeAsset>("long_sword"), Create<ItemAsset>("sword"), Create<QuestAsset>("rat_hunt"),
                Create<RecipeAsset>("antidote"), Create<QuestAsset>("king_slayer"), Create<RecipeAsset>("bow"),
            });
            var index = new ContentAssetIndex(catalog);

            Assert.That(index.QuestIds, Is.EqualTo(new[] { new ContentId("veteran"), new ContentId("rat_hunt"), new ContentId("king_slayer") }));
            Assert.That(index.RecipeIds, Is.EqualTo(new[] { new ContentId("long_sword"), new ContentId("antidote"), new ContentId("bow") }));
        }

        [Test]
        public void QuestIdsAndRecipeIds_DuplicateName_ThrowsNamingIt()
        {
            var quests = Create<ContentCatalog>("quests");
            quests.Assets.AddRange(new ScriptableObject[] { Create<QuestAsset>("twice"), Create<QuestAsset>("twice") });
            var recipes = Create<ContentCatalog>("recipes");
            recipes.Assets.AddRange(new ScriptableObject[] { Create<RecipeAsset>("twice"), Create<RecipeAsset>("twice") });

            Assert.That(Assert.Throws<ArgumentException>(() => new ContentAssetIndex(quests)).Message, Does.Contain("'twice'"));
            Assert.That(Assert.Throws<ArgumentException>(() => new ContentAssetIndex(recipes)).Message, Does.Contain("'twice'"));
        }

        /// <summary>The bottom bar reads names every frame.</summary>
        [TestCase("Sharp twin")]
        [TestCase("")]
        public void DisplayName_ReadAgain_AllocatesNothing(string displayName)
        {
            var item = Create<ItemAsset>("twin");
            item.DisplayName = displayName;
            var skill = Create<SkillAsset>("twin");
            skill.DisplayName = displayName;
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(item);
            catalog.Assets.Add(skill);
            var index = new ContentAssetIndex(catalog);
            var twin = new ContentId("twin");
            // The first read may keep a fallback name and log its warning.
            index.ItemName(twin);
            index.SkillName(twin);

            Assert.That(() => { index.ItemName(twin); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { index.SkillName(twin); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Installer_IndexReadsItsCatalog()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            var builder = new ContainerBuilder();
            new SimInstaller(sim.World).Install(builder);
            new PresentationInstaller(rig.Scene, rig.Config, rig.Catalog, TestSettings.Make()).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            builder.RegisterInstance(rig.NameColors);
            using var container = builder.Build();

            Assert.That(container.Resolve<ContentAssetIndex>().TryGetLocation(new ContentId("field"), out _), Is.True);
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            _created.Add(asset);
            return asset;
        }
    }
}
