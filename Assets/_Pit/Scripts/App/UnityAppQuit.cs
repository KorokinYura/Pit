using Pit.UI.Menu;
using UnityEngine;

namespace Pit.App
{
    /// <summary>Quits the application; in the editor it leaves play mode. <see cref="Application.quitting"/> then saves, unless nothing changed since the last save.</summary>
    public sealed class UnityAppQuit : IAppQuit
    {
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
    }
}
