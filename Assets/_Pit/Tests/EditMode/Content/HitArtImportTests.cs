using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Tests.Support;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The hit effects' art is imported and cut as its two manifests say and packed into one atlas of its own, and the shipped
    /// clips play whole sheets of it: the config's trails, stars, blood, dust, heal, rise, streaks of a charge and dust of a push, each damage over time's own and each
    /// area skill's.
    /// </summary>
    public sealed class HitArtImportTests
    {
        private const string Folder = "Assets/_Pit/Art/Hits";
        private const string ManifestPath = Folder + "/hits.manifest.json";
        private const string SpellsManifestPath = Folder + "/spells.manifest.json";
        private const string AtlasPath = Folder + "/HitsAtlas.spriteatlasv2";

        [Test]
        public void Sheets_ImportedAndCutAsTheManifestSays()
        {
            var manifest = Manifest();
            foreach (var (name, sheet) in Sheets(manifest))
            {
                AssertImported(name, manifest);
                var frames = (JArray)sheet["frames"]!;
                var sprites = Sprites(name);
                Assert.That(sprites.Keys, Is.EquivalentTo(frames.Select(frame => frame["name"]!.Value<string>())), name);
                var pivot = new Vector2(sheet["pivot"]![0]!.Value<float>(), sheet["pivot"]![1]!.Value<float>());
                foreach (var frame in frames)
                {
                    var sprite = sprites[frame["name"]!.Value<string>()!];
                    var rect = new Rect(frame["x"]!.Value<float>(), frame["y"]!.Value<float>(), frame["width"]!.Value<float>(), frame["height"]!.Value<float>());
                    Assert.That(sprite.rect, Is.EqualTo(rect), sprite.name);
                    Assert.That(Vector2.Distance(sprite.pivot, pivot * rect.size), Is.LessThan(1e-2f), $"{sprite.name}: pivot {sprite.pivot}");
                }
            }
        }

        /// <summary>Its sprites are trimmed one by one, so each has a pivot of its own, which may lie outside it.</summary>
        [Test]
        public void SpellSheets_ImportedAndCutAsTheirManifestSays()
        {
            var manifest = SpellsManifest();
            foreach (var (name, sheet) in Spells(manifest))
            {
                AssertImported(name, manifest);
                var entries = sheet["sprites"]!;
                var sprites = Sprites(name);
                Assert.That(sprites.Keys, Is.EquivalentTo(entries.Select(entry => (string?)entry["name"])), name);
                foreach (var entry in entries)
                {
                    var sprite = sprites[(string)entry["name"]!];
                    var rect = entry["rect"]!.Select(value => (float)value).ToArray();
                    var pivot = new Vector2((float)entry["pivot"]![0]!, (float)entry["pivot"]![1]!);
                    Assert.That(sprite.rect, Is.EqualTo(new Rect(rect[0], rect[1], rect[2], rect[3])), sprite.name);
                    Assert.That(Vector2.Distance(sprite.pivot, pivot), Is.LessThan(1e-2f), $"{sprite.name}: pivot {sprite.pivot}");
                }
            }
        }

        [Test]
        public void EverySheet_InOneOfTheTwoManifests()
        {
            var listed = Sheets(Manifest()).Keys.Concat(Spells(SpellsManifest()).Keys);
            Assert.That(Directory.GetFiles(Folder, "*.png").Select(Path.GetFileNameWithoutExtension), Is.EquivalentTo(listed));
        }

        /// <summary>An effect's strips are drawn together: on two pages, every change between them within the effect is a texture change.</summary>
        [Test]
        public void SpellSheets_EachOnOnePage()
        {
            var sheets = Spells(SpellsManifest()).Keys.ToDictionary(name => name, name => Sprites(name).Values);
            Assert.That(sheets.Values.SelectMany(sprites => sprites).All(sprite => sprite.packed), Is.True);
            // A packed sprite's texture is its atlas's page, here in EditMode too.
            Assert.That(sheets.Where(sheet => sheet.Value.Select(sprite => sprite.texture).Distinct().Count() > 1).Select(sheet => sheet.Key), Is.Empty, "cut in two by the atlas's pages");
        }

        [Test]
        public void Sheets_InOneAtlas()
        {
            var importer = AssetImporter.GetAtPath(AtlasPath) as SpriteAtlasImporter;
            Assert.That(importer, Is.Not.Null, "a Sprite Atlas V2 ships");
            Assert.That(importer!.includeInBuild, Is.True, "packed into players");
            Assert.That(importer.textureSettings.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureSettings.generateMipMaps, Is.False);
            Assert.That(importer.packingSettings.enableRotation, Is.False);
            Assert.That(importer.packingSettings.enableTightPacking, Is.False);
            var packables = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath).GetPackables();
            Assert.That(packables.Select(AssetDatabase.GetAssetPath), Is.EqualTo(new[] { Folder }), "the whole folder");
        }

        [Test]
        public void ConfigClips_WholeSheets()
        {
            var clips = new ShippedPresentation().LoadConfig().HitEffects;
            AssertPlays(clips.Trail, "trail");
            AssertPlays(clips.TrailCrit, "trail_crit");
            AssertPlays(clips.TrailWide, "trail_wide");
            AssertPlays(clips.TrailWideCrit, "trail_wide_crit");
            AssertPlays(clips.Impact, "impact");
            AssertPlays(clips.ImpactCrit, "impact_crit");
            Assert.That(clips.Blood, Has.Length.EqualTo(2));
            AssertPlays(clips.Blood[0], "blood_0");
            AssertPlays(clips.Blood[1], "blood_1");
            AssertPlays(clips.BloodCrit, "blood_crit");
            AssertPlays(clips.Dust, "dust");
            AssertPlays(clips.Heal, "heal");
            AssertPlays(clips.Rise, "rise");
            Assert.That(clips.ChargeStreaks, Has.Length.EqualTo(SkillAsset.DrawnConeWays));
            for (int way = 0; way < clips.ChargeStreaks.Length; way++)
            {
                AssertPlays(clips.ChargeStreaks[way], $"charge_streak_{way}");
            }

            AssertPlays(clips.PushDust, "push_dust");
        }

        /// <summary>Every shipped damage over time shows itself; only it has a clip, for only it ticks.</summary>
        [Test]
        public void DamageOverTime_NamesItsOwnClip()
        {
            bool Hits(EffectAsset effect) => effect.HitAttackPercent > 0 || effect.HitMagicAttackPercent > 0;

            var effects = new ShippedContent().LoadCatalog().Assets.OfType<EffectAsset>().ToList();
            Assert.That(effects.Where(effect => effect.TickClip.Frames.Length > 0), Is.EquivalentTo(effects.Where(Hits)));
            AssertPlays(effects.Single(effect => effect.name == "poison").TickClip, "poison");
            AssertPlays(effects.Single(effect => effect.name == "bleeding").TickClip, "bleeding");
            foreach (var effect in effects.Where(Hits))
            {
                Assert.That(effect.TickClip.IsComplete, Is.True, effect.name);
            }
        }

        /// <summary>The shipped taunt stands as a sign over the heads of those it holds.</summary>
        [Test]
        public void Taunt_HasItsMark()
        {
            var effects = new ShippedContent().LoadCatalog().Assets.OfType<EffectAsset>().ToList();
            var taunts = effects.Where(effect => effect.IsTaunt).ToList();

            Assert.That(taunts, Is.Not.Empty);
            foreach (var taunt in taunts)
            {
                Assert.That(taunt.Mark, Is.Not.Null, taunt.name);
                Assert.That(AssetDatabase.GetAssetPath(taunt.Mark), Is.EqualTo($"{Folder}/taunt_mark.png"), taunt.name);
            }
        }

        /// <summary>The shipped stun's stars circle over the heads of those it holds; nothing else has a sign that moves.</summary>
        [Test]
        public void Stun_HasItsStars()
        {
            var effects = new ShippedContent().LoadCatalog().Assets.OfType<EffectAsset>().ToList();
            var stuns = effects.Where(effect => effect.IsStun).ToList();

            Assert.That(stuns, Is.Not.Empty);
            Assert.That(effects.Where(effect => effect.MarkClip.Frames.Length > 0), Is.EquivalentTo(stuns));
            foreach (var stun in stuns)
            {
                AssertPlays(stun.MarkClip, "stun_stars");
            }
        }

        /// <summary>Every shipped skill that hits an area shows it, one that gets its area from an upgrade too; no other has a clip.</summary>
        [Test]
        public void EveryAreaSkill_HasAClip()
        {
            var skills = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().ToList();
            var widened = skills.Where(skill => skill.ExtraAreaRadius > 0f).Select(skill => skill.UpgradedSkill).ToList();
            var round = skills.Where(skill => skill.Target == SkillTarget.EnemiesAround || skill.AreaRadius > 0f || widened.Contains(skill)).ToList();
            var cones = skills.Where(skill => skill.Target == SkillTarget.EnemiesInCone).ToList();

            Assert.That(skills.Where(skill => skill.AreaClip.Frames.Length > 0), Is.EquivalentTo(round));
            Assert.That(skills.Where(skill => skill.ConeClips.Length > 0), Is.EquivalentTo(cones));
            foreach (var skill in round)
            {
                Assert.That(skill.AreaClip.IsComplete, Is.True, skill.name);
            }

            foreach (var skill in cones)
            {
                Assert.That(skill.ConeClips, Has.Length.EqualTo(SkillAsset.DrawnConeWays), skill.name);
                Assert.That(skill.ConeClips.All(clip => clip.IsComplete), Is.True, skill.name);
            }

            AssertPlays(skills.Single(skill => skill.name == "blade_storm").AreaClip, "blade_storm_ring");
            AssertPlays(skills.Single(skill => skill.name == "power_shot").AreaClip, "arrow_burst");
            AssertPlays(skills.Single(skill => skill.name == "fireball").AreaClip, "fire_burst");
            AssertPlays(skills.Single(skill => skill.name == "taunt").AreaClip, "taunt_wave");
            AssertPlays(skills.Single(skill => skill.name == "force_wave").AreaClip, "force_wave_ring");
            AssertPlays(skills.Single(skill => skill.name == "rain_of_arrows").AreaClip, "arrow_rain");
            AssertPlays(skills.Single(skill => skill.name == "bursting_arrow").AreaClip, "arcane_burst");
            var cleave = skills.Single(skill => skill.name == "cleave").ConeClips;
            for (int way = 0; way < cleave.Length; way++)
            {
                AssertPlays(cleave[way], $"cleave_{way}");
            }
        }

        /// <summary>The taunt's and the force wave's run over the floor; the rings, sweeps and bursts of blows stay over the units.</summary>
        [Test]
        public void Waves_OnTheGround_NoOther()
        {
            var skills = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>();
            Assert.That(skills.Where(skill => skill.IsAreaOnGround).Select(skill => skill.name), Is.EquivalentTo(new[] { "taunt", "force_wave" }));
        }

        private void AssertPlays(SpriteClip clip, string name)
        {
            var manifest = Manifest();
            var sprites = Sprites(name);
            Assert.That(clip.IsComplete, Is.True, name);
            Assert.That(clip.FramesPerSecond, Is.EqualTo(manifest["framesPerSecond"]!.Value<float>()), name);
            Assert.That(clip.Frames, Is.EqualTo(Sheets(manifest)[name]["frames"]!.Select(frame => sprites[frame["name"]!.Value<string>()!])), $"{name}: every frame in order");
        }

        private void AssertImported(string name, JObject manifest)
        {
            Assert.That((string?)manifest["filter"], Is.EqualTo("point"), "the filter asserted below");
            var importer = (TextureImporter)AssetImporter.GetAtPath(PathOf(name));
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), name);
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple), name);
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo((float)manifest["pixelsPerUnit"]!), name);
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), name);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), name);
            Assert.That(importer.mipmapEnabled, Is.False, name);
            Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp), name);
        }

        private JObject Manifest()
        {
            return JObject.Parse(File.ReadAllText(ManifestPath));
        }

        private JObject SpellsManifest()
        {
            return JObject.Parse(File.ReadAllText(SpellsManifestPath));
        }

        private Dictionary<string, JToken> Sheets(JObject manifest)
        {
            return ((JObject)manifest["sheets"]!).Properties().ToDictionary(sheet => sheet.Name, sheet => sheet.Value);
        }

        private Dictionary<string, JToken> Spells(JObject manifest)
        {
            return ((JObject)manifest["effects"]!).Properties().ToDictionary(sheet => sheet.Name, sheet => sheet.Value);
        }

        private Dictionary<string, Sprite> Sprites(string sheet)
        {
            return AssetDatabase.LoadAllAssetsAtPath(PathOf(sheet)).OfType<Sprite>().ToDictionary(sprite => sprite.name);
        }

        private string PathOf(string sheet)
        {
            return $"{Folder}/{sheet}.png";
        }
    }
}
