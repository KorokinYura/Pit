using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>
    /// The one place a presentation object (a pooled view, the drawn map) is destroyed. It skips an object that went with
    /// its scene already: leaving play mode destroys the scene before the container disposes the views. Outside play mode
    /// Object.Destroy only logs an error, so it destroys at once there: with domain reload off, Unity clears every live
    /// pool when it is back in edit mode.
    /// </summary>
    public sealed class ViewDestroyer
    {
        public void Destroy(GameObject? root)
        {
            if (root == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(root);
            }
            else
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
