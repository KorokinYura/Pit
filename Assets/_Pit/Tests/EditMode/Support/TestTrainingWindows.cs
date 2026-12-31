using System.Collections.Generic;
using Pit.UI;
using Pit.UI.Training;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>After the training, every window there and first opened at its usual place, but for what a test hides and with <see cref="HasPlate"/>.</summary>
    public sealed class TestTrainingWindows : ITrainingWindows
    {
        private readonly UiConfig _config;

        public TestTrainingWindows(UiConfig config)
        {
            _config = config;
        }

        public HashSet<WindowId> Hidden { get; } = new HashSet<WindowId>();

        /// <summary>Set for a training that still lasts.</summary>
        public bool HasPlate { get; set; }

        public float PlateReach => HasPlate ? _config.QuestPlatePrefab.WidthFromEdge : 0f;

        public Vector2 FreeWindowFirstPlace => HasPlate ? _config.TrainingWindowFirstPlace : _config.FreeWindowFirstPlace;

        public bool IsShown(WindowId id)
        {
            return !Hidden.Contains(id);
        }
    }
}
