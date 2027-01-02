using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Content
{
    /// <summary>
    /// What people are drawn with, both bodies, the hair and beards, every item that is worn or held and the villagers' clothes, is
    /// cut and put together as people.manifest.json says, set by set.
    /// </summary>
    public sealed class PeopleLooksTests
    {
        private const string Folder = "Assets/_Pit/Art/People/";
        private const string Idle = "idle";
        private const string Ready = "ready";
        private const string Walk = "walk";
        private const string Die = "die";
        private const string Block = "block";

        private readonly Dictionary<string, WeaponSet> _sets = new Dictionary<string, WeaponSet>
        {
            ["one_handed"] = WeaponSet.OneHanded, ["dual"] = WeaponSet.Dual, ["two_handed"] = WeaponSet.TwoHanded, ["spear"] = WeaponSet.Spear,
            ["spear_shield"] = WeaponSet.SpearShield, ["bow"] = WeaponSet.Bow, ["staff"] = WeaponSet.Staff,
        };

        private readonly Dictionary<string, SwingMotion> _motions = new Dictionary<string, SwingMotion>
        {
            ["attack"] = SwingMotion.Strike, ["cast"] = SwingMotion.Cast, ["sweep"] = SwingMotion.Sweep, ["spin"] = SwingMotion.Spin, ["heavy"] = SwingMotion.Heavy,
            ["double"] = SwingMotion.Double, ["power_shot"] = SwingMotion.PowerShot, ["shout"] = SwingMotion.Shout,
            ["thrust"] = SwingMotion.Thrust, ["bash"] = SwingMotion.Bash,
        };

        private JObject _manifest = null!;
        private List<ScriptableObject> _assets = null!;
        private AppearanceAsset _appearance = null!;

        [SetUp]
        public void Load()
        {
            _manifest = JObject.Parse(File.ReadAllText(Folder + "people.manifest.json"));
            _assets = new ShippedContent().LoadCatalog().Assets;
            _appearance = _assets.OfType<AppearanceAsset>().Single();
        }

        /// <summary>Every sheet of the folder: its sprites' names, places, pivots (outside the sprite too) and size, its pixels as drawn.</summary>
        [Test]
        public void Sheets_CutAsTheManifestSays()
        {
            var sheets = ((JObject)_manifest["sheets"]!).Properties().ToArray();
            Assert.That(sheets.Select(sheet => Folder + sheet.Name + ".png"), Is.EquivalentTo(Directory.GetFiles(Folder, "*.png").Select(path => path.Replace('\\', '/'))), "every picture has its sheet");
            foreach (var sheet in sheets)
            {
                string path = Folder + sheet.Name + ".png";
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(sprite => sprite.name);
                var entries = sheet.Value["sprites"]!;
                Assert.That(sprites.Keys, Is.EquivalentTo(entries.Select(entry => (string?)entry["name"])), sheet.Name);
                foreach (var entry in entries)
                {
                    var sprite = sprites[(string)entry["name"]!];
                    var rect = entry["rect"]!.Select(value => (float)value).ToArray();
                    var pivot = entry["pivot"]!.Select(value => (float)value).ToArray();
                    Assert.That(sprite.rect, Is.EqualTo(new Rect(rect[0], rect[1], rect[2], rect[3])), sprite.name);
                    Assert.That(Vector2.Distance(sprite.pivot, new Vector2(pivot[0], pivot[1])), Is.LessThan(1e-2f), sprite.name);
                    Assert.That(sprite.pixelsPerUnit, Is.EqualTo((float)_manifest["pixelsPerUnit"]!), sprite.name);
                }

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
            }
        }

        [Test]
        public void Bodies_TheManifestsClipsAndHitFrames()
        {
            foreach (var (type, body) in new[] { ("Male", _appearance.MaleBody), ("Female", _appearance.FemaleBody) })
            {
                string sheet = (string)_manifest["appearance"]!["bodies"]![type]!;
                Assert.That(body.Sets.Select(entry => entry.Set), Is.EqualTo(_sets.Values), sheet);
                foreach (var (name, set) in _sets)
                {
                    AssertBody(sheet, name, body.Of(set)!);
                }
            }
        }

        /// <summary>
        /// The spear is thrust and swept with a shield beside it or without; whoever holds a shield blocks with it, and only beside a
        /// spear it is a weapon. Two swords have the clip too: their parry.
        /// </summary>
        [TestCase(WeaponSet.Spear, true, false, false)]
        [TestCase(WeaponSet.SpearShield, true, true, true)]
        [TestCase(WeaponSet.OneHanded, false, false, true)]
        [TestCase(WeaponSet.Dual, false, false, true)]
        [TestCase(WeaponSet.TwoHanded, false, false, false)]
        [TestCase(WeaponSet.Bow, false, false, false)]
        [TestCase(WeaponSet.Staff, false, false, false)]
        public void Bodies_ThrustBashAndBlock_InTheirSetsAlone(WeaponSet set, bool thrusts, bool bashes, bool blocks)
        {
            foreach (var body in new[] { _appearance.MaleBody, _appearance.FemaleBody })
            {
                var look = body.Of(set);
                Assert.That(look, Is.Not.Null);
                Assert.That((look!.SwingOf(SwingMotion.Thrust) != null, look.SwingOf(SwingMotion.Bash) != null, look.Block.IsComplete), Is.EqualTo((thrusts, bashes, blocks)));
                if (thrusts)
                {
                    Assert.That(look.SwingOf(SwingMotion.Sweep), Is.Not.Null, "a wide sweep too");
                }
            }
        }

        /// <summary>A character without an appearance (an old save's) is drawn with its class's look: the male body with a one-handed weapon.</summary>
        [Test]
        public void Classes_TheMaleBodyWithAOneHandedWeapon()
        {
            var body = _appearance.MaleBody.Of(WeaponSet.OneHanded)!;
            var classes = _assets.OfType<ClassAsset>().ToList();
            Assert.That(classes, Is.Not.Empty);
            foreach (var characterClass in classes)
            {
                AssertBody((string)_manifest["appearance"]!["bodies"]!["Male"]!, "one_handed", characterClass.Look);
                Assert.That((characterClass.Look.Frame, characterClass.Look.ShadowWidth), Is.EqualTo((body.Frame, body.ShadowWidth)), characterClass.name);
            }
        }

        [Test]
        public void HairAndBeards_TheManifestsSheets_InEverySet()
        {
            var lists = new[] { (_appearance.MaleHairstyles, "maleHairstyles"), (_appearance.FemaleHairstyles, "femaleHairstyles"), (_appearance.Beards, "beards") };
            foreach (var (options, list) in lists)
            {
                Assert.That(options.Select(option => option.Key), Is.EqualTo(_manifest["appearance"]![list]!.Select(key => (string?)key)), list);
                foreach (var option in options)
                {
                    AssertGear(option.Key, option.Look, _sets.Values);
                }
            }
        }

        /// <summary>
        /// Every shipped main-slot item has the sheets the manifest names for it, in its own colors: a weapon in the sets it is held
        /// in, all else in each. Only a weapon that a shipped passive lets pair has one for the off hand and the set of a pair, and only
        /// a cloak one over the body.
        /// </summary>
        [Test]
        public void Items_TheManifestsSheets_InTheSetsTheyAreHeldIn()
        {
            var items = _assets.OfType<ItemAsset>().Where(item => default(EquipmentFit).IsMain(item.Equipment)).ToList();
            Assert.That(items.Select(item => item.name), Is.EquivalentTo(((JObject)_manifest["items"]!).Properties().Select(entry => entry.Name)));
            var paired = _assets.OfType<SkillAsset>().Aggregate(WeaponType.None, (types, skill) => types | skill.PairedWeapons);
            Assert.That(items.Where(item => item.Equipment == EquipmentType.OneHandedWeapon).Select(item => (item.Weapon & paired) != WeaponType.None), Has.Member(true).And.Member(false), "precondition: weapons that pair and weapons that don't");
            foreach (var item in items)
            {
                var sheets = _manifest["items"]![item.name]!;
                bool isPaired = (item.Weapon & paired) != WeaponType.None;
                Assert.That((sheets["OffHand"] != null, sheets["Over"] != null), Is.EqualTo((isPaired, item.Equipment == EquipmentType.Cloak)), item.name);
                var held = item.Equipment switch
                {
                    EquipmentType.OneHandedWeapon => isPaired ? new[] { WeaponSet.OneHanded, WeaponSet.Dual } : new[] { WeaponSet.OneHanded },
                    EquipmentType.TwoHandedWeapon when item.Weapon is WeaponType.PhysicalBow or WeaponType.MagicBow => new[] { WeaponSet.Bow },
                    EquipmentType.TwoHandedWeapon when item.Weapon == WeaponType.Spear => new[] { WeaponSet.Spear, WeaponSet.SpearShield },
                    EquipmentType.TwoHandedWeapon => new[] { item.Weapon == WeaponType.TwoHandedStaff ? WeaponSet.Staff : WeaponSet.TwoHanded },
                    EquipmentType.Shield => new[] { WeaponSet.OneHanded, WeaponSet.SpearShield },
                    _ => _sets.Values.ToArray(),
                };
                foreach (var (kind, gear) in new[] { ("Worn", item.Look.Worn), ("OffHand", item.Look.OffHand), ("Over", item.Look.Over) })
                {
                    AssertGear((string?)sheets[kind], gear, held);
                }

                Assert.That(item.Look.Tint, Is.EqualTo(Color.white), $"{item.name}: drawn in its own colors");
            }
        }

        /// <summary>Which villager wears what: VillagerContentTests.</summary>
        [Test]
        public void VillagersClothes_StandAndWalkOnly()
        {
            var pieces = new ShippedHub().Asset().Villagers.SelectMany(villager => villager.Outfit).ToList();
            Assert.That(pieces, Is.Not.Empty);
            foreach (var piece in pieces)
            {
                string sheet = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(piece.Look.Worn.Of(WeaponSet.OneHanded)!.Idle.Frames[0]));
                AssertGear(sheet, piece.Look.Worn, new[] { WeaponSet.OneHanded });
                Assert.That(piece.Look.OffHand.IsEmpty && piece.Look.Over.IsEmpty, Is.True, sheet);
            }
        }

        /// <summary>Whatever a character of any body wears and holds fits it in every set it can be held in.</summary>
        [Test]
        public void EverythingWorn_FitsBothBodies()
        {
            var gear = _assets.OfType<ItemAsset>().SelectMany(item => new[] { (item.name, item.Look.Worn), (item.name, item.Look.OffHand), (item.name, item.Look.Over) })
                .Concat(_appearance.MaleHairstyles.Concat(_appearance.FemaleHairstyles).Concat(_appearance.Beards).Select(option => (option.Key, option.Look))).ToList();
            foreach (var (name, sets) in gear)
            {
                foreach (var entry in sets.Sets)
                {
                    foreach (var body in new[] { _appearance.MaleBody, _appearance.FemaleBody })
                    {
                        Assert.That(entry.Clips.Misfits(body.Of(entry.Set)!), Is.Empty, $"{name} {entry.Set}");
                    }
                }
            }
        }

        /// <summary>
        /// Whatever is held and whatever is worn beside it, each piece of armor and each cloak, both its parts, is there in every clip of
        /// both bodies: none strikes where the body does something else, or stands idle where it blocks.
        /// </summary>
        [Test]
        public void EverythingWornOnTheBody_InEveryClipOfBothBodies()
        {
            var pieces = _assets.OfType<ItemAsset>().Where(item => default(EquipmentFit).IsMain(item.Equipment) && item.Equipment is not (EquipmentType.OneHandedWeapon or EquipmentType.TwoHandedWeapon or EquipmentType.Shield)).ToList();
            Assert.That(pieces.Select(item => item.Equipment).Distinct(), Is.EquivalentTo(new[] { EquipmentType.Helmet, EquipmentType.Armor, EquipmentType.Gloves, EquipmentType.Boots, EquipmentType.Cloak }), "precondition");
            foreach (var item in pieces)
            {
                foreach (var gear in item.Equipment == EquipmentType.Cloak ? new[] { item.Look.Worn, item.Look.Over } : new[] { item.Look.Worn })
                {
                    foreach (var body in _appearance.MaleBody.Sets.Concat(_appearance.FemaleBody.Sets))
                    {
                        string label = $"{item.name} {body.Set}";
                        var clips = gear.Of(body.Set);
                        Assert.That(clips, Is.Not.Null, label);
                        Assert.That((clips!.Ready.Frames.Length, clips.Block.Frames.Length), Is.EqualTo((body.Look.Ready.Frames.Length, body.Look.Block.Frames.Length)), label);
                        Assert.That(clips.Swings.Select(swing => swing.Motion), Is.EqualTo(body.Look.Swings.Select(swing => swing.Motion)), label);
                        Assert.That(clips.Misfits(body.Look), Is.Empty, label);
                    }
                }
            }
        }

        /// <summary>A bare body's sheet is neutral: its tint is the whole tone.</summary>
        [Test]
        public void SkinTones_TheManifestsColors()
        {
            var tones = (JObject)_manifest["appearance"]!["skinTones"]!;
            Assert.That(_appearance.SkinTones.Select(tone => tone.Key), Is.EqualTo(tones.Properties().Select(tone => tone.Name)));
            foreach (var tone in _appearance.SkinTones)
            {
                Color32 color = tone.Color;
                Assert.That(new int[] { color.r, color.g, color.b, color.a }, Is.EqualTo(tones[tone.Key]!.Select(value => (int)value).Append(255)), tone.Key);
            }
        }

        /// <summary>
        /// One frame for a person in every set: a click hits, a bar hangs and grass stands the same whatever is held. It goes from the
        /// lowest sole of idle and walk, so that a click on a foot hits, to two pixels over the tallest helmet, as the bandit's does.
        /// </summary>
        [Test]
        public void Frame_OneForEverySet_FromTheSolesToOverEveryHelmet()
        {
            var bodies = _appearance.MaleBody.Sets.Concat(_appearance.FemaleBody.Sets).Select(entry => entry.Look).ToList();
            var frame = bodies[0].Frame;
            Assert.That(bodies.Select(body => body.Frame), Is.All.EqualTo(frame));
            float pixel = 1f / (float)_manifest["pixelsPerUnit"]!;
            float lowestSole = bodies.SelectMany(body => body.Idle.Frames.Concat(body.Walk.Frames)).Min(sprite => -sprite.pivot.y / sprite.pixelsPerUnit);
            Assert.That(frame.yMin, Is.EqualTo(lowestSole).Within(1e-4f), "from the lowest sole");
            var helmets = _assets.OfType<ItemAsset>().Where(item => item.Equipment == EquipmentType.Helmet).Select(item => item.Look.Worn).ToList();
            Assert.That(helmets, Is.Not.Empty);
            float tallest = helmets.SelectMany(helmet => helmet.Sets).SelectMany(entry => entry.Clips.Idle.Frames).Max(sprite => (sprite.rect.height - sprite.pivot.y) / sprite.pixelsPerUnit);
            Assert.That(frame.yMax, Is.EqualTo(tallest + (2f * pixel)).Within(1e-4f), "over the tallest helmet");
        }

        /// <summary>The order the sheets are drawn for: what each hides of the one under it is left out of neither.</summary>
        [Test]
        public void LayerOrder_TheManifests()
        {
            Assert.That(new ShippedPresentation().LoadConfig().LayerOrder.Select(layer => layer.ToString()), Is.EqualTo(_manifest["layerOrder"]!.Select(layer => (string?)layer)));
        }

        private void AssertBody(string sheet, string set, BodyLook look)
        {
            AssertClips(sheet, set, look.Idle, look.Ready, look.Walk, look.Die, look.Block, look.Swings);
            foreach (var swing in look.Swings)
            {
                string clip = _motions.Single(motion => motion.Value == swing.Motion).Key;
                Assert.That(swing.HitFrames, Is.EqualTo(_manifest["hitFrames"]![set]![clip]!.Select(frame => (int)frame)), $"{sheet} {set} {clip}");
                Assert.That(swing.IsComplete, Is.True, $"{sheet} {set} {clip}: rising, inside the clip");
            }

            Assert.That(look.SwingOf(SwingMotion.Strike), Is.Not.Null, $"{sheet} {set}");
        }

        /// <param name="sheet">Null: there is none, and the gear has no clips.</param>
        private void AssertGear(string? sheet, GearSets gear, IEnumerable<WeaponSet> sets)
        {
            if (sheet == null)
            {
                Assert.That(gear.Sets, Is.Empty);
                return;
            }

            Assert.That(gear.Sets.Select(entry => entry.Set), Is.EqualTo(sets), sheet);
            foreach (var entry in gear.Sets)
            {
                var clips = entry.Clips;
                AssertClips(sheet, _sets.Single(set => set.Value == entry.Set).Key, clips.Idle, clips.Ready, clips.Walk, clips.Die, clips.Block, clips.Swings);
                Assert.That(clips.Swings.SelectMany(swing => swing.HitFrames), Is.Empty, $"{sheet}: the body's say when it lands");
            }
        }

        /// <summary>The clips are the sheet's sprites that the manifest numbers for them, at its frame rates; one it doesn't have is empty.</summary>
        private void AssertClips(string sheet, string set, SpriteClip idle, SpriteClip ready, SpriteClip walk, SpriteClip die, SpriteClip block, List<SwingClip> swings)
        {
            var entry = _manifest["sheets"]![sheet]!;
            var frames = (JObject)entry["frames"]![set]!;
            var clips = new List<(string Name, SpriteClip Clip)> { (Idle, idle), (Ready, ready), (Walk, walk), (Die, die), (Block, block) };
            Assert.That(swings.Select(swing => swing.Motion), Is.EqualTo(frames.Properties().Where(clip => _motions.ContainsKey(clip.Name)).Select(clip => _motions[clip.Name])), $"{sheet} {set}: each motion once");
            clips.AddRange(swings.Select(swing => (_motions.Single(motion => motion.Value == swing.Motion).Key, swing.Clip)));
            foreach (var (name, clip) in clips)
            {
                string label = $"{sheet} {set} {name}";
                var numbers = frames[name];
                if (numbers == null)
                {
                    Assert.That(clip.Frames, Is.Empty, label);
                    continue;
                }

                Assert.That(clip.Frames.Select(sprite => sprite.name), Is.EqualTo(numbers.Select(number => (string?)entry["sprites"]![(int)number]!["name"])), label);
                Assert.That(clip.Frames.Select(AssetDatabase.GetAssetPath), Is.All.EqualTo(Folder + sheet + ".png"), label);
                Assert.That(clip.Frames, Has.Length.EqualTo((int)_manifest["clips"]![set]![name]!), label);
                Assert.That(clip.FramesPerSecond, Is.EqualTo((float)_manifest["frameRates"]![set]![name]!), label);
            }
        }
    }
}
