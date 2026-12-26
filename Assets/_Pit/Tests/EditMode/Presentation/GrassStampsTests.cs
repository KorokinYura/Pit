using System;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The life of the stamps in tall grass (<see cref="AgeStamps"/>) and what the shader gets of them (<see cref="BinStamps"/>).
    /// Who presses, and when anything runs: <see cref="GrassPressTests"/>.
    /// </summary>
    public sealed class GrassStampsTests
    {
        private const float Blade = 22f / 64f;
        private const float HighBlade = 38f / 64f;
        private const float Loss = 0.6f;
        private const float Frame = 0.02f;
        private const int Plenty = 1 << 14;

        private readonly StampKey _walker = new StampKey(StampSource.Unit, 1);
        private readonly StampKey _other = new StampKey(StampSource.Unit, 2);
        private readonly PressWindow _around = new PressWindow(-5f, 5f);
        private PresentationRig _rig = null!;
        private NativeHashMap<StampKey, LiveStamp> _live;
        private NativeList<PressedStamp> _trail;
        private NativeList<PressedStamp> _stamps;
        private NativeList<uint> _numbers;
        private PressWindow _before;
        private PressWindow _window;
        private uint _step;

        [SetUp]
        public void CreateMemory()
        {
            _rig = new PresentationRig();
            _live = new NativeHashMap<StampKey, LiveStamp>(16, Allocator.Persistent);
            _trail = new NativeList<PressedStamp>(16, Allocator.Persistent);
            _stamps = new NativeList<PressedStamp>(16, Allocator.Persistent);
            _numbers = new NativeList<uint>(16, Allocator.Persistent);
            _before = _around;
            _window = _around;
            _step = 0;
        }

        [TearDown]
        public void FreeMemory()
        {
            _numbers.Dispose();
            _stamps.Dispose();
            _trail.Dispose();
            _live.Dispose();
            _rig.Dispose();
        }

        [Test]
        public void Feet_PressTheGrassAtThem_NotFartherAway()
        {
            Stand(1f, At(_walker, 0f));

            Assert.That(LossAt(0f), Is.EqualTo(Loss).Within(0.01f));
            Assert.That(LossAt(new float2(0.5f, 0f)), Is.Zero, "beside it");
            Assert.That(LossAt(new float2(0f, 0.4f)), Is.Zero, "behind it");
            Assert.That(LossAt(new float2(0f, -0.4f)), Is.Zero, "before it");
        }

        [Test]
        public void Blades_LeanAwayFromTheFeet()
        {
            Stand(1f, At(_walker, 0f));

            var grass = Read();
            Assert.That(grass.LeanAt(new float2(0.2f, 0f), Blade), Is.GreaterThan(0.2f), "to the right of them");
            Assert.That(grass.LeanAt(new float2(-0.2f, 0f), Blade), Is.LessThan(-0.2f), "to the left");
            Assert.That(grass.LeanAt(0f, Blade), Is.Zero.Within(0.05f), "under them");
        }

        /// <summary>A dent with a hard edge reads as a hole.</summary>
        [Test]
        public void Edge_GoesOverSoftly()
        {
            Stand(1f, At(_walker, 0f));

            var losses = Enumerable.Range(0, 27).Select(pixel => LossAt(new float2(pixel / 64f, 0f))).ToList();

            Assert.That(losses, Is.Ordered.Descending);
            Assert.That(losses[0], Is.EqualTo(Loss).Within(0.01f));
            Assert.That(losses[26], Is.Zero);
            Assert.That(losses.Zip(losses.Skip(1), (near, far) => near - far).Max(), Is.LessThan(0.1f), "from one pixel to the next");
        }

        [Test]
        public void Standing_KeepsItPressed()
        {
            Stand(1f, At(_walker, 0f));
            Stand(5f, At(_walker, 0f));

            Assert.That(LossAt(0f), Is.EqualTo(Loss).Within(0.01f));
            Assert.That(_trail.Length, Is.Zero, "nothing left behind by one who stands");
        }

        [Test]
        public void Gone_HoldsThenRisesWithinItsTime()
        {
            var config = _rig.Config;
            Stand(1f, At(_walker, 0f));
            Stand(0f);
            Stand(config.GrassHoldSeconds - Frame);
            Assert.That(LossAt(0f), Is.EqualTo(Loss).Within(0.01f), "still down");

            Stand(Frame + config.GrassRiseSeconds / 2f);
            Assert.That(LossAt(0f), Is.EqualTo(Loss / 2f).Within(0.05f), "half way up");

            Stand(config.GrassRiseSeconds / 2f + Frame);
            Assert.That(LossAt(0f), Is.Zero);
            Assert.That(_stamps.Length, Is.Zero, "the stamp is gone");
        }

        /// <summary>However the frames cut the time.</summary>
        [TestCase(0.01f)]
        [TestCase(0.09f)]
        public void Rising_TakesTheSameTimeInLongFrames(float frame)
        {
            Stand(1f, At(_walker, 0f));
            Stand(0f);
            const float seconds = 0.36f;

            for (int i = 0; i < math.round(seconds / frame); i++)
            {
                Step(frame);
            }

            float wanted = Loss * (1f - (seconds - _rig.Config.GrassHoldSeconds) / _rig.Config.GrassRiseSeconds);
            Assert.That(LossAt(0f), Is.EqualTo(wanted).Within(0.01f));
        }

        [Test]
        public void Way_RisesInTheOrderItWasTrodden()
        {
            const float speed = 3f;
            const float end = 4f;
            Step(Frame, At(_walker, 0f));
            for (float x = 0f; x < end; x += speed * Frame)
            {
                Step(Frame, At(_walker, new float2(x, 0f)));
            }

            var losses = Enumerable.Range(0, 7).Select(i => LossAt(new float2(end - 0.45f * i, 0f))).ToList();

            Assert.That(losses[0], Is.EqualTo(Loss).Within(0.02f), "at the feet");
            Assert.That(losses[1], Is.GreaterThan(0.5f * Loss), "just behind them");
            Assert.That(losses, Is.Ordered.Descending, "the farther back the higher");
            Assert.That(losses[6], Is.Zero, "and long ago it has risen");
        }

        [Test]
        public void Way_HasNoGaps()
        {
            _rig.Config.GrassHoldSeconds = 10f;
            Stand(1f, At(_walker, 0f));
            for (float x = 0f; x < 2f; x += 0.05f)
            {
                Step(Frame, At(_walker, new float2(x, 0f)));
            }

            for (int pixel = 0; pixel < 128; pixel += 4)
            {
                Assert.That(LossAt(new float2(pixel / 64f, 0f)), Is.GreaterThan(0.5f * Loss), $"at {pixel}");
            }
        }

        /// <summary>From a rest, on along the first way, then along the second: whatever it gets farther from only rises, and no faster than trodden grass does.</summary>
        [TestCase(1f, 0f, 1f, 0f)]
        [TestCase(1f, 0f, -1f, 0f)]
        [TestCase(1f, 0f, 0f, 0.5f)]
        [TestCase(1f, 0f, 0.8f, 0.3f)]
        [TestCase(0f, 0.4f, 0f, -0.4f)]
        [TestCase(0f, -0.4f, 0f, 0.4f)]
        [TestCase(0.7f, 0.35f, -0.7f, 0.35f)]
        [TestCase(0.5f, 0f, -0.5f, 0f)]
        public void GrassBehindAWalker_OnlyRises_AndSlowly(float firstX, float firstY, float thenX, float thenY)
        {
            const float speed = 2f;
            const float most = 0.04f; // what one step uncovers, and the rounding of the packed numbers
            float rise = Loss * Frame / _rig.Config.GrassRiseSeconds;
            // Turns at other places since the last stamp left behind.
            foreach (int steps in new[] { 20, 22, 24, 26 })
            {
                _live.Clear();
                _trail.Clear();
                var stamp = At(_walker, 0f);
                // Longer up the screen than down it, as the shipped ones.
                stamp.Behind = 0.35f;
                Stand(1f, stamp);
                var before = LossesAround();
                for (int i = 0; i < 2 * steps; i++)
                {
                    var last = stamp;
                    stamp.Foot += (i < steps ? new float2(firstX, firstY) : new float2(thenX, thenY)) * speed * Frame;
                    Step(Frame, stamp);
                    var now = LossesAround();
                    var changes = Enumerable.Range(0, now.Length)
                        .Where(at => ShareOf(stamp, PlaceAround(at)) > ShareOf(last, PlaceAround(at)))
                        .Select(at => now[at] - before[at])
                        .ToList();
                    Assert.That(changes.Max(), Is.LessThan(most), $"goes down behind it, step {i} of {steps} and {steps}");
                    Assert.That(-changes.Min(), Is.LessThan(rise + most), $"springs up behind it, step {i} of {steps} and {steps}");
                    before = now;
                }
            }
        }

        /// <summary>Each one costs the shader; one a frame would be too dear.</summary>
        [Test]
        public void Walker_LeavesAFewStamps()
        {
            Assert.That(MostLeftBehind(i => new float2(-2f + 2f * Frame * i, 0f)), Is.InRange(3, 10));
        }

        /// <summary>Drawn between its places of two ticks, so it turns once a tick and not in each frame.</summary>
        [Test]
        public void ShovedToAndFro_LeavesNoMoreStampsThanAWalker()
        {
            const int framesInATick = 5;
            const float shove = 3f / 64f;

            Assert.That(MostLeftBehind(i => new float2(0f, shove * math.abs(i % (2 * framesInATick) - framesInATick) / framesInATick)), Is.LessThanOrEqualTo(10));
        }

        /// <summary>Somebody new on the screen steps down into the grass; one the screen comes to has stood there before.</summary>
        [Test]
        public void New_InTheWindow_GoesDownInAMoment_FromOutside_IsDownAtOnce()
        {
            Step(Frame, At(_walker, 0f));
            Assert.That(LossAt(0f), Is.InRange(0.01f, 0.5f * Loss), "going down");

            _before = _around;
            _window = new PressWindow(0f, 10f);
            Step(Frame, At(_other, 8f));
            Assert.That(LossAt(8f), Is.EqualTo(Loss).Within(0.01f), "there before");
        }

        [Test]
        public void LeftBehind_OutOfTheWindow_Forgotten()
        {
            Stand(1f, At(_walker, -4f));
            Stand(0f);
            Assert.That(_trail.Length, Is.EqualTo(1), "precondition");

            _window = new PressWindow(0f, 10f);
            Step(0f);
            _window = _around;
            Step(0f);

            Assert.That(LossAt(-4f), Is.Zero);
        }

        [Test]
        public void ReachByTheBlades_IsAsFarAsTheyAreHigh()
        {
            var low = At(_walker, 0f);
            low.Blades = 1f;
            Stand(1f, low);

            var knee = new float2(0f, -Blade * 0.7f);
            var waist = new float2(0f, -HighBlade * 0.95f);
            Assert.That(Read().LossAt(knee, Blade), Is.GreaterThan(0.5f * Loss));
            Assert.That(Read().LossAt(waist, HighBlade), Is.GreaterThan(0.5f * Loss));
            Assert.That(Read().LossAt(waist, Blade), Is.LessThan(0.1f), "low blades there don't cover it");
        }

        /// <summary>Wider than any body.</summary>
        [Test]
        public void WidePatch_KeepsItsReach()
        {
            var wide = At(_walker, 0f);
            wide.HalfWidth = 1.2f;
            wide.Behind = 1.2f;
            Stand(1f, wide);

            // The edge is the outer half here.
            Assert.That(LossAt(new float2(0.59f, 0f)), Is.EqualTo(Loss).Within(0.02f));
            Assert.That(LossAt(new float2(0.9f, 0f)), Is.EqualTo(Loss / 2f).Within(0.02f));
            Assert.That(LossAt(new float2(0f, 0.9f)), Is.EqualTo(Loss / 2f).Within(0.02f));
        }

        [Test]
        public void TwoOnOnePlace_TheFlatterOneCounts()
        {
            var body = At(_other, 0f);
            body.Loss = 0.9f;
            Stand(1f, At(_walker, 0f), body);

            Assert.That(LossAt(0f), Is.EqualTo(0.9f).Within(0.01f));
        }

        /// <summary>Each clump looks into one bin only.</summary>
        [Test]
        public void Patch_IsWholeAcrossTheBins()
        {
            foreach (var foot in new[] { new float2(0f, 0f), new float2(0.98f, 0.49f), new float2(-0.02f, 0.26f) })
            {
                _live.Clear();
                _trail.Clear();
                Stand(1f, At(_walker, foot));
                foreach (var way in new[] { new float2(0.15f, 0f), new float2(-0.15f, 0f), new float2(0f, 0.08f), new float2(0f, -0.06f) })
                {
                    Assert.That(LossAt(foot + way), Is.GreaterThan(0.5f * Loss), $"{way} from {foot}");
                }
            }
        }

        [Test]
        public void OutsideTheWindow_GrassStands()
        {
            Stand(1f, At(_walker, 4.9f));

            Assert.That(LossAt(4.9f), Is.EqualTo(Loss).Within(0.01f));
            Assert.That(LossAt(5.05f), Is.Zero);
        }

        /// <summary>The view root's place is in the numbers: the shader knows only the world.</summary>
        [Test]
        public void RootMoved_PressedWhereItsGrassIs()
        {
            Stand(1f, At(_walker, 1f));
            var root = new float2(300.25f, -120.5f);

            Bin(Plenty, root);

            Assert.That(LossAt(root + 1f), Is.EqualTo(Loss).Within(0.01f));
            Assert.That(LossAt(1f), Is.Zero);
        }

        /// <summary>
        /// A header that isn't the stamps' own, as a buffer written while it is read may have: any grass may be pressed then, but each
        /// blade is done after so many stamps and never leaves the buffer.
        /// </summary>
        [TestCase(7u, 3u)]
        [TestCase(1000u, 1000u)]
        [TestCase(uint.MaxValue, uint.MaxValue)]
        public void HeaderOfAnotherWindow_EachBladeIsDone(uint inARow, uint inAColumn)
        {
            Stand(1f, Enumerable.Range(0, 81).Select(i => At(new StampKey(StampSource.Unit, 10 + i), new float2(i % 9 - 4, i / 9 - 4))).ToArray());
            var numbers = _numbers.AsArray();
            numbers[2] = inARow;
            numbers[3] = inAColumn;
            var grass = Read();

            for (int i = 0; i < 100; i++)
            {
                Assert.That(grass.LossAt(new float2(i % 10, i / 10) - 5f, Blade), Is.InRange(0f, 1f));
            }
        }

        /// <summary>Of too many in one bin the shader looks at the first ones: a loop without a limit could hang the graphics card.</summary>
        [Test]
        public void MoreInABinThanTheShaderLooksAt_TheRestIsLeftOut()
        {
            var idle = At(_other, 0.1f);
            idle.Loss = 0f;
            foreach (int before in new[] { BinStamps.MostInBin - 1, BinStamps.MostInBin })
            {
                _stamps.Clear();
                _stamps.AddReplicate(new PressedStamp { Stamp = idle, Pressed = 1f }, before);
                _stamps.Add(new PressedStamp { Stamp = At(_walker, 0.1f), Pressed = 1f });

                Bin(PressBuffers.MostNumbers);

                Assert.That(LossAt(0.1f), before < BinStamps.MostInBin ? Is.EqualTo(Loss).Within(0.01f) : Is.Zero, $"{before} before it");
            }
        }

        [Test]
        public void MoreThanTheBufferHolds_TheFarthestFromTheMiddleGo()
        {
            var crowd = Enumerable.Range(0, 81).Select(i => At(new StampKey(StampSource.Unit, 10 + i), new float2(i % 9 - 4, i / 9 - 4))).ToArray();
            Stand(1f, crowd);
            int whole = _numbers.Length;
            int header = BinStamps.HeaderNumbers + _around.Bins.x * _around.Bins.y + 1;
            int most = header + (whole - header) / 2;

            Bin(most);

            Assert.That(_numbers.Length, Is.InRange(most - 30, most), "the buffer is used");
            Assert.That(LossAt(0f), Is.EqualTo(Loss).Within(0.01f), "the middle");
            Assert.That(LossAt(new float2(1f, 1f)), Is.EqualTo(Loss).Within(0.01f));
            Assert.That(LossAt(new float2(4f, 4f)), Is.Zero, "the corner");
            Assert.That(LossAt(new float2(-4f, 4f)), Is.Zero, "another one");
        }

        /// <summary>The most stamps left behind at once in two seconds of somebody's way, given by the frame.</summary>
        private int MostLeftBehind(Func<int, float2> way)
        {
            int most = 0;
            for (int i = 0; i < 100; i++)
            {
                Step(Frame, At(_walker, way(i)));
                most = math.max(most, _trail.Length);
            }

            return most;
        }

        /// <summary>How much the blades lose at each <see cref="PlaceAround"/>.</summary>
        private float[] LossesAround()
        {
            var grass = Read();
            return Enumerable.Range(0, 41 * 31).Select(at => grass.LossAt(PlaceAround(at), Blade)).ToArray();
        }

        /// <summary>A grid around the middle, 0.1 units apart along the screen and 0.05 up it, wider than the ways walked there.</summary>
        private float2 PlaceAround(int at)
        {
            return new float2((at % 41 - 20) * 0.1f, (at / 41 - 15) * 0.05f);
        }

        /// <summary>How far a place is from a stamp's foot: 1 at the patch's edge.</summary>
        private float ShareOf(PressStamp stamp, float2 place)
        {
            var way = place - stamp.Foot;
            return math.length(way / new float2(stamp.HalfWidth, way.y < 0f ? stamp.Before : stamp.Behind));
        }

        /// <summary>A patch 0.4 units to each side, 0.2 up and down, that takes 0.6 of the height.</summary>
        private PressStamp At(StampKey key, float2 foot)
        {
            return new PressStamp { Key = key, Foot = foot, HalfWidth = 0.4f, Behind = 0.2f, Before = 0.2f, Loss = Loss };
        }

        /// <summary>So many seconds of short frames with the same who press; one frame of no time for 0.</summary>
        private void Stand(float seconds, params PressStamp[] pressing)
        {
            int frames = math.max((int)math.round(seconds / Frame), 1);
            for (int i = 0; i < frames; i++)
            {
                Step(seconds > 0f ? Frame : 0f, pressing);
            }
        }

        private void Step(float seconds, params PressStamp[] pressing)
        {
            using var stamps = new NativeArray<PressStamp>(pressing, Allocator.TempJob);
            new AgeStamps
            {
                Pressing = stamps,
                Live = _live,
                Trail = _trail,
                Stamps = _stamps,
                Before = _before,
                Window = _window,
                Step = ++_step,
                Seconds = seconds,
                Speed = _rig.Config.GrassPressSpeed,
                HoldSeconds = _rig.Config.GrassHoldSeconds,
                RiseSeconds = _rig.Config.GrassRiseSeconds,
            }.Run();
            _before = _window;
            Bin(Plenty);
        }

        private void Bin(int mostNumbers, float2 root = default)
        {
            new BinStamps
            {
                Stamps = _stamps.AsArray(),
                Window = _window,
                Root = root,
                Middle = (_window.Low + _window.High) / 2f,
                Highest = HighBlade,
                PixelsPerUnit = _rig.Config.ArtPixelsPerUnit,
                MostNumbers = mostNumbers,
                Numbers = _numbers,
            }.Run();
        }

        private float LossAt(float2 root)
        {
            return Read().LossAt(root, Blade);
        }

        private PressedGrass Read()
        {
            Assert.That(_numbers.Length, Is.GreaterThan(_window.Bins.x * _window.Bins.y), "every bin says where its stamps are");
            return new PressedGrass(_numbers.AsArray(), _rig.Config);
        }
    }
}
