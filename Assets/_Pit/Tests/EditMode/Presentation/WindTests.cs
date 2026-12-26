using System.Reflection;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The wind's own material and what each frame writes to it. How hard it blows: WindLevelTests. What it draws: PlantShaderTests (PlayMode).</summary>
    public sealed class WindTests
    {
        private const float FrameSeconds = 1f / 60f;
        private const float Tolerance = 1e-5f;

        private PresentationConfig _config = null!;
        private GameSettings _settings = null!;
        private Wind _wind = null!;

        [SetUp]
        public void CreateWind()
        {
            // A copy: the tests change its values.
            _config = Object.Instantiate(new ShippedPresentation().LoadConfig());
            _config.LightWindStrength = 0.5f;
            _config.LightGustSpeed = 0.63f;
            _config.GustSize = new Vector2(1.25f, 0.75f);
            _config.StrongWindStrength = 1f;
            _config.StrongGustSpeed = 1.45f;
            _config.ChosenWindEase = 1.4f;
            _config.ChangingWindEase = 0.1f;
            _config.LightSpellSecondsMin = 20f;
            _config.LightSpellSecondsMax = 30f;
            _config.StrongSpellSecondsMin = 10f;
            _config.StrongSpellSecondsMax = 15f;
            _config.MaxWindStep = 0.1f;
            // One strength, until a test chooses another.
            _settings = TestSettings.Make();
            _settings.Wind = WindChoice.Light;
            _wind = CreateWindOf(_settings);
        }

        [TearDown]
        public void DisposeWind()
        {
            _wind.Dispose();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void PlantMaterial_IsACopy()
        {
            Assert.That(_wind.PlantMaterial, Is.Not.SameAs(_config.PlantMaterial), "play never changes the asset");
            Assert.That(_wind.PlantMaterial.shader, Is.SameAs(_config.PlantMaterial.shader));
            Assert.That(_wind.PlantMaterial.enableInstancing, Is.False);
        }

        [Test]
        public void Sync_MovesTheGusts()
        {
            _wind.Sync(0.05f);
            _wind.Sync(0.03f);

            Assert.That(Clock, Is.EqualTo(0.08f).Within(Tolerance));
            Assert.That(Flow, Is.EqualTo(0.08f * _config.LightGustSpeed).Within(Tolerance));
            Assert.That(Strength, Is.EqualTo(_config.LightWindStrength));
            var gustSize = _wind.PlantMaterial.GetVector("_WindGustSize");
            Assert.That(new Vector2(gustSize.x, gustSize.y), Is.EqualTo(_config.GustSize));
        }

        /// <summary>Another level: however far the gusts have come, they go on from there at the speed the level has now.</summary>
        [Test]
        public void ChoiceAfterAWhile_TheGustsDoNotJump()
        {
            SyncFor(100f);
            _settings.Wind = WindChoice.Strong;
            float speed = _config.LightGustSpeed;
            for (int frame = 0; frame < 60; frame++)
            {
                float flow = Flow;
                _wind.Sync(FrameSeconds);
                float now = (Flow - flow) / FrameSeconds;
                Assert.That(now, Is.InRange(speed - 0.01f, speed + 0.05f), $"tiles per second in frame {frame}");
                speed = now;
            }

            Assert.That(speed, Is.EqualTo(_config.StrongGustSpeed).Within(0.01f));
            Assert.That(Strength, Is.EqualTo(_config.StrongWindStrength), "written to the material");
        }

        /// <summary>In the strong wind too the gusts start their way again without a jump.</summary>
        [Test]
        public void StrongWind_FlowWrapsWithoutAJump()
        {
            Recreate(WindChoice.Strong);
            bool hasWrapped = false;
            // A little more than one period.
            for (int i = 0; i < _wind.FlowPeriod / _config.StrongGustSpeed / 0.1 + 10; i++)
            {
                float before = Flow;
                _wind.Sync(0.1f);
                hasWrapped |= Flow < before;
                Assert.That(Mathf.Repeat(Flow - before, (float)_wind.FlowPeriod), Is.EqualTo(0.145f).Within(1e-3f));
            }

            Assert.That(hasWrapped, Is.True, "precondition");
        }

        /// <summary>Hours in one frame are one step of the wind: a spell goes on where it was.</summary>
        [Test]
        public void Changing_AHitchSkipsNoSpell()
        {
            Recreate(WindChoice.Changing);
            float undisturbed = SecondsOfTheFirstSpell();
            Recreate(WindChoice.Changing);

            _wind.Sync(3600f);

            Assert.That(Strength, Is.EqualTo(_config.LightWindStrength), "still the first, light spell");
            Assert.That(_config.MaxWindStep + SecondsOfTheFirstSpell(), Is.EqualTo(undisturbed).Within(0.05f), "as long as without the hitch");
        }

        /// <summary>A hitch, or the window back after hours: the plants go on from where they were.</summary>
        [Test]
        public void LongFrame_MovesAtMostMaxWindStep()
        {
            _wind.Sync(3600f);

            Assert.That(Clock, Is.EqualTo(_config.MaxWindStep).Within(Tolerance));
            Assert.That(Flow, Is.EqualTo(_config.MaxWindStep * _config.LightGustSpeed).Within(Tolerance));
        }

        /// <summary>A day's clock in a float would move by whole 1/128 of a second: the material gets it wrapped.</summary>
        [Test]
        public void AfterADay_AFrameStillMovesTheClock()
        {
            _config.MaxWindStep = 3600f;
            for (int hour = 0; hour < 24; hour++)
            {
                _wind.Sync(3600f);
            }

            for (int frame = 0; frame < 10; frame++)
            {
                float clock = Clock;
                float flow = Flow;

                _wind.Sync(FrameSeconds);

                Assert.That(Clock - clock, Is.EqualTo(FrameSeconds).Within(10).Percent, $"the clock in frame {frame}");
                Assert.That(Flow - flow, Is.EqualTo(FrameSeconds * _config.LightGustSpeed).Within(10).Percent, $"the gusts in frame {frame}");
            }
        }

        /// <summary>What is past the end of the pattern stays, so the frame that wraps is as long as any other.</summary>
        [Test]
        public void Wrap_KeepsTheRemainder()
        {
            _config.MaxWindStep = 1000f;
            _config.LightGustSpeed = 10f;

            _wind.Sync((float)_wind.ClockPeriod + 0.5f);
            Assert.That(Clock, Is.EqualTo(0.5f).Within(Tolerance));

            _wind.Dispose();
            _wind = CreateWindOf(_settings);
            _wind.Sync((float)(_wind.FlowPeriod / _config.LightGustSpeed) + 0.5f);
            Assert.That(Flow, Is.EqualTo(5f).Within(1e-4f));
        }

        /// <summary>A ring that outlasted its round would vanish when the next one begins; without a round the shader has nothing to count.</summary>
        [TestCase(26, 5f, 26, 26)]
        [TestCase(13, 2.4f, 13, 0)]
        [TestCase(0, 5f, 1, 0)]
        public void WaterRings_NoLongerThanTheirRound(int rounds, float seconds, int keptRounds, int cutToRoundsOf)
        {
            _config.WaterRings.Rounds = rounds;
            _config.WaterRings.Seconds = seconds;

            Validate();

            Assert.That(_config.WaterRings.Rounds, Is.EqualTo(keptRounds));
            float expected = cutToRoundsOf > 0 ? (float)(Wind.ClockSeconds / cutToRoundsOf) : seconds;
            Assert.That(_config.WaterRings.Seconds, Is.EqualTo(expected).Within(1e-5f));
        }

        /// <summary>A gust size typed over in play passes through 0: it is lifted, and the wind goes on when it is whole again.</summary>
        [Test]
        public void GustSizeThroughZero_TheWindStaysFinite()
        {
            _wind.Sync(FrameSeconds);

            _config.GustSize = Vector2.zero;
            Validate();
            Assert.That(_config.GustSize.x, Is.GreaterThan(0f));
            Assert.That(_config.GustSize.y, Is.GreaterThan(0f));
            _wind.Sync(FrameSeconds);
            Assert.That(float.IsFinite(Flow), Is.True, $"at the least size: {Flow}");

            _config.GustSize = new Vector2(1.5f, 0.95f);
            Validate();
            Assert.That(_config.GustSize, Is.EqualTo(new Vector2(1.5f, 0.95f)), "a sane size is kept");
            float flow = Flow;
            _wind.Sync(FrameSeconds);
            Assert.That(Flow - flow, Is.EqualTo(FrameSeconds * _config.LightGustSpeed).Within(Tolerance), "the gusts go on");
        }

        [Test]
        public void SteadyFrame_NoAllocation()
        {
            var material = _wind.CreateMaterial(AssetDatabase.LoadAssetAtPath<MapTile>(PlaceholderTiles.Folder + "grass_tuft_a_tile.asset").sprite);
            _wind.Sync(FrameSeconds);

            using var maps = new TestMaps();
            _wind.CreateWaterMaterial(maps.CreateWaterLook("pond"), Texture2D.blackTexture, Vector4.one);
            _wind.Sync(FrameSeconds);

            Assert.That(() => _wind.Sync(FrameSeconds), Is.Not.AllocatingGCMemory());
            _settings.Wind = WindChoice.Changing;
            Assert.That(() => SyncFor(60f), Is.Not.AllocatingGCMemory(), "through a choice and spells");
            Assert.That(material.GetFloat("_WindTime"), Is.EqualTo(Clock), "with a second material");
        }

        [Test]
        public void Dispose_DestroysIt()
        {
            var material = _wind.CreateMaterial(AssetDatabase.LoadAssetAtPath<MapTile>(PlaceholderTiles.Folder + "grass_tuft_a_tile.asset").sprite);

            _wind.Dispose();

            Assert.That(_wind.PlantMaterial == null, Is.True);
            Assert.That(material == null, Is.True, "what nobody released goes too");
            Assert.DoesNotThrow(() => _wind.Release(material!), "the map view may go after the wind");
            Assert.That(_config.PlantMaterial != null, Is.True, "the asset stays");
        }

        /// <summary>For many quads of one sprite in one mesh: the shader needs the sprite's texture, mask, size and pivot from the material.</summary>
        [Test]
        public void CreateMaterial_KnowsItsSprite()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<MapTile>(PlaceholderTiles.Folder + "grass_tuft_a_tile.asset").sprite;
            var material = _wind.CreateMaterial(sprite);

            Assert.That(material.shader, Is.SameAs(_config.PlantMaterial.shader));
            Assert.That(material.mainTexture, Is.SameAs(sprite.texture));
            Assert.That(material.GetTexture("_SwayMask"), Is.Not.Null);
            Assert.That(material.GetTexture("_SwayMask").name, Is.EqualTo("grass_tuft_a_sway"));
            // 64×44 pixels at 64 per unit, the pivot in the middle, 16 above the bottom.
            Assert.That(Vector4.Distance(material.GetVector("_SpriteFrame"), new Vector4(1f, 0.6875f, 0.5f, 0.25f)), Is.LessThan(Tolerance));
            Assert.That(_wind.PlantMaterial.GetVector("_SpriteFrame"), Is.EqualTo(Vector4.zero), "the plants on Walls and Decor have a matrix each");
        }

        /// <summary>The clumps' quads carry their own feet, so the material has no sprite's frame but the grass's switch, which is off on every other one.</summary>
        [Test]
        public void CreateGrassMaterial_IsTheOnlyOneWithGrass()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<MapTile>(PlaceholderTiles.Folder + "grass_tuft_a_tile.asset").sprite;
            var tuft = _wind.CreateMaterial(sprite);
            _wind.Sync(0.05f);

            var grass = _wind.CreateGrassMaterial(sprite.texture);

            Assert.That(grass.shader, Is.SameAs(_config.PlantMaterial.shader));
            Assert.That(grass.mainTexture, Is.SameAs(sprite.texture));
            Assert.That(grass.GetVector("_SpriteFrame"), Is.EqualTo(Vector4.zero));
            Assert.That(grass.GetFloat("_Grass"), Is.EqualTo(1f));
            Assert.That(grass.GetFloat("_GrassLean"), Is.EqualTo(_config.GrassLean));
            Assert.That(tuft.GetFloat("_Grass"), Is.Zero);
            Assert.That(_wind.PlantMaterial.GetFloat("_Grass"), Is.Zero);
            Assert.That(grass.GetFloat("_WindTime"), Is.EqualTo(_wind.PlantMaterial.GetFloat("_WindTime")), "at once");
            _wind.Sync(0.05f);
            Assert.That(grass.GetFloat("_WindTime"), Is.EqualTo(_wind.PlantMaterial.GetFloat("_WindTime")), "and blown on");

            _wind.Release(grass);

            Assert.That(grass == null, Is.True);
        }

        [Test]
        public void CreatedMaterial_BlownAsThePlants_UntilReleased()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<MapTile>(PlaceholderTiles.Folder + "grass_tuft_a_tile.asset").sprite;
            _wind.Sync(0.05f);
            var material = _wind.CreateMaterial(sprite);
            foreach (string value in new[] { "_WindStrength", "_WindTime", "_WindFlow" })
            {
                Assert.That(material.GetFloat(value), Is.EqualTo(_wind.PlantMaterial.GetFloat(value)), $"{value} at once");
            }

            _wind.Sync(0.03f);
            Assert.That(material.GetFloat("_WindTime"), Is.EqualTo(0.08f).Within(Tolerance));
            Assert.That(material.GetFloat("_WindFlow"), Is.EqualTo(Flow));
            Assert.That(material.GetVector("_WindGustSize"), Is.EqualTo(_wind.PlantMaterial.GetVector("_WindGustSize")));

            _wind.Release(material);
            Assert.That(material == null, Is.True, "destroyed");
            Assert.DoesNotThrow(() => _wind.Sync(0.03f), "no longer written to");
            Assert.That(_wind.PlantMaterial != null, Is.True);
        }

        /// <summary>A water's own colors, picture and place; its ripples are where those of its look are.</summary>
        [Test]
        public void CreateWaterMaterial_KnowsItsLookAndPicture()
        {
            using var maps = new TestMaps();
            var look = maps.CreateWaterLook("pond");
            var first = _wind.CreateWaterMaterial(look, Texture2D.blackTexture, new Vector4(3f, 4f, 0.5f, 0.25f));
            _wind.Sync(0.1f);

            var second = _wind.CreateWaterMaterial(look, Texture2D.whiteTexture, Vector4.one);

            Assert.That(first, Is.Not.SameAs(_config.WaterMaterial));
            Assert.That(first.shader, Is.SameAs(_config.WaterMaterial.shader));
            Assert.That(first.GetTexture("_Baked"), Is.SameAs(Texture2D.blackTexture));
            Assert.That(first.GetVector("_WaterCells"), Is.EqualTo(new Vector4(3f, 4f, 0.5f, 0.25f)));
            Assert.That(first.GetTexture("_BedTex"), Is.SameAs(_config.WaterMaterial.GetTexture("_BedTex")));
            for (int i = 0; i < WaterLook.ToneCount; i++)
            {
                // A material keeps a color in linear space and gives it back converted, off by a last digit; a conversion on one side
                // only would be off by a tenth and more. What reaches the screen: WaterShaderTests.DeepWater_OnlyTheLooksColors.
                Assert.That(Vector4.Distance(first.GetColor($"_Tone{i}"), look.Tones[i]), Is.LessThan(1e-5f), $"tone {i}");
            }

            Assert.That(first.GetFloat("_WaterPhase"), Is.GreaterThan(0f), "precondition");
            foreach (string value in new[] { "_WaterPhase", "_WindTime", "_WindStrength" })
            {
                Assert.That(second.GetFloat(value), Is.EqualTo(first.GetFloat(value)), $"{value} at once");
            }

            _wind.Release(first);
            _wind.Dispose();

            Assert.That(first == null, Is.True, "released");
            Assert.That(second == null, Is.True, "what nobody released goes with the wind");
            Assert.That(_config.WaterMaterial != null, Is.True, "the asset stays");
        }

        /// <summary>Another wind makes the ripples faster from where they are, each look's by its own speed; none stand in a calm.</summary>
        [Test]
        public void Ripples_NoJumpWhenTheWindChanges()
        {
            using var maps = new TestMaps();
            var slow = maps.CreateWaterLook("slow");
            var fast = maps.CreateWaterLook("fast");
            fast.RippleSpeed = 2f;
            Recreate(WindChoice.Calm);
            var slowWater = _wind.CreateWaterMaterial(slow, Texture2D.blackTexture, Vector4.one);
            var fastWater = _wind.CreateWaterMaterial(fast, Texture2D.blackTexture, Vector4.one);
            SyncFor(100f);
            Assert.That(slowWater.GetFloat("_WaterPhase"), Is.EqualTo(100f * _config.WaterCalmSpeed).Within(1).Percent, "a calm");
            _settings.Wind = WindChoice.Strong;
            float most = (_config.WaterCalmSpeed + _config.StrongWindStrength * _config.WaterWindSpeed) * FrameSeconds;
            for (int frame = 0; frame < 120; frame++)
            {
                float before = slowWater.GetFloat("_WaterPhase");
                float fastBefore = fastWater.GetFloat("_WaterPhase");

                _wind.Sync(FrameSeconds);

                float way = slowWater.GetFloat("_WaterPhase") - before;
                Assert.That(way, Is.InRange(0.9f * _config.WaterCalmSpeed * FrameSeconds, 1.05f * most), $"in frame {frame}");
                Assert.That(fastWater.GetFloat("_WaterPhase") - fastBefore, Is.EqualTo(2f * way).Within(1e-4f), $"the faster look in frame {frame}");
            }
        }

        private void Recreate(WindChoice choice)
        {
            _wind.Dispose();
            _settings.Wind = choice;
            _wind = CreateWindOf(_settings);
        }

        private void SyncFor(float seconds)
        {
            for (float time = 0f; time < seconds; time += 0.1f)
            {
                _wind.Sync(0.1f);
            }
        }

        /// <summary>Until the strength leaves the light wind's.</summary>
        private float SecondsOfTheFirstSpell()
        {
            int frames = 0;
            do
            {
                Assert.That(frames++ * FrameSeconds, Is.LessThan(_config.LightSpellSecondsMax + 1f), "the spell ends");
                _wind.Sync(FrameSeconds);
            }
            while (Strength == _config.LightWindStrength);

            return frames * FrameSeconds;
        }

        private Wind CreateWindOf(GameSettings settings)
        {
            return new Wind(_config, new WindLevel(_config, settings, 7), new ViewDestroyer());
        }

        private void Validate()
        {
            // Unity calls it when the inspector changes a value.
            typeof(PresentationConfig).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_config, null);
        }

        private float Clock => _wind.PlantMaterial.GetFloat("_WindTime");

        private float Flow => _wind.PlantMaterial.GetFloat("_WindFlow");

        private float Strength => _wind.PlantMaterial.GetFloat("_WindStrength");
    }
}
