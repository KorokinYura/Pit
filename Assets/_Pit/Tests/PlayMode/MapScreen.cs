using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The part of the drawn map the camera shows, in the location's cells, and the camera moved over it as a player's drag
    /// moves it. Read it only once the camera stands still (<see cref="Settle"/>).
    /// </summary>
    public sealed class MapScreen
    {
        // The camera is damped (it still trails the hero when a test starts, and a pan keeps that distance): it has stopped
        // once it moves less than this (world units) in a window (seconds). Not per frame: a short frame barely moves it.
        private const float SettledMove = 0.02f;
        private const float SettleWindow = 0.25f;
        private const float SettleSeconds = 10f;

        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly IsoProjection _projection;
        private readonly CameraRig _rig;

        public MapScreen(PresentationScene scene, PresentationConfig config, IsoProjection projection, CameraRig rig)
        {
            _scene = scene;
            _config = config;
            _projection = projection;
            _rig = rig;
        }

        /// <summary>The cell under the camera target, the middle of the screen.</summary>
        public int2 MiddleCell => (int2)math.floor(_projection.ToLocal(_scene.ViewRoot.InverseTransformPoint(_scene.CameraTarget.position)));

        /// <summary>
        /// Moves the camera, as a player's drag would (<see cref="CameraRig.Pan"/>), so that it centers on a local position, or
        /// on the nearest one within the map's outline; it stops following the hero until <see cref="CameraRig.Follow"/>.
        /// </summary>
        public void LookAt(float2 localPosition)
        {
            var camera = _scene.Camera;
            var offset = _scene.ViewRoot.TransformPoint(_projection.ToView(localPosition)) - _scene.CameraTarget.position;
            // Pan moves the target by minus the dragged screen distance in world units, times PanSpeed.
            // pixelHeight is the camera's own, not a render target's of another size: Pan uses it too, so they agree.
            float worldPerPixel = 2f * camera.orthographicSize / camera.pixelHeight * _config.PanSpeed;
            var drag = new Vector2(-Vector3.Dot(offset, camera.transform.right), -Vector3.Dot(offset, camera.transform.up)) / worldPerPixel;
            _rig.Pan(drag);
        }

        /// <summary>Lets frames pass, each one <paramref name="nextFrame"/> (null: a plain frame), until the camera stops.</summary>
        public IEnumerator Settle(Func<IEnumerator?> nextFrame)
        {
            var camera = _scene.Camera.transform;
            float deadline = Time.realtimeSinceStartup + SettleSeconds;
            float moved;
            do
            {
                var start = camera.position;
                float windowEnd = Time.realtimeSinceStartup + SettleWindow;
                while (Time.realtimeSinceStartup < windowEnd)
                {
                    yield return nextFrame();
                }

                moved = Vector3.Distance(start, camera.position);
            }
            while (moved >= SettledMove && Time.realtimeSinceStartup < deadline);

            Assert.That(moved, Is.LessThan(SettledMove), $"the camera stopped within {SettleSeconds} s");
        }

        /// <summary>Whether a local position is on the screen, at least <paramref name="margin"/> (a share of the screen) from its edges.</summary>
        public bool Shows(float2 localPosition, float margin = 0f)
        {
            var viewport = _scene.Camera.WorldToViewportPoint(_scene.ViewRoot.TransformPoint(_projection.ToView(localPosition)));
            return viewport.x >= margin && viewport.x <= 1f - margin && viewport.y >= margin && viewport.y <= 1f - margin;
        }

        /// <summary>
        /// The cells on the screen, as offsets from the cell under its middle: the projection is affine, so the screen
        /// over another cell shows that cell plus the same offsets.
        /// </summary>
        public List<int2> CellOffsets()
        {
            const int reach = 100;
            var middle = MiddleCell;
            var offsets = new List<int2>();
            for (int y = -reach; y <= reach; y++)
            {
                for (int x = -reach; x <= reach; x++)
                {
                    if (Shows((float2)(middle + new int2(x, y)) + 0.5f))
                    {
                        offsets.Add(new int2(x, y));
                    }
                }
            }

            return offsets;
        }
    }
}
