using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Unity.Mathematics;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The outline of a map: its rectangle, the left (x = 0, last y) and the right (last x, y = 0) corner rounded by the side
    /// radius, the top (last x, last y) and the bottom (0, 0) one by the end radius.
    /// </summary>
    public sealed class MapOutlineTests
    {
        private const float Tolerance = 1e-4f;

        // Not a square, so x and y can't stand in for each other.
        private readonly MapOutline _outline = new MapOutline(new int2(40, 30), 10f, 4f);

        [TestCase(20f, 15f, -15f, TestName = "Distance_Middle_ToTheNearestSide")]
        [TestCase(20f, 28f, -2f, TestName = "Distance_NearTheTopLeftSide")]
        [TestCase(39f, 15f, -1f, TestName = "Distance_NearTheTopRightSide")]
        [TestCase(10f, 20f, -10f, TestName = "Distance_OnTheLeftArcsCenter")]
        public void Distance_Inside_Negative(float x, float y, float expected)
        {
            Assert.That(_outline.Distance(new float2(x, y)), Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(20f, 33f, 3f)]
        [TestCase(45f, 15f, 5f)]
        [TestCase(20f, -2f, 2f)]
        [TestCase(-1f, 15f, 1f)]
        public void Distance_PastASide(float x, float y, float expected)
        {
            Assert.That(_outline.Distance(new float2(x, y)), Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void Distance_PastAnArc_FromItsCircle()
        {
            // Each corner of the rectangle lies the diagonal of the radius from the arc's center, less the radius past the arc.
            float side = 10f * (math.SQRT2 - 1f);
            float end = 4f * (math.SQRT2 - 1f);

            Assert.That(_outline.Distance(new float2(0f, 30f)), Is.EqualTo(side).Within(Tolerance), "left");
            Assert.That(_outline.Distance(new float2(40f, 0f)), Is.EqualTo(side).Within(Tolerance), "right");
            Assert.That(_outline.Distance(new float2(40f, 30f)), Is.EqualTo(end).Within(Tolerance), "top");
            Assert.That(_outline.Distance(new float2(0f, 0f)), Is.EqualTo(end).Within(Tolerance), "bottom");
        }

        [Test]
        public void ZeroRadii_TheRectangle()
        {
            var outline = new MapOutline(new int2(40, 30), 0f, 0f);

            Assert.That(outline.Distance(new float2(0f, 30f)), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(outline.Distance(new float2(1f, 28f)), Is.EqualTo(-1f).Within(Tolerance));
            Assert.That(outline.Distance(new float2(-3f, 34f)), Is.EqualTo(5f).Within(Tolerance), "past two sides: from the corner");
            Assert.That(outline.Clamp(new float2(-3f, 34f)), Is.EqualTo(new float2(0f, 30f)));
        }

        [Test]
        public void Clamp_OnTheMap_ItselfBitForBit()
        {
            var position = new float2(17.3f, 0.1f);

            Assert.That(_outline.Clamp(position), Is.EqualTo(position));
        }

        [Test]
        public void Clamp_PastASide_SlidesAlongIt()
        {
            Assert.That(_outline.Clamp(new float2(20f, 41f)), Is.EqualTo(new float2(20f, 30f)));
            Assert.That(_outline.Clamp(new float2(-7f, 12f)), Is.EqualTo(new float2(0f, 12f)));
        }

        [Test]
        public void Clamp_PastAnArc_NearestPointOfIt()
        {
            // Straight out of the left arc's center (10, 20).
            var kept = _outline.Clamp(new float2(10f - 30f, 20f + 30f));

            Assert.That(math.distance(kept, new float2(10f, 20f) + 10f * math.normalize(new float2(-1f, 1f))), Is.LessThan(Tolerance), $"{kept}");
            Assert.That(_outline.Distance(kept), Is.EqualTo(0f).Within(Tolerance));
        }

        /// <summary>
        /// One radius much larger than the other: a big arc's corner reaches over the map's middle and past its other sides, where
        /// the nearest place is a side's or the small arc's. Against the nearest of the outline's own points.
        /// </summary>
        [TestCase(40, 36f, 0f)]
        [TestCase(40, 0f, 36f)]
        [TestCase(26, 22f, 6f)]
        [TestCase(24, 22f, 6f)]
        public void Clamp_UnevenRadii_NearestPoint(int side, float sideRadius, float endRadius)
        {
            var outline = new MapOutline(side, sideRadius, endRadius);
            var line = PointsOf(outline, side, sideRadius, endRadius);
            for (float y = -8.25f; y < side + 8f; y += 0.5f)
            {
                for (float x = -8.25f; x < side + 8f; x += 0.5f)
                {
                    var position = new float2(x, y);
                    if (outline.Distance(position) <= 0f)
                    {
                        continue;
                    }

                    float nearest = float.MaxValue;
                    foreach (var point in line)
                    {
                        nearest = math.min(nearest, math.distance(position, point));
                    }

                    var kept = outline.Clamp(position);
                    Assert.That(outline.Distance(kept), Is.LessThan(1e-3f), $"{position} kept at {kept}: on the outline");
                    Assert.That(math.distance(position, kept), Is.LessThan(nearest + 1e-2f), $"{position} kept at {kept}");
                }
            }
        }

        /// <summary>Radii meant for a bigger map (one painted smaller): all shrink alike until two neighbors fit a side.</summary>
        [Test]
        public void RadiiTooBigForTheMap_ShrinkToFit()
        {
            var outline = new MapOutline(new int2(20, 24), 30f, 10f);
            var fitted = new MapOutline(new int2(20, 24), 15f, 5f);

            foreach (var position in new[] { new float2(0f, 24f), new float2(20f, 0f), new float2(1f, 1f), new float2(10f, 12f), new float2(25f, 25f) })
            {
                Assert.That(outline.Distance(position), Is.EqualTo(fitted.Distance(position)).Within(Tolerance), $"{position}");
            }

            Assert.That(outline.Distance(new float2(10f, 12f)), Is.LessThan(0f), "its middle is still on it");
        }

        [Test]
        public void LargestRadius_HowFarACornerIsCut()
        {
            Assert.That(_outline.LargestRadius, Is.EqualTo(10f));
            Assert.That(new MapOutline(new int2(20, 24), 30f, 10f).LargestRadius, Is.EqualTo(15f).Within(Tolerance));
        }

        /// <summary>Points along a square map's outline, close to each other: those of its sides and of its corners' circles that lie on it.</summary>
        private List<float2> PointsOf(MapOutline outline, float side, float sideRadius, float endRadius)
        {
            const int steps = 2000;
            float fit = math.min(1f, side / (sideRadius + endRadius));
            float wide = fit * sideRadius;
            float end = fit * endRadius;
            var points = new List<float2>();
            for (int i = 0; i <= steps; i++)
            {
                float along = side * i / steps;
                Add(new float2(along, 0f));
                Add(new float2(along, side));
                Add(new float2(0f, along));
                Add(new float2(side, along));
                math.sincos(2f * math.PI * i / steps, out float sin, out float cos);
                var way = new float2(cos, sin);
                Add(new float2(wide, side - wide) + wide * way);
                Add(new float2(side - wide, wide) + wide * way);
                Add(end + end * way);
                Add(side - end + end * way);
            }

            return points;

            void Add(float2 point)
            {
                if (math.abs(outline.Distance(point)) < 1e-3f)
                {
                    points.Add(point);
                }
            }
        }
    }
}
