using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Map
{
    /// <summary>Draws a camera through the render pipeline, as it would draw it to the screen in this frame.</summary>
    public sealed class CameraRenderer : ICameraRenderer
    {
        // As the test pictures' targets: what the tall grass must not cover is drawn by depth.
        private const int DepthBits = 24;

        private readonly RenderPipeline.StandardRequest _request = new RenderPipeline.StandardRequest();

        public RenderTexture? Draw(Camera camera)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || camera.pixelWidth <= 0 || camera.pixelHeight <= 0)
            {
                return null;
            }

            // Without an alpha channel: what the camera leaves in it would make the picture see-through.
            var target = RenderTexture.GetTemporary(camera.pixelWidth, camera.pixelHeight, DepthBits, RenderTextureFormat.RGB111110Float);
            var previous = camera.targetTexture;
            bool isDrawn = false;
            _request.destination = target;
            try
            {
                if (RenderPipeline.SupportsRenderRequest(camera, _request))
                {
                    RenderPipeline.SubmitRenderRequest(camera, _request);
                    isDrawn = true;
                }
            }
            finally
            {
                // Before the texture goes: a request that failed halfway may have left the camera drawing into it.
                camera.targetTexture = previous;
                _request.destination = null;
                if (!isDrawn)
                {
                    RenderTexture.ReleaseTemporary(target);
                }
            }

            return isDrawn ? target : null;
        }
    }
}
