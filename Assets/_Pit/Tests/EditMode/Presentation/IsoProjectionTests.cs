using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class IsoProjectionTests
    {
        private PresentationRig _rig = null!;
        private IsoProjection _projection = null!;

        [SetUp]
        public void CreateRig()
        {
            _rig = new PresentationRig();
            _projection = new IsoProjection(_rig.Scene);
        }

        [TearDown]
        public void DestroyRig()
        {
            _rig.Dispose();
        }

        [Test]
        public void ToView_TileCenter_MatchesGridCellCenter()
        {
            var view = _projection.ToView(new float2(3.5f, 2.5f));
            // The grid's cell center is half a cell deep in z; the 2D views lie on the z = 0 plane.
            Vector2 cellCenter = _rig.Scene.ViewRoot.InverseTransformPoint(_rig.Scene.Grid.GetCellCenterWorld(new Vector3Int(3, 2, 0)));

            Assert.That(Vector2.Distance(view, cellCenter), Is.LessThan(1e-4f), $"{view} vs {cellCenter}");
        }

        [Test]
        public void ToLocal_InvertsToView()
        {
            foreach (var position in new[] { new float2(0f, 0f), new float2(7.25f, 3.5f), new float2(23.9f, 0.1f) })
            {
                var local = _projection.ToLocal(_projection.ToView(position));

                Assert.That(math.distance(local, position), Is.LessThan(1e-4f), $"{position} came back as {local}");
            }
        }

        [Test]
        public void ToViewWidth_GroundDiameterOnScreen()
        {
            // On a 2:1 isometric grid a ground diameter spans √2/2 of its length on screen.
            Assert.That(_projection.ToViewWidth(2f), Is.EqualTo(math.SQRT2).Within(1e-4f));
            Assert.That(_projection.ToViewWidth(0f), Is.EqualTo(0f));
        }

        [Test]
        public void ToLocalDirection_ScreenUpAndRight()
        {
            var up = _projection.ToLocalDirection(Vector2.up);
            var right = _projection.ToLocalDirection(Vector2.right);

            Assert.That(math.distance(up, new float2(0.7071f, 0.7071f)), Is.LessThan(1e-3f), up.ToString());
            Assert.That(math.distance(right, new float2(0.7071f, -0.7071f)), Is.LessThan(1e-3f), right.ToString());
            Assert.That(_projection.ToLocalDirection(Vector2.zero), Is.EqualTo(float2.zero));
        }
    }
}
