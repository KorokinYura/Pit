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

        /// <summary>The place a view sync writes each frame, reckoned without asking the grid, also under a moved and scaled view root.</summary>
        [Test]
        public void Axes_PlaceOf_AsToView([Values(false, true)] bool isRootMoved)
        {
            if (isRootMoved)
            {
                _rig.Scene.ViewRoot.position = new Vector3(3f, -2f, 1f);
                _rig.Scene.ViewRoot.localScale = new Vector3(2f, 0.5f, 1f);
            }

            var axes = _projection.Axes();
            foreach (var position in new[] { new float2(0f, 0f), new float2(0.5f, 0.5f), new float2(7.25f, 3.5f), new float2(199.9f, 0.1f), new float2(0.1f, 199.9f), new float2(163.37f, 121.73f), new float2(-1.5f, -2.25f) })
            {
                var expected = _projection.ToView(position);
                var place = axes.PlaceOf(position);

                Assert.That(Vector3.Distance(place, expected), Is.LessThan(1e-4f), $"{position}: {place} vs {expected}");
                Assert.That(math.distance(axes.ToLocal(place), position), Is.LessThan(1e-3f), $"{position}: and back");
            }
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
    }
}
