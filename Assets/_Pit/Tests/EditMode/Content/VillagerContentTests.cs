using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.Content
{
    /// <summary>The villagers who walk in the shipped village, and the catalog conversion's checks of the hub's villagers and shop.</summary>
    public sealed class VillagerContentTests
    {
        private const string ManifestPath = "Assets/_Pit/Art/People/people.manifest.json";

        private readonly List<Object> _created = new List<Object>();
        private TestMaps _maps = null!;
        private AppearanceAsset _appearance = null!;

        [SetUp]
        public void SetUp()
        {
            _maps = new TestMaps();
            _appearance = new ShippedContent().LoadCatalog().Assets.OfType<AppearanceAsset>().Single();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
            _maps.Dispose();
        }

        /// <summary>
        /// The shipped hub lists the manifest's ten villagers in its order, each as the manifest draws it (body, hair, beard,
        /// skin, and each outfit piece's slot, sheet and tint), they pass the conversion's checks with the shipped appearance,
        /// and no two look alike.
        /// </summary>
        [Test]
        public void ShippedVillagers_KnownKeys_CompleteClips_AllDifferent()
        {
            var hub = new ShippedHub().Asset();
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));

            Assert.That(hub.Villagers.Select(villager => villager != null ? villager.name : "(empty)"), Is.EqualTo(manifest.villagers.Select(entry => entry.key)), "the manifest's villagers, in its order");
            for (int i = 0; i < manifest.villagers.Length; i++)
            {
                var entry = manifest.villagers[i];
                var villager = hub.Villagers[i];
                Assert.That(villager.Body.ToString(), Is.EqualTo(entry.body), entry.key);
                Assert.That(villager.Hair, Is.EqualTo(entry.hair), entry.key);
                var bodysHairstyles = villager.Body == BodyType.Female ? _appearance.FemaleHairstyles : _appearance.MaleHairstyles;
                Assert.That(bodysHairstyles.Exists(option => option.Key == villager.Hair), Is.True, $"{entry.key}: a hairstyle of its body (decision 58)");
                Assert.That(villager.Beard, Is.EqualTo(entry.beard ?? ""), entry.key);
                Assert.That(villager.Skin, Is.EqualTo(entry.skin), entry.key);
                Assert.That(villager.Outfit.Count, Is.EqualTo(entry.outfit.Length), entry.key);
                for (int k = 0; k < entry.outfit.Length; k++)
                {
                    var piece = villager.Outfit[k];
                    var drawn = entry.outfit[k];
                    string label = $"{entry.key} piece {k}";
                    Assert.That(piece.Slot.ToString(), Is.EqualTo(drawn.slot), label);
                    Assert.That(SheetOf(piece.Look), Is.EqualTo(drawn.sheet), label);
                    var tint = new Color(drawn.tint[0] / 255f, drawn.tint[1] / 255f, drawn.tint[2] / 255f, 1f);
                    Assert.That((Vector4)piece.Look.Tint, Is.EqualTo((Vector4)tint).Using(new Vector4Comparer(1e-4f)), $"{label}: the manifest's tint");
                }
            }

            Assert.That(() => Convert(hub, hub.Shop!), Throws.Nothing, "the shipped villagers pass the conversion's checks");
            var looks = hub.Villagers.Select(villager => $"{villager.Body}|{villager.Hair}|{villager.Beard}|{villager.Skin}|" + string.Join("|", villager.Outfit.Select(piece => $"{piece.Slot}:{SheetOf(piece.Look)}:{piece.Look.Tint}")));
            Assert.That(looks, Is.Unique, "no two villagers look alike");
        }

        [Test]
        public void VillagersOnNonHubLocation_Refused()
        {
            var shipped = new ShippedHub().Asset().Villagers[0];
            var field = Location("field", isHub: false);
            field.Villagers.Add(shipped);

            Assert.That(() => Convert(field), Throws.ArgumentException.With.Message.Contains("'field'").And.Message.Contains("villager"));

            field.IsHub = true;
            Assert.That(() => Convert(field), Throws.Nothing, "the hub may list villagers");

            field.Villagers.Add(null!);
            Assert.That(() => Convert(field), Throws.ArgumentException.With.Message.Contains("villager 1"), "an empty entry is refused");
        }

        /// <summary>
        /// A hub's villager is refused, named, for an unknown hairstyle, beard or skin tone, a beard on a female body, a piece
        /// on a slot no layer draws, a second piece on a slot, a piece whose clips don't fit the body, or a catalog without the
        /// appearance asset.
        /// </summary>
        [Test]
        public void VillagerLooks_Checked_NamingTheVillager()
        {
            var smith = new ShippedHub().Asset().Villagers[0];
            var cases = new (string Wrong, Action<VillagerAsset> Break)[]
            {
                ("hair 'no_hair'", villager => villager.Hair = "no_hair"),
                ("beard 'no_beard'", villager => villager.Beard = "no_beard"),
                ("skin 'no_skin'", villager => villager.Skin = "no_skin"),
                ("beard on a Female body", villager => { villager.Body = BodyType.Female; villager.Hair = "hair_long"; }),
                ("on Ring", villager => villager.Outfit.Add(new VillagerGear { Slot = EquipmentSlotKind.Ring, Look = villager.Outfit[0].Look })),
                ("second piece on Armor", villager => villager.Outfit.Add(new VillagerGear { Slot = EquipmentSlotKind.Armor, Look = villager.Outfit[0].Look })),
                ("don't fit", villager => villager.Outfit[0].Look = new GearLook()),
                ("don't fit its body: Walk.", villager => villager.Outfit[0].Look = LookOf(StandingAndWalking(steps: 1))),
                ("don't fit its body: Idle.", villager => villager.Outfit[0].Look = LookOf(new GearClips { Walk = StandingAndWalking().Walk })),
            };

            foreach (var (wrong, breakIt) in cases)
            {
                var villager = Copy(smith);
                breakIt(villager);
                var hub = Location("hub", isHub: true);
                hub.Villagers.Add(villager);

                Assert.That(() => Convert(hub), Throws.ArgumentException.With.Message.Contains("'broken'").And.Message.Contains(wrong), wrong);
            }

            var whole = Location("hub", isHub: true);
            whole.Villagers.Add(Copy(smith));
            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { whole }), Throws.ArgumentException.With.Message.Contains("no appearance asset"));
        }

        /// <summary>A villager holds nothing: an appearance whose bodies have no clips for that is refused, naming villager, set, asset and body.</summary>
        [Test]
        public void VillagersBody_WithoutOneHanded_Refused()
        {
            var appearance = Object.Instantiate(_appearance);
            _created.Add(appearance);
            appearance.name = "bare";
            appearance.MaleBody.Sets.RemoveAll(entry => entry.Set == WeaponSet.OneHanded);
            var hub = Location("hub", isHub: true);
            hub.Villagers.Add(Copy(new ShippedHub().Asset().Villagers[0]));

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { hub, appearance }),
                Throws.ArgumentException.With.Message.Contains("'broken'").And.Message.Contains("OneHanded").And.Message.Contains("'bare'").And.Message.Contains("Male body"));
        }

        /// <summary>A villager only stands and walks, so its pieces need no other clip.</summary>
        [Test]
        public void VillagersPiece_NeedsOnlyIdleAndWalk()
        {
            var villager = Copy(new ShippedHub().Asset().Villagers[0]);
            villager.Outfit[0].Look = LookOf(StandingAndWalking());
            var hub = Location("hub", isHub: true);
            hub.Villagers.Add(villager);

            Assert.That(() => Convert(hub), Throws.Nothing);
        }

        /// <summary>Decision 58: a villager whose hairstyle is the other body's is refused, naming the villager, the location and the hairstyle.</summary>
        [Test]
        public void Villager_HairOfOtherBody_Throws_NamesVillager()
        {
            var smith = new ShippedHub().Asset().Villagers[0];
            var man = Copy(smith);
            man.Hair = "hair_braids";
            var woman = Copy(smith);
            woman.Body = BodyType.Female;
            woman.Beard = "";
            woman.Hair = "hair_shaved";

            foreach (var (villager, hair) in new[] { (man, "hair_braids"), (woman, "hair_shaved") })
            {
                var hub = Location("hub", isHub: true);
                hub.Villagers.Add(villager);
                Assert.That(() => Convert(hub), Throws.ArgumentException.With.Message.Contains("'broken'").And.Message.Contains("'hub'").And.Message.Contains($"'{hair}'").And.Message.Contains("body"), hair);
            }

            woman.Hair = "hair_bob";
            var fine = Location("hub", isHub: true);
            fine.Villagers.Add(woman);
            Assert.That(() => Convert(fine), Throws.Nothing, "a women's hairstyle on a female body");
        }

        /// <summary>Only the hub names a shop (its shop building opens it), and that shop is one of the catalog's.</summary>
        [Test]
        public void ShopOnNonHub_OrHubShopNotInCatalog_Refused()
        {
            var shop = ScriptableObject.CreateInstance<ShopAsset>();
            _created.Add(shop);
            shop.name = "store";
            var field = Location("field", isHub: false);
            field.Shop = shop;
            var hub = Location("hub", isHub: true);
            hub.Shop = shop;

            Assert.That(() => Convert(field, shop), Throws.ArgumentException.With.Message.Contains("'field'").And.Message.Contains("shop"));
            Assert.That(() => Convert(hub), Throws.ArgumentException.With.Message.Contains("'hub'").And.Message.Contains("'store'"));
            Assert.That(() => Convert(hub, shop), Throws.Nothing);
        }

        /// <summary>The male body's own frames as a piece: as long as its idle and its walk, or a walk of so many steps.</summary>
        private GearClips StandingAndWalking(int? steps = null)
        {
            var body = _appearance.MaleBody.Of(WeaponSet.OneHanded)!;
            var walk = new SpriteClip { Frames = body.Walk.Frames.Take(steps ?? body.Walk.Frames.Length).ToArray(), FramesPerSecond = body.Walk.FramesPerSecond };
            return new GearClips { Idle = body.Idle, Walk = walk };
        }

        private GearLook LookOf(GearClips clips) => new GearLook { Worn = new GearSets { Sets = { new GearSet { Set = WeaponSet.OneHanded, Clips = clips } } } };

        private void Convert(LocationAsset location, params ScriptableObject[] others)
        {
            new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { location, _appearance }.Concat(others).ToList());
        }

        private LocationAsset Location(string name, bool isHub)
        {
            var location = ScriptableObject.CreateInstance<LocationAsset>();
            _created.Add(location);
            location.name = name;
            location.IsHub = isHub;
            location.Map = _maps.Create(new int2(6, 6));
            return location;
        }

        /// <summary>A copy of a villager named "broken", its outfit's pieces copied too (their looks shared).</summary>
        private VillagerAsset Copy(VillagerAsset source)
        {
            var copy = ScriptableObject.CreateInstance<VillagerAsset>();
            _created.Add(copy);
            copy.name = "broken";
            copy.Body = source.Body;
            copy.Hair = source.Hair;
            copy.Beard = source.Beard;
            copy.Skin = source.Skin;
            copy.Outfit = source.Outfit.Select(piece => new VillagerGear { Slot = piece.Slot, Look = piece.Look }).ToList();
            return copy;
        }

        /// <summary>The sheet (its PNG's name) the piece's first idle frame is cut from; not the texture, which is the units atlas in a run.</summary>
        private string SheetOf(GearLook look)
        {
            var frames = look.Worn.Of(WeaponSet.OneHanded)?.Idle.Frames;
            return frames?.Length > 0 && frames[0] != null ? Path.GetFileNameWithoutExtension(UnityEditor.AssetDatabase.GetAssetPath(frames[0])) : "";
        }

        // The manifest's villagers block, as JsonUtility reads it.
        [Serializable]
        private sealed class Manifest
        {
            public ManifestVillager[] villagers = Array.Empty<ManifestVillager>();
        }

        [Serializable]
        private sealed class ManifestVillager
        {
            public string key = "";
            public string body = "";
            public string hair = "";
            public string? beard;
            public string skin = "";
            public ManifestPiece[] outfit = Array.Empty<ManifestPiece>();
        }

        [Serializable]
        private sealed class ManifestPiece
        {
            public string slot = "";
            public string sheet = "";
            public int[] tint = Array.Empty<int>();
        }

        private sealed class Vector4Comparer : IEqualityComparer<Vector4>
        {
            private readonly float _tolerance;

            public Vector4Comparer(float tolerance)
            {
                _tolerance = tolerance;
            }

            public bool Equals(Vector4 a, Vector4 b) => (a - b).sqrMagnitude <= _tolerance * _tolerance;

            public int GetHashCode(Vector4 value) => 0;
        }
    }
}
