using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>Draws what a camera sees once more, out of turn. Behind an interface so that tests need no graphics card.</summary>
    public interface ICameraRenderer
    {
        /// <summary>
        /// The picture, of the camera's size and without the overlay interface; null where nothing can be drawn. The caller gives it
        /// back with <see cref="RenderTexture.ReleaseTemporary"/>.
        /// </summary>
        RenderTexture? Draw(Camera camera);
    }
}
