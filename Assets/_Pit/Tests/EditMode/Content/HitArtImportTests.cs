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
    /// clips play whole sheets of it: the config's trails, stars, sparks of a block and of a parry, blood, dust, lights of a heal and of mana, rise, streaks of a charge and
    /// dust of a push, each damage and healing over time's own, each landing's light and each skill's area, cast, fall and hit.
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
            AssertPlays(clips.BlockSparks, "block_sparks");
            AssertPlaysSpell(clips.ParrySparks, "parry_sparks");
            Assert.That(clips.Blood, Has.Length.EqualTo(2));
            AssertPlays(clips.Blood[0], "blood_0");
            AssertPlays(clips.Blood[1], "blood_1");
            AssertPlays(clips.BloodCrit, "blood_crit");
            AssertPlays(clips.Dust, "dust");
            AssertStands(clips.Heal, "heal_parts");
            AssertStands(clips.Mana, "mana_gained_parts");
            AssertPlays(clips.Rise, "rise");
            Assert.That(clips.ChargeStreaks, Has.Length.EqualTo(SkillAsset.DrawnConeWays));
            for (int way = 0; way < clips.ChargeStreaks.Length; way++)
            {
                AssertPlays(clips.ChargeStreaks[way], $"charge_streak_{way}");
            }

            AssertPlays(clips.PushDust, "push_dust");
        }

        /// <summary>Every shipped damage and healing over time shows itself; only it has a clip, for only it ticks.</summary>
        [Test]
        public void DamageOverTime_NamesItsOwnClip()
        {
            bool Hits(EffectAsset effect) => effect.HitAttackPercent > 0 || effect.HitMagicAttackPercent > 0;

            var effects = new ShippedContent().LoadCatalog().Assets.OfType<EffectAsset>().ToList();
            Assert.That(effects.Where(effect => effect.TickClip.Frames.Length > 0), Is.EquivalentTo(effects.Where(Hits)));
            AssertPlays(effects.Single(effect => effect.name == "poison").TickClip, "poison");
            AssertPlays(effects.Single(effect => effect.name == "bleeding").TickClip, "bleeding");
            AssertPlaysSpell(effects.Single(effect => effect.name == "burning").TickClip, "burning");
            AssertPlaysSpell(effects.Single(effect => effect.name == "renewal_fx").TickClip, "renewal_tick");
            foreach (var effect in effects.Where(Hits))
            {
                Assert.That(effect.TickClip.IsComplete, Is.True, effect.name);
            }
        }

        /// <summary>The Cleric's effects alone light up whom they land on.</summary>
        [Test]
        public void Landings_TheirOwnLights()
        {
            var lights = new ShippedContent().LoadCatalog().Assets.OfType<EffectAsset>().Where(effect => !effect.LandingClip.IsEmpty).ToDictionary(effect => effect.name, effect => effect.LandingClip);

            Assert.That(lights.Keys, Is.EquivalentTo(new[] { "renewal_fx", "war_blessing_fx", "guard_blessing_fx" }));
            AssertStands(lights["renewal_fx"], "renewal_begins_parts");
            AssertStands(lights["war_blessing_fx"], "war_blessing_parts");
            AssertStands(lights["guard_blessing_fx"], "guard_blessing_parts");
        }

        /// <summary>The circle of a light on a unit lies on the ground under it, what climbs goes behind and before its body.</summary>
        [Test]
        public void LightsOnAUnit_CircleOnTheGround_StripsBehindAndBeforeTheBody()
        {
            var clips = new ShippedPresentation().LoadConfig().HitEffects;
            var lights = new ShippedContent().LoadCatalog().Assets.OfType<EffectAsset>().Where(effect => !effect.LandingClip.IsEmpty).Select(effect => effect.LandingClip).Append(clips.Heal).Append(clips.Mana);
            foreach (var light in lights)
            {
                Assert.That(light.IsComplete, Is.True);
                Assert.That(light.Ground, Is.Not.Empty, "the circle");
                Assert.That(light.Strips.Select(strip => strip.Place > 0f), Is.EqualTo(new[] { true, false }), light.Ground[0].name);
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

            Assert.That(skills.Where(skill => !skill.AreaClip.IsEmpty), Is.EquivalentTo(round));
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

            AssertStands(skills.Single(skill => skill.name == "blade_storm").AreaClip, "blade_storm_ring_parts");
            AssertStands(skills.Single(skill => skill.name == "power_shot").AreaClip, "arrow_burst_parts");
            AssertStands(skills.Single(skill => skill.name == "fireball").AreaClip, "fire_burst_parts");
            AssertLies(skills.Single(skill => skill.name == "taunt").AreaClip, "taunt_wave");
            AssertLies(skills.Single(skill => skill.name == "force_wave").AreaClip, "force_wave_ring");
            AssertStands(skills.Single(skill => skill.name == "rain_of_arrows").AreaClip, "arrow_rain_parts");
            AssertStands(skills.Single(skill => skill.name == "bursting_arrow").AreaClip, "arcane_burst_parts");
            AssertStands(skills.Single(skill => skill.name == "ring_of_frost").AreaClip, "ring_of_frost_parts");
            AssertStands(skills.Single(skill => skill.name == "meteor").AreaClip, "meteor_burst_parts");
            foreach (string name in new[] { "cleave", "wide_sweep", "bear_swipe" })
            {
                var sweep = skills.Single(skill => skill.name == name).ConeClips;
                for (int way = 0; way < sweep.Length; way++)
                {
                    AssertStands(sweep[way], $"{name}_{way}_parts");
                }
            }
        }

        /// <summary>The taunt's and the force wave's run over the floor; the rings, sweeps and bursts stand among the fighters.</summary>
        [Test]
        public void Waves_OnTheGround_NoOther()
        {
            var areas = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Where(skill => !skill.AreaClip.IsEmpty || skill.ConeClips.Length > 0);
            Assert.That(areas.Where(skill => skill.ConeClips.Append(skill.AreaClip).All(clip => clip.Strips.Length == 0)).Select(skill => skill.name), Is.EquivalentTo(new[] { "taunt", "force_wave" }));
        }

        /// <summary>
        /// Every spell of the mage and the Cleric is born in front of it, where the art says; Spark and an ice spike break up on
        /// whom they hit, and Rend tears a wound.
        /// </summary>
        [Test]
        public void Spells_CastAndHitClips()
        {
            var sheets = new Dictionary<string, string>
            {
                ["spark"] = "cast_spark",
                ["fireball"] = "cast_fireball",
                ["force_wave"] = "cast_force",
                ["ring_of_frost"] = "cast_ice",
                ["ice_spikes"] = "cast_ice",
                ["meteor"] = "cast_meteor",
                ["holy_bolt"] = "cast_bolt",
                ["mana_transfer"] = "cast_mana",
                ["heal"] = "cast_light",
                ["resurrection"] = "cast_light",
                ["renewal"] = "cast_light",
                ["group_heal"] = "cast_light",
                ["war_blessing"] = "cast_light",
                ["guard_blessing"] = "cast_light",
            };
            var manifest = SpellsManifest();
            var skills = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().ToList();
            var casts = skills.Where(skill => skill.CastClip.Length > 0).ToDictionary(skill => skill.name, skill => skill.CastClip);
            Assert.That(casts.Keys, Is.EquivalentTo(sheets.Keys));
            foreach (var (skill, sheet) in sheets)
            {
                Assert.That(casts[skill], Is.EqualTo(FramesOf(sheet, Spells(manifest)[sheet]["strips"]!.Single()["frames"]!)), skill);
                Assert.That(manifest["byCast"]!.Select(name => (string?)name), Has.Member(sheet), "made to be shown by the share of the cast");
            }

            var hits = skills.Where(skill => skill.HitClip.Frames.Length > 0).ToDictionary(skill => skill.name, skill => skill.HitClip);
            Assert.That(hits.Keys, Is.EquivalentTo(new[] { "spark", "ice_spike", "rend" }));
            AssertPlaysSpell(hits["spark"], "spark_hit");
            AssertPlaysSpell(hits["ice_spike"], "ice_spike_hit");
            AssertPlaysSpell(hits["rend"], "rend_wound");

            var castAt = new Vector2((float)manifest["castAt"]![0]!, (float)manifest["castAt"]![1]!) / (float)manifest["pixelsPerUnit"]!;
            Assert.That(Vector2.Distance(new ShippedPresentation().LoadConfig().CastOffset, castAt), Is.LessThan(1e-4f));
        }

        /// <summary>The ground cracks under whom Crushing blow strikes, and under no other skill's hit.</summary>
        [Test]
        public void CrushingBlow_StruckClip()
        {
            var striking = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Where(skill => !skill.StruckClip.IsEmpty).ToList();

            Assert.That(striking.Select(skill => skill.name), Is.EqualTo(new[] { "whirlwind" }));
            AssertStands(striking[0].StruckClip, "crushed_ground_parts");
        }

        /// <summary>The ice spikes alone wait over a head, where the art says, and grow there.</summary>
        [Test]
        public void IceSpikes_WaitingShots()
        {
            var manifest = SpellsManifest();
            var effect = new ShippedContent().LoadCatalog().Assets.OfType<EffectAsset>().Single(asset => asset.WaitingShots.Length > 0);
            Assert.That(effect.name, Is.EqualTo("ice_spikes_fx"));
            var places = manifest["spikesAt"]!.Select(place => new Vector2((float)place[0]!, (float)place[1]!) / (float)manifest["pixelsPerUnit"]!).ToArray();
            Assert.That(effect.WaitingShots, Has.Length.EqualTo(places.Length));
            for (int i = 0; i < places.Length; i++)
            {
                AssertPlaysSpell(effect.WaitingShots[i].Clip, $"ice_spike_{i}");
                Assert.That(Vector2.Distance(effect.WaitingShots[i].Offset, places[i]), Is.LessThan(1e-4f), $"spike {i}");
            }
        }

        /// <summary>Meteor alone falls from above, onto the circle its cast draws.</summary>
        [Test]
        public void Meteor_CircleAndFallClips()
        {
            const string circle = "meteor_circle";
            var manifest = SpellsManifest();
            var falling = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(skill => skill.CastCircle.Length > 0 || skill.FallClip.Frames.Length > 0);

            Assert.That(falling.name, Is.EqualTo("meteor"));
            Assert.That(falling.CastCircle, Is.EqualTo(FramesOf(circle, Spells(manifest)[circle]["ground"]!)));
            Assert.That(manifest["byCast"]!.Select(name => (string?)name), Has.Member(circle), "made to be shown by the share of the cast");
            AssertPlaysSpell(falling.FallClip, "meteor_fall");
        }

        /// <summary>The clip is a whole effect cut into strips: its ground part, and each strip's frames at its place.</summary>
        private void AssertStands(AreaClip clip, string name)
        {
            var manifest = SpellsManifest();
            var effect = Spells(manifest)[name];
            Assert.That(clip.FramesPerSecond, Is.EqualTo((float)effect["framesPerSecond"]!), name);
            Assert.That(clip.Ground, Is.EqualTo(effect["ground"] is { } ground ? FramesOf(name, ground) : new List<Sprite>()), name);
            var strips = effect["strips"]!.ToList();
            Assert.That(clip.Strips, Has.Length.EqualTo(strips.Count), name);
            for (int i = 0; i < strips.Count; i++)
            {
                Assert.That(clip.Strips[i].Place, Is.EqualTo((float)strips[i]["place"]! / (float)manifest["pixelsPerUnit"]!).Within(1e-5f), $"{name} {i}");
                Assert.That(clip.Strips[i].Frames, Is.EqualTo(FramesOf(name, strips[i]["frames"]!)), $"{name} {i}");
            }
        }

        /// <summary>The clip is a whole effect of the spells' manifest that is one piece.</summary>
        private void AssertPlaysSpell(SpriteClip clip, string name)
        {
            var effect = Spells(SpellsManifest())[name];
            Assert.That(clip.FramesPerSecond, Is.EqualTo((float)effect["framesPerSecond"]!), name);
            Assert.That(clip.Frames, Is.EqualTo(FramesOf(name, effect["strips"]!.Single()["frames"]!)), name);
        }

        private void AssertLies(AreaClip clip, string name)
        {
            Assert.That(clip.Strips, Is.Empty, name);
            AssertPlays(new SpriteClip { Frames = clip.Ground, FramesPerSecond = clip.FramesPerSecond }, name);
        }

        private List<Sprite> FramesOf(string name, JToken frames)
        {
            var sprites = Sprites(name);
            var entries = Spells(SpellsManifest())[name]["sprites"]!;
            return frames.Select(frame => sprites[(string)entries[(int)frame]!["name"]!]).ToList();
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
