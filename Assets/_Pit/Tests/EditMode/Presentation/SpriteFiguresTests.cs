using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>Whether a point is on what a sprite draws, not only in its frame.</summary>
    public sealed class SpriteFiguresTests
    {
        private PresentationRig _rig = null!;
        private SpriteFigures _figures = null!;

        [SetUp]
        public void CreateRig()
        {
            _rig = new PresentationRig();
            _figures = new SpriteFigures();
        }

        [TearDown]
        public void DisposeRig()
        {
            _rig.Dispose();
        }

        [Test]
        public void Contains_OnlyTheFigure()
        {
            var sprite = LowerLeftHalf(1f);

            Assert.That(_figures.Contains(sprite, new Vector2(-0.4f, 0.1f)), Is.True, "on the figure");
            Assert.That(_figures.Contains(sprite, new Vector2(0.4f, 0.9f)), Is.False, "in the frame's empty corner");
            Assert.That(_figures.Contains(sprite, new Vector2(-0.6f, 0.1f)), Is.False, "outside the frame");
        }

        [Test]
        public void BoundsOf_TheFigureWithoutTheEmptyPartOfItsFrame()
        {
            var bounds = _figures.BoundsOf(LowerLeftHalf(0.5f));

            // The mesh Unity cuts from the pixels is a little looser than they are.
            Assert.That(new[] { bounds.xMin, bounds.xMax, bounds.yMin, bounds.yMax }, Is.EqualTo(new[] { -0.5f, 0.5f, 0f, 0.5f }).Within(0.1f));
        }

        /// <summary>The shipped bodies are imported with a mesh cut from their pixels: a lying one doesn't fill its frame.</summary>
        [TestCase(BodyType.Male)]
        [TestCase(BodyType.Female)]
        public void ShippedBody_Lying_NotAtAStandingHeadsHeight(BodyType body)
        {
            var appearance = _rig.Assets.Appearance!;
            var frames = (body == BodyType.Female ? appearance.FemaleBody : appearance.MaleBody).Of(WeaponSet.OneHanded)!.Die.Frames;
            var lying = frames[frames.Length - 1];
            // 45 and 10 art pixels over the feet.
            var head = new Vector2(0f, 45f / 64f);
            var trunk = new Vector2(0f, 10f / 64f);

            Assert.That(_figures.Contains(frames[0], head), Is.True, "precondition: the first frame still stands");
            Assert.That(_figures.Contains(lying, trunk), Is.True, "on the one who lies");
            Assert.That(_figures.Contains(lying, head), Is.False, "above the one who lies");
        }

        [Test]
        public void Contains_AskedAgain_NoAllocation()
        {
            var sprite = LowerLeftHalf(1f);
            var point = new Vector2(-0.4f, 0.1f);
            _figures.Contains(sprite, point);

            Assert.That(() => { _figures.Contains(sprite, point); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// A frame of one unit on its feet, drawn only under the diagonal that falls from <paramref name="top"/> of its height
        /// at the left edge to the lower right corner; its mesh is cut from the pixels, as the import cuts the shipped ones.
        /// </summary>
        private Sprite LowerLeftHalf(float top)
        {
            const int size = 64;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[(y * size) + x] = y < top * (size - x) ? Color.white : Color.clear;
                }
            }

            return _rig.CreateTightSprite(pixels, size);
        }
    }
}
