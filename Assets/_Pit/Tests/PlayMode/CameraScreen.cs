using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// A screen of a test's own size: the camera draws into a texture, and the canvas with it, over everything else in the
    /// picture. A batchmode editor has no Game view, and an overlay canvas has the batchmode screen's size and is in no
    /// camera's picture. Keep it before calling <see cref="Show"/>: <see cref="Dispose"/> puts back what there was when it
    /// was made, also after a switch that failed halfway.
    /// </summary>
    public sealed class CameraScreen : IDisposable
    {
        // Over everything the camera draws.
        private const int CanvasOrder = 1000;

        private readonly Camera _camera;
        private readonly Canvas _canvas;
        private readonly CanvasScaler _scaler;
        private readonly RenderTexture? _previousTarget;
        private readonly RenderMode _previousMode;
        private readonly Camera? _previousCamera;
        private readonly float _previousDistance;
        private readonly int _previousLayer;
        private readonly int _previousOrder;
        private readonly float _previousScale;

        public CameraScreen(Camera camera, Canvas canvas, CanvasScaler scaler, int width, int height)
        {
            _camera = camera;
            _canvas = canvas;
            _scaler = scaler;
            _previousTarget = camera.targetTexture;
            _previousMode = canvas.renderMode;
            _previousCamera = canvas.worldCamera;
            _previousDistance = canvas.planeDistance;
            _previousLayer = canvas.sortingLayerID;
            _previousOrder = canvas.sortingOrder;
            _previousScale = scaler.scaleFactor;
            Texture = new RenderTexture(width, height, 24);
        }

        /// <summary>What the camera draws into.</summary>
        public RenderTexture Texture { get; }

        /// <summary>Switches the camera and the canvas to the texture, the canvas at the scale its size needs.</summary>
        public void Show(float canvasScale)
        {
            _camera.targetTexture = Texture;
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _camera;
            _canvas.planeDistance = 1f;
            _canvas.sortingLayerID = SortingLayer.layers[^1].id;
            _canvas.sortingOrder = CanvasOrder;
            _scaler.scaleFactor = canvasScale;
        }

        public void Dispose()
        {
            _canvas.renderMode = _previousMode;
            _canvas.worldCamera = _previousCamera;
            _canvas.planeDistance = _previousDistance;
            _canvas.sortingLayerID = _previousLayer;
            _canvas.sortingOrder = _previousOrder;
            _scaler.scaleFactor = _previousScale;
            _camera.targetTexture = _previousTarget;
            Texture.Release();
            Object.Destroy(Texture);
        }
    }
}
