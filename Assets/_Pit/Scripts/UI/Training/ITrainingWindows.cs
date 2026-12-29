using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>What the training changes about the windows: which are there yet, and where a free one first opens.</summary>
    public interface ITrainingWindows
    {
        /// <summary>Whether the window's button, its key and every other way to it are there.</summary>
        bool IsShown(WindowId id);

        /// <summary>Its top right corner from the canvas's top right: under the quest plate while that is there.</summary>
        Vector2 FreeWindowFirstPlace { get; }
    }
}
