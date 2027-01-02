using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The sheets of what feet do in the shallows are cut as their manifest says, the shipped config plays them whole, every shipped
    /// body's feet are under them, and in every shipped water they have the color of its shallows. The rest of the water's art:
    /// ShippedWaterTests and WaterShaderTests (PlayMode).
    /// </summary>
    public sealed class WadeArtImportTests
    {
        private const string Folder = "Assets/_Pit/Art/Water";
        // One of the 255 steps of a color's channel.
        private const float Step = 1f / 255f;

        private readonly string[] _sheets = { "water_feet", "water_ring", "water_feet_small", "water_ring_small", "water_feet_wide", "water_ring_wide", "water_splash", "water_splash_small" };
        // How many rows of a cloak's hem may lie over the water.
        private readonly Dictionary<string, int> _hemRows = new Dictionary<string, int> { ["cloth_cloak"] = 1, ["militia_cloak"] = 2, ["greywatch_cloak"] = 2 };
        private readonly Dictionary<string, Texture2D> _pictures = new Dictionary<string, Texture2D>();
        private readonly Dictionary<Sprite, HashSet<Vector2Int>> _pixels = new Dictionary<Sprite, HashSet<Vector2Int>>();
        private float _artPixelsPerUnit;

        [SetUp]
        public void ReadScale()
        {
            _artPixelsPerUnit = new ShippedPresentation().LoadConfig().ArtPixelsPerUnit;
        }

        [TearDown]
        public void DestroyPictures()
        {
            foreach (var picture in _pictures.Values)
            {
                Object.DestroyImmediate(picture);
            }

            _pictures.Clear();
            _pixels.Clear();
        }

        [Test]
        public void Sheets_CutAsTheManifestSays()
        {
            var manifest = Manifest();
            Assert.That(((JObject)manifest["sheets"]!).Properties().Select(sheet => sheet.Name), Is.EquivalentTo(_sheets));
            foreach (string name in _sheets)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(PathOf(name));
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(manifest["pixelsPerUnit"]!.Value<float>()), name);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), name);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), name);
                Assert.That(importer.mipmapEnabled, Is.False, name);
                var sheet = manifest["sheets"]![name]!;
                var pivot = new Vector2(sheet["pivot"]![0]!.Value<float>(), sheet["pivot"]![1]!.Value<float>());
                var sprites = Sprites(name);
                Assert.That(sprites, Has.Length.EqualTo(sheet["frames"]!.Count()), name);
                for (int i = 0; i < sprites.Length; i++)
                {
                    var frame = sheet["frames"]![i]!;
                    var rect = new Rect(frame["x"]!.Value<float>(), frame["y"]!.Value<float>(), frame["width"]!.Value<float>(), frame["height"]!.Value<float>());
                    Assert.That(sprites[i].rect, Is.EqualTo(rect), sprites[i].name);
                    Assert.That(Vector2.Distance(sprites[i].pivot, pivot * rect.size), Is.LessThan(1e-2f), sprites[i].name);
                }
            }
        }

        [Test]
        public void ConfigClips_WholeSheets()
        {
            var config = new ShippedPresentation().LoadConfig();
            var clips = new[] { config.Wade.Patch, config.Wade.Ring, config.SmallWade.Patch, config.SmallWade.Ring, config.WideWade.Patch, config.WideWade.Ring, config.Splash, config.SmallSplash };
            for (int i = 0; i < clips.Length; i++)
            {
                Assert.That(clips[i].Frames, Is.EqualTo(Sprites(_sheets[i])), _sheets[i]);
            }

            float drawnAt = Manifest()["framesPerSecond"]!.Value<float>();
            Assert.That((config.Splash.FramesPerSecond, config.SmallSplash.FramesPerSecond), Is.EqualTo((drawnAt, drawnAt)));
            Assert.That((config.Wade.IsComplete, config.SmallWade.IsComplete, config.WideWade.IsComplete), Is.EqualTo((true, true, true)));
        }

        /// <summary>
        /// Every shipped body, facing either way, idle, in every step of its walk and, a person's, in every frame of a swing and
        /// of the parry of two swords: all of it that is lower than the water comes is under its patch, whose streaks also reach
        /// below its soles; and the water leaves two thirds of it dry. Only in a swing and in that parry do the tips of the
        /// widest stances, one to three pixels, come out at the patch's sides,
        /// and of a cloak's hem in two steps of its walk a pixel, or three of the longer cloaks, which come a row lower. Beside the patch of the rats, of the rat
        /// king, of the boars and of the bandits a club, a bow, a muzzle or a tail may hang low over the water: they don't come down to the soles' two rows, as a foot
        /// there would (the far paws, which stand higher on the screen, are checked part by part in art/tests/test_water.py).
        /// The viper has no feet: it lies in the water, and a rat's patch hides the middle of it, so only what is farther aside than the patch stays dry.
        /// The spider steps wider than its patch and the pack leader stands wider, and both live where there is no water (<see cref="WiderThanItsPatch_WhereNoWaterIs"/>).
        /// </summary>
        [Test]
        public void ShippedLooks_FeetUnderTheirPatch()
        {
            var config = new ShippedPresentation().LoadConfig();
            var standers = new Standers(null!, null!, null!, config);
            foreach (var (name, mayHang, look, steady, walking, swinging) in Bodies())
            {
                var (halfWidth, isTall, soles) = standers.BodyOf(look);
                int lowest = -Mathf.RoundToInt(soles * config.ArtPixelsPerUnit);
                var wade = isTall ? config.Wade : halfWidth >= config.WideWadeFrom ? config.WideWade : config.SmallWade;
                var patches = wade.Patch.Frames.Select(PixelsOf).ToList();
                int depth = patches[0].Max(pixel => pixel.y) + 1;
                foreach (var patch in patches)
                {
                    Assert.That((patch.Max(pixel => pixel.y) + 1, patch.Any(pixel => pixel.y < 0)), Is.EqualTo((depth, true)), $"{name}: as deep in every frame, and past the soles");
                }

                // Under the patch in each of its frames, whichever way the body faces.
                var wet = patches[0].Where(pixel => patches.All(patch => patch.Contains(pixel) && patch.Contains(new Vector2Int(-1 - pixel.x, pixel.y)))).ToHashSet();
                // What the body hides in a frame is a clear pixel.
                foreach (var sprite in steady.Concat(walking).Concat(swinging).Distinct().Where(sprite => PixelsOf(sprite).Count > 0))
                {
                    var body = PixelsOf(sprite);
                    Assert.That(body.Min(pixel => pixel.y), Is.GreaterThanOrEqualTo(lowest), $"{sprite.name}: nothing under the soles");
                    bool isWalk = walking.Contains(sprite);
                    bool isSwing = !isWalk && !steady.Contains(sprite);
                    foreach (var pixel in body.Select(pixel => pixel - new Vector2Int(0, lowest)).Where(pixel => pixel.y < depth && !(isSwing && IsTip(pixel)) && !(isWalk && IsHem(sprite, pixel))))
                    {
                        Assert.That(wet.Contains(pixel) || (name == "viper" && IsBeside(pixel)) || (name == "spider" && isWalk && IsBeside(pixel)) || (name == "pack_leader" && IsBeside(pixel)) || (mayHang && IsHangingBeside(body, pixel)), Is.True, $"{sprite.name} at {pixel} is dry");
                    }
                }

                Assert.That(3 * depth, Is.LessThanOrEqualTo(PixelsOf(look.Idle.Frames[0]).Max(pixel => pixel.y) + 1 - lowest), $"{name} stays readable");

                // How far aside of its middle a person's patch covers both ways, and three pixels more.
                bool IsTip(Vector2Int pixel) => soles > 0f && Mathf.Max(pixel.x, -1 - pixel.x) is >= 14 and <= 16;

                // Farther aside than the patch in its row.
                bool IsBeside(Vector2Int pixel) => Mathf.Max(pixel.x, -1 - pixel.x) > wet.Where(covered => covered.y == pixel.y).Max(covered => covered.x);

                // Beside the patch, with nothing of the body under it at the soles.
                bool IsHangingBeside(HashSet<Vector2Int> body, Vector2Int pixel)
                {
                    return IsBeside(pixel) && !body.Contains(new Vector2Int(pixel.x, lowest)) && !body.Contains(new Vector2Int(pixel.x, lowest + 1));
                }

                // Blown back, at the water's edge: a corner right behind the patch, a pixel narrower in each row down.
                bool IsHem(Sprite sprite, Vector2Int pixel)
                {
                    int rows = _hemRows.SingleOrDefault(hem => sprite.name.StartsWith(hem.Key + "_")).Value;
                    int row = depth - pixel.y;
                    return row <= rows && pixel.x <= -15 && pixel.x >= -15 - (rows - row);
                }
            }
        }

        /// <summary>It is let off the patch for that (<see cref="ShippedLooks_FeetUnderTheirPatch"/>): in water its feet would show.</summary>
        [TestCase("spider")]
        [TestCase("pack_leader")]
        public void WiderThanItsPatch_WhereNoWaterIs(string enemy)
        {
            var homes = new ShippedContent().LoadCatalog().Assets.OfType<LocationAsset>().Where(location => location.SpawnZones.Exists(zone => zone.Enemy!.name == enemy)).ToList();
            Assert.That(homes, Is.Not.Empty, "precondition");
            foreach (var home in homes)
            {
                var ground = home.Map!.Ground;
                var water = new List<Vector3Int>();
                foreach (var cell in ground.cellBounds.allPositionsWithin)
                {
                    if (ground.GetTile(cell) is MapTile tile && tile.Water != WaterDepth.None)
                    {
                        water.Add(cell);
                    }
                }

                Assert.That(water, Is.Empty, home.name);
            }
        }

        /// <summary>Which patch each beast gets, by its shadow's width: the wide one hides the feet of the big ones, a rat's is enough for the small.</summary>
        [Test]
        public void ShippedBeasts_PatchOfTheirSize()
        {
            var config = new ShippedPresentation().LoadConfig();
            var beasts = Bodies().Where(body => body.Look.MeasuredFrame.yMax < config.GrassTallUnit).ToDictionary(body => body.Name, body => body.Look.ShadowWidth * 0.5f >= config.WideWadeFrom);

            Assert.That(beasts, Is.EquivalentTo(new Dictionary<string, bool>
            {
                ["rat"] = false, ["viper"] = false, ["fox"] = true, ["big_rat"] = true, ["wolf"] = true, ["rat_king"] = true,
                ["young_boar"] = false, ["wild_dog"] = true, ["boar"] = true, ["spider"] = true, ["bear"] = true,
            }));
        }

        /// <summary>
        /// The middle gray of each patch in its color, against the color of a ford of that look: its tone with each pixel of the bed's
        /// picture through it, mixed as the shader does. That the shallows have this tone: WaterShaderTests.
        /// </summary>
        [Test]
        public void ShippedWaters_PatchInTheColorOfTheirShallows()
        {
            var config = new ShippedPresentation().LoadConfig();
            var surface = new WaterSurface(config, new WaterCells(), null!, new ViewDestroyer());
            var bed = PictureAt(AssetDatabase.GetAssetPath(config.WaterMaterial.GetTexture("_BedTex"))).GetPixels();
            AssertNear(config.BedColor, new Color(bed.Average(color => color.r), bed.Average(color => color.g), bed.Average(color => color.b)), 1f, "BedColor");
            var looks = AssetDatabase.FindAssets("t:WaterLook", new[] { "Assets/_Pit/Content" }).Select(id => AssetDatabase.LoadAssetAtPath<WaterLook>(AssetDatabase.GUIDToAssetPath(id))).ToList();
            Assert.That(looks, Is.Not.Empty, "precondition");
            foreach (var look in looks)
            {
                var ford = MedianOf(bed.Select(color => Mixed(look.Tones[config.ShallowTone], color, look.Clearness)).ToList());
                foreach (string sheet in new[] { "water_feet", "water_feet_small", "water_feet_wide" })
                {
                    var gray = MedianOf(PictureAt(PathOf(sheet)).GetPixels().Where(color => color.a == 1f).ToList());
                    // The next tone is 5 steps away or more.
                    AssertNear(surface.ColorOfShallows(look) / config.WadeGray * gray, ford, 4f, $"{sheet} in {look.name}");
                }
            }
        }

        /// <summary>The bodies, the enemies' without their strikes, which leap out of the patch, humans with the boots, the cloak and the clothes on their legs too; what a hand holds may hang into the water. The parry of two swords steps as wide as a swing and counts as one.</summary>
        private List<(string Name, bool MayHang, BodyLook Look, List<Sprite> Steady, List<Sprite> Walking, List<Sprite> Swinging)> Bodies()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var bodies = new List<(string, bool, BodyLook, List<Sprite>, List<Sprite>, List<Sprite>)>();
            foreach (var enemy in assets.OfType<EnemyAsset>().Where(enemy => !enemy.IsDummy))
            {
                foreach (var look in enemy.AllLooks)
                {
                    bodies.Add((enemy.name, enemy.name is "rat" or "big_rat" or "rat_king" or "young_boar" or "boar" or "bandit" or "bandit_archer" or "looter", look, FramesOf(look.Idle, look.Ready, look.Block), FramesOf(look.Walk), new List<Sprite>()));
                }
            }

            var gear = assets.OfType<ItemAsset>().Where(item => item.Equipment is EquipmentType.Boots or EquipmentType.Cloak).Select(item => item.Look.Worn).Where(worn => !worn.IsEmpty).ToList();
            Assert.That(gear, Is.Not.Empty, "precondition: boots and cloaks");
            var appearance = assets.OfType<AppearanceAsset>().Single();
            foreach (var (name, sets) in new[] { ("man", appearance.MaleBody), ("woman", appearance.FemaleBody) })
            {
                foreach (var body in sets.Sets)
                {
                    var worn = gear.Select(clips => clips.Of(body.Set)!).ToList();
                    var look = body.Look;
                    var steady = FramesOf(look.Idle, look.Ready).Concat(worn.SelectMany(clips => FramesOf(clips.Idle, clips.Ready))).ToList();
                    var walking = FramesOf(look.Walk).Concat(worn.SelectMany(clips => FramesOf(clips.Walk))).ToList();
                    var swinging = SwingsOf(look.Swings).Concat(worn.SelectMany(clips => SwingsOf(clips.Swings))).ToList();
                    (body.Set == WeaponSet.Dual ? swinging : steady).AddRange(FramesOf(look.Block).Concat(worn.SelectMany(clips => FramesOf(clips.Block))));
                    bodies.Add(($"{name} {body.Set}", false, look, steady, walking, swinging));
                }
            }

            Assert.That(bodies, Has.Count.GreaterThan(5), "precondition");
            return bodies;
        }

        private List<Sprite> FramesOf(params SpriteClip[] clips) => clips.SelectMany(clip => clip.Frames).ToList();

        private List<Sprite> SwingsOf(List<SwingClip> swings) => FramesOf(swings.Select(swing => swing.Clip).ToArray());

        /// <summary>What a sprite draws, in art pixels from its pivot (up and to the right), as its picture's file has it.</summary>
        private HashSet<Vector2Int> PixelsOf(Sprite sprite)
        {
            if (_pixels.TryGetValue(sprite, out var pixels))
            {
                return pixels;
            }

            var picture = PictureAt(AssetDatabase.GetAssetPath(sprite));
            pixels = new HashSet<Vector2Int>();
            var frame = sprite.rect;
            var colors = picture.GetPixels((int)frame.x, (int)frame.y, (int)frame.width, (int)frame.height);
            float scale = _artPixelsPerUnit / sprite.pixelsPerUnit;
            for (int i = 0; i < colors.Length; i++)
            {
                if (colors[i].a > 0f)
                {
                    int width = (int)frame.width;
                    pixels.Add(new Vector2Int(Mathf.FloorToInt((i % width + 0.5f - sprite.pivot.x) * scale), Mathf.FloorToInt((i / width + 0.5f - sprite.pivot.y) * scale)));
                }
            }

            _pixels.Add(sprite, pixels);
            return pixels;
        }

        /// <summary>A picture as its file has it, readable.</summary>
        private Texture2D PictureAt(string path)
        {
            if (!_pictures.TryGetValue(path, out var picture))
            {
                picture = new Texture2D(2, 2);
                _pictures.Add(path, picture);
                Assert.That(picture.LoadImage(File.ReadAllBytes(path)), Is.True, path);
            }

            return picture;
        }

        /// <summary>The middle one of each channel.</summary>
        private Color MedianOf(IReadOnlyCollection<Color> colors)
        {
            int middle = colors.Count / 2;
            return new Color(colors.Select(color => color.r).OrderBy(value => value).ElementAt(middle), colors.Select(color => color.g).OrderBy(value => value).ElementAt(middle), colors.Select(color => color.b).OrderBy(value => value).ElementAt(middle));
        }

        /// <summary>Water.shader's mix of the bed into the water: in roots of the linear colors.</summary>
        private Color Mixed(Color water, Color bed, float clear)
        {
            return new Color(MixedChannel(water.r, bed.r, clear), MixedChannel(water.g, bed.g, clear), MixedChannel(water.b, bed.b, clear));
        }

        private float MixedChannel(float water, float bed, float clear)
        {
            float root = Mathf.Lerp(Mathf.Sqrt(Mathf.GammaToLinearSpace(water)), Mathf.Sqrt(Mathf.GammaToLinearSpace(bed)), clear);
            return Mathf.LinearToGammaSpace(root * root);
        }

        private void AssertNear(Color color, Color wanted, float steps, string message)
        {
            Assert.That(new[] { color.r, color.g, color.b }, Is.EqualTo(new[] { wanted.r, wanted.g, wanted.b }).Within(steps * Step), message);
        }

        private JObject Manifest()
        {
            return JObject.Parse(File.ReadAllText(Folder + "/water.manifest.json"));
        }

        /// <summary>In the sheet's order: from left to right.</summary>
        private Sprite[] Sprites(string sheet)
        {
            return AssetDatabase.LoadAllAssetsAtPath(PathOf(sheet)).OfType<Sprite>().OrderBy(sprite => sprite.rect.x).ToArray();
        }

        private string PathOf(string sheet)
        {
            return $"{Folder}/{sheet}.png";
        }
    }
}
