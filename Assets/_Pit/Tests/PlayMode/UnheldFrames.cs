using System;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// While it lives, nothing in Unity holds the frames back: no vertical sync, no frame rate limit, and an unfocused window
    /// runs on. <see cref="Dispose"/> puts back what there was.
    /// </summary>
    public sealed class UnheldFrames : IDisposable
    {
        private readonly int _vSyncBefore = QualitySettings.vSyncCount;
        private readonly int _frameRateBefore = Application.targetFrameRate;
        private readonly bool _runInBackgroundBefore = Application.runInBackground;

        public UnheldFrames()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
        }

        public void Dispose()
        {
            QualitySettings.vSyncCount = _vSyncBefore;
            Application.targetFrameRate = _frameRateBefore;
            Application.runInBackground = _runInBackgroundBefore;
        }
    }
}
