using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>What the training changes about the windows: which are there yet, and where a free one first opens.</summary>
    public interface ITrainingWindows
    {
        /// <summary>Whether the window's button, its key and every other way to it are there.</summary>
        bool IsShown(WindowId id);

        /// <summary>The quest plate stands in the top right corner; false after the training.</summary>
        bool HasPlate { get; }

        /// <summary>How far the quest plate reaches from the canvas's right edge; 0 without it.</summary>
        float PlateReach { get; }

        /// <summary>Its top right corner from the canvas's top right: under the quest plate while that is there.</summary>
        Vector2 FreeWindowFirstPlace { get; }
    }
}
