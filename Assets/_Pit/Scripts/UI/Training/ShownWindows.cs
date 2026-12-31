using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>
    /// The windows come with the training: one that a step of <see cref="UiConfig.TrainingSteps"/> names is there once the step's
    /// quest is taken or claimed, one no step names always, and all are after the training, so no save locks a window.
    /// </summary>
    public sealed class ShownWindows : ITrainingWindows
    {
        private readonly TrainingProgress _training;
        private readonly UiConfig _config;
        private readonly Dictionary<WindowId, ContentId> _quests = new Dictionary<WindowId, ContentId>();

        public ShownWindows(TrainingProgress training, UiConfig config)
        {
            _training = training;
            _config = config;
            foreach (var step in config.TrainingSteps)
            {
                foreach (var window in step.Windows)
                {
                    _quests.Add(window, new ContentId(step.Quest.name));
                }
            }
        }

        public bool HasPlate => !_training.IsFinished;

        public float PlateReach => HasPlate ? _config.QuestPlatePrefab.WidthFromEdge : 0f;

        public Vector2 FreeWindowFirstPlace => HasPlate ? _config.TrainingWindowFirstPlace : _config.FreeWindowFirstPlace;

        public bool IsShown(WindowId id)
        {
            return !_quests.TryGetValue(id, out var quest) || _training.HasBegun(quest) || _training.IsFinished;
        }
    }
}
