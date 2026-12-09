using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.App;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Tests.Support;
using UnityEngine;
using VContainer;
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

            int classes = 0, enemies = 0, items = 0, locations = 0;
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
            Assert.That(locations, Is.GreaterThan(0), "a location was looked up");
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
        [TestCase("beard")]
        [TestCase("skin tone")]
        public void Index_AppearanceKeyListedTwice_ThrowsNamingIt(string kind)
        {
            var appearance = Create<AppearanceAsset>("appearance");
            switch (kind)
            {
                case "hairstyle":
                    appearance.Hairstyles.Add(new AppearanceOption { Key = "twice" });
                    appearance.Hairstyles.Add(new AppearanceOption { Key = "twice" });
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
            appearance.Hairstyles.Add(hair);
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
            Assert.That(index.TryGetLocation(unknown, out _), Is.False);
            Assert.That(index.TryGetEnemy(warrior, out _), Is.False);
        }

        [Test]
        public void Installer_IndexReadsItsCatalog()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            var builder = new ContainerBuilder();
            new SimInstaller(sim.World).Install(builder);
            new PresentationInstaller(rig.Scene, rig.Config, rig.Catalog, new DisplaySettings()).Install(builder);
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
