using System;
using Pit.ContentAssets;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>What the interface adds to a quest of the training.</summary>
    [Serializable]
    public sealed class TrainingStep
    {
        public QuestAsset Quest = null!;
        [Tooltip("The controls the step needs, from the top. The tallest step has to leave room above UiConfig.TrainingWindowFirstPlace.")]
        public TrainingControl[] Controls = Array.Empty<TrainingControl>();
        [Tooltip("The windows that are there from the moment this quest is taken.")]
        public WindowId[] Windows = Array.Empty<WindowId>();
    }
}
