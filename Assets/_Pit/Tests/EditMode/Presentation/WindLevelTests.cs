using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>How hard the wind blows: the player's choice, the spells of a wind that changes by itself, and the way from one level to the next.</summary>
    public sealed class WindLevelTests
    {
        private const float FrameSeconds = 1f / 60f;
        private const float Tolerance = 1e-5f;
        private const float Light = 0.5f;
        private const float Strong = 1f;
        private const uint Seed = 7;

        private PresentationConfig _config = null!;
        private GameSettings _settings = null!;

        [SetUp]
        public void CreateConfig()
        {
            // A copy: the tests change its values.
            _config = Object.Instantiate(new ShippedPresentation().LoadConfig());
            _config.LightWindStrength = Light;
            _config.LightGustSpeed = 0.63f;
            _config.StrongWindStrength = Strong;
            _config.StrongGustSpeed = 1.45f;
            _config.ChosenWindEase = 1.4f;
            _config.ChangingWindEase = 0.1f;
            _config.LightSpellSecondsMin = 20f;
            _config.LightSpellSecondsMax = 30f;
            _config.StrongSpellSecondsMin = 10f;
            _config.StrongSpellSecondsMax = 15f;
            _settings = TestSettings.Make();
        }

        [TearDown]
        public void DestroyConfig()
        {
            Object.DestroyImmediate(_config);
        }

        /// <summary>The game starts in the wind that is set, with nothing to ease from.</summary>
        [TestCase(WindChoice.Changing, Light, 0.63f)]
        [TestCase(WindChoice.Calm, 0f, 0f)]
        [TestCase(WindChoice.Light, Light, 0.63f)]
        [TestCase(WindChoice.Strong, Strong, 1.45f)]
        public void Start_AtTheChosenLevel(WindChoice choice, float strength, float gustSpeed)
        {
            var level = Create(choice);

            Assert.That((level.Strength, (float)level.GustSpeed), Is.EqualTo((strength, gustSpeed)));
        }

        /// <summary>Another level chosen: the strength goes there at its rate and ends on it to the bit, and the gusts' speed arrives with it; neither jumps.</summary>
        [TestCase(WindChoice.Light, WindChoice.Strong, Strong, 1.45f)]
        [TestCase(WindChoice.Strong, WindChoice.Light, Light, 0.63f)]
        [TestCase(WindChoice.Strong, WindChoice.Calm, 0f, 0f)]
        [TestCase(WindChoice.Calm, WindChoice.Strong, Strong, 1.45f)]
        public void Choice_EasesToItsLevel_EndsExactlyOnIt(WindChoice from, WindChoice to, float strength, float gustSpeed)
        {
            var level = Create(from);
            float first = level.Strength;
            _settings.Wind = to;
            int frames = 0;
            while (level.Strength != strength)
            {
                Assert.That(frames++, Is.LessThan(60), "it arrives");
                float before = level.Strength;
                double speed = level.GustSpeed;
                level.Advance(FrameSeconds);
                Assert.That(Mathf.Abs(level.Strength - before), Is.LessThanOrEqualTo(_config.ChosenWindEase * FrameSeconds + Tolerance), $"the strength in frame {frames}");
                Assert.That(System.Math.Abs(level.GustSpeed - speed), Is.LessThan(0.05), $"the gusts' speed in frame {frames}");
            }

            Assert.That(frames, Is.EqualTo(Mathf.Abs(strength - first) / _config.ChosenWindEase / FrameSeconds).Within(1.01f), "at the rate");
            Assert.That((float)level.GustSpeed, Is.EqualTo(gustSpeed), "together");
            level.Advance(FrameSeconds);
            Assert.That(level.Strength, Is.EqualTo(strength), "and stays");
        }

        /// <summary>Light, strong, light and so on, each spell as long as the config allows.</summary>
        [Test]
        public void Changing_LightAndStrongInTurn_WithinTheirLengths()
        {
            var spells = Spells(Seed, 600f);

            Assert.That(spells.Count, Is.GreaterThan(20));
            for (int i = 0; i < spells.Count; i++)
            {
                bool isLight = i % 2 == 0;
                Assert.That(spells[i].IsStrong, Is.EqualTo(!isLight), $"spell {i}: they take turns, light first");
                Assert.That(spells[i].Seconds, isLight ? Is.InRange(19.8f, 30.2f) : Is.InRange(9.8f, 15.2f), $"spell {i}");
            }

            Assert.That(spells.Select(spell => spell.Seconds).Distinct().Count(), Is.GreaterThan(10), "random lengths");
        }

        [Test]
        public void Changing_SameSeedSameSpells_AnotherSeedOthers()
        {
            var first = Spells(Seed, 200f);

            Assert.That(Spells(Seed, 200f), Is.EqualTo(first));
            Assert.That(Spells(Seed + 1, 200f), Is.Not.EqualTo(first));
        }

        /// <summary>The seed is the tick count at the game's start: small and neighboring ones must give first spells all over the range, and any at all must do.</summary>
        [Test]
        public void Changing_FirstSpellsOfSmallSeeds_AllOverTheRange()
        {
            var lengths = Enumerable.Range(0, 12).Select(seed => Spells((uint)seed, 40f)[0].Seconds).ToList();

            Assert.That(lengths.Min(), Is.LessThan(23f));
            Assert.That(lengths.Max(), Is.GreaterThan(27f));
            Assert.DoesNotThrow(() => Spells(uint.MaxValue, 40f));
        }

        [Test]
        public void Changing_ItsOwnChangeIsSlow()
        {
            var level = Create(WindChoice.Changing);
            float before = level.Strength;
            for (int i = 0; i < 40 * 60; i++)
            {
                level.Advance(FrameSeconds);
                Assert.That(Mathf.Abs(level.Strength - before), Is.LessThanOrEqualTo(_config.ChangingWindEase * FrameSeconds + Tolerance));
                before = level.Strength;
                if (before == Strong)
                {
                    return;
                }
            }

            Assert.Fail("it never came to the strong wind");
        }

        /// <summary>The player's choice while the wind changes by itself, or after it: at the player's rate, not the wind's.</summary>
        [Test]
        public void Choice_AfterItsOwnChange_IsQuick()
        {
            var level = Create(WindChoice.Changing);
            AdvanceTo(level, Strong);
            Assert.That(level.Strength, Is.EqualTo(Strong), "precondition: it grew strong by itself");

            _settings.Wind = WindChoice.Calm;
            for (int i = 0; i < 60; i++)
            {
                level.Advance(FrameSeconds);
            }

            Assert.That(level.Strength, Is.Zero, "within a second");
        }

        /// <summary>Changing chosen anew: quickly to the light wind, and a whole light spell of it.</summary>
        [Test]
        public void ChangingChosen_StartsWithALightSpell()
        {
            var level = Create(WindChoice.Strong);

            _settings.Wind = WindChoice.Changing;
            for (int i = 0; i < 30; i++)
            {
                level.Advance(FrameSeconds);
            }

            Assert.That(level.Strength, Is.EqualTo(Light), "at the player's rate");
            for (float time = 0.5f; time < _config.LightSpellSecondsMin - 0.1f; time += FrameSeconds)
            {
                level.Advance(FrameSeconds);
            }

            Assert.That(level.Strength, Is.EqualTo(Light), "a whole light spell");
        }

        [Test]
        public void MaxBelowMin_Logged_TheSpellsLastTheirMin()
        {
            _config.LightSpellSecondsMax = 5f;
            _config.StrongSpellSecondsMax = 0f;

            LogAssert.Expect(LogType.Error, new Regex("SpellSecondsMax"));
            var spells = Spells(Seed, 100f);

            Assert.That(spells.Count, Is.GreaterThan(4));
            foreach (var (seconds, isStrong) in spells)
            {
                Assert.That(seconds, Is.EqualTo(isStrong ? 10f : 20f).Within(0.21f));
            }
        }

        [Test]
        public void Advance_NoAllocation()
        {
            var level = Create(WindChoice.Strong);
            _settings.Wind = WindChoice.Changing;

            Assert.That(() => AdvanceTo(level, Strong), Is.Not.AllocatingGCMemory(), "through a choice and a spell's end");
            Assert.That(level.Strength, Is.EqualTo(Strong), "precondition: it came to the end of the light spell");
        }

        private WindLevel Create(WindChoice choice, uint seed = Seed)
        {
            _settings.Wind = choice;
            return new WindLevel(_config, _settings, seed);
        }

        /// <summary>Moves it on, by one step at least, until it blows this hard; at most for two minutes, so the caller checks that it does (an assertion here would allocate).</summary>
        private void AdvanceTo(WindLevel level, float strength)
        {
            for (int i = 0; i < 1200; i++)
            {
                level.Advance(0.1);
                if (level.Strength == strength)
                {
                    return;
                }
            }
        }

        /// <summary>The spells of a wind that changes by itself that end within so many seconds: one ends where the strength turns away from its level.</summary>
        private List<(float Seconds, bool IsStrong)> Spells(uint seed, float seconds)
        {
            var level = Create(WindChoice.Changing, seed);
            var spells = new List<(float Seconds, bool IsStrong)>();
            int start = 0;
            for (int i = 1; i <= seconds * 10f; i++)
            {
                float before = level.Strength;
                level.Advance(0.1);
                if (level.Strength != before && (before == Light || before == Strong))
                {
                    spells.Add(((i - start) * 0.1f, before == Strong));
                    start = i;
                }
            }

            return spells;
        }
    }
}
