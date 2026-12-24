using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// What <see cref="SwitchFade"/> draws over the field and under the whole interface: the last place's picture, darkened, or
    /// a black veil over the live field. A canvas of its own below the UI's, without a raycaster, so no pointer ever meets it.
    /// Both darken alike to the eye: the same darkness looks the same through either, so going from one to the other in the
    /// middle doesn't flash. While the picture is up the camera draws nothing: all of the field is covered.
    /// </summary>
    public sealed class FieldCurtain : IDisposable
    {
        /// <summary>The canvas' sorting order: below the UI's canvas, which is at 0.</summary>
        public const int Order = -1;

        private readonly PresentationScene _scene;
        private readonly ViewDestroyer _destroyer;
        private readonly Canvas _canvas;
        private readonly RawImage _image;
        private readonly ICameraRenderer _renderer;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _takeMarker = new ProfilerMarker("Pit.FieldCurtain.TakePicture");
        private bool _isFieldOff;
        private int _cullingMask;

        public FieldCurtain(PresentationScene scene, ViewDestroyer destroyer, ICameraRenderer renderer)
        {
            _scene = scene;
            _destroyer = destroyer;
            _renderer = renderer;
            var root = new GameObject("FieldCurtain");
            root.transform.SetParent(scene.transform, false);
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = Order;
            var image = new GameObject("Image");
            image.transform.SetParent(root.transform, false);
            _image = image.AddComponent<RawImage>();
            _image.raycastTarget = false;
            var area = _image.rectTransform;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = Vector2.zero;
            area.offsetMax = Vector2.zero;
            _canvas.enabled = false;
        }

        /// <summary>Whether anything is drawn over the field.</summary>
        public bool IsShown => _canvas != null && _canvas.enabled;

        /// <summary>The last place as it was last drawn; null when none is kept.</summary>
        public RenderTexture? Picture { get; private set; }

        /// <summary>
        /// Draws the field once more, as the last frame showed it, into a texture, and switches the camera's drawing off. Call it
        /// in the frame of the switch before anything of the new place is drawn: the views and the camera are still the last frame's.
        /// Where it can't be drawn, or fails to be, there is no picture and black stands for it.
        /// </summary>
        public void TakePicture()
        {
            using var scope = _takeMarker.Auto();
            ShowCamera();
            DropPicture();
            var camera = _scene.Camera;
            try
            {
                Picture = _renderer.Draw(camera);
            }
            catch (Exception exception)
            {
                // The rest of the frame, the new place's map first, matters more than the picture.
                Debug.LogException(exception);
            }

            _cullingMask = camera.cullingMask;
            camera.cullingMask = 0;
            _isFieldOff = true;
        }

        /// <summary>The picture taken last, 0 as it was and 1 black; black alone when there is none.</summary>
        public void ShowPicture(float darkness)
        {
            // The UI's colors are sRGB, so the picture gets darker in even steps.
            float light = Picture != null ? 1f - darkness : 0f;
            Show(Picture, new Color(light, light, light, 1f));
        }

        /// <summary>The live field under black, 0 as it is and 1 black alone; the picture is given back.</summary>
        public void ShowField(float darkness)
        {
            ShowCamera();
            // Alpha is blended in linear light: this much of it leaves as much light as the picture gets at the same darkness.
            Show(null, new Color(0f, 0f, 0f, 1f - Mathf.GammaToLinearSpace(1f - darkness)));
            DropPicture();
        }

        /// <summary>Nothing over the field and nothing kept.</summary>
        public void Hide()
        {
            ShowCamera();
            if (_canvas != null)
            {
                _canvas.enabled = false;
            }

            if (_image != null)
            {
                _image.texture = null;
            }

            DropPicture();
        }

        public void Dispose()
        {
            Hide();
            _destroyer.Destroy(_canvas != null ? _canvas.gameObject : null);
        }

        private void Show(Texture? texture, Color color)
        {
            _image.texture = texture;
            _image.color = color;
            _canvas.enabled = true;
        }

        private void ShowCamera()
        {
            if (!_isFieldOff)
            {
                return;
            }

            _isFieldOff = false;
            // The camera may have gone with its scene.
            if (_scene != null && _scene.Camera != null)
            {
                _scene.Camera.cullingMask = _cullingMask;
            }
        }

        private void DropPicture()
        {
            if (Picture != null)
            {
                RenderTexture.ReleaseTemporary(Picture);
            }

            Picture = null;
        }
    }
}
