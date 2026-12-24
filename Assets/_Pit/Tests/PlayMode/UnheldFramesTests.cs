using NUnit.Framework;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    public sealed class UnheldFramesTests
    {
        private int _vSync;
        private int _frameRate;
        private bool _runInBackground;

        [SetUp]
        public void SetUp()
        {
            _vSync = QualitySettings.vSyncCount;
            _frameRate = Application.targetFrameRate;
            _runInBackground = Application.runInBackground;
        }

        [TearDown]
        public void TearDown()
        {
            QualitySettings.vSyncCount = _vSync;
            Application.targetFrameRate = _frameRate;
            Application.runInBackground = _runInBackground;
        }

        [Test]
        public void HoldsNothingBackWhileItLives_ThenPutsBackWhatThereWas()
        {
            QualitySettings.vSyncCount = 2;
            Application.targetFrameRate = 45;
            Application.runInBackground = false;

            using (new UnheldFrames())
            {
                Assert.That((QualitySettings.vSyncCount, Application.targetFrameRate, Application.runInBackground), Is.EqualTo((0, -1, true)));
            }

            Assert.That((QualitySettings.vSyncCount, Application.targetFrameRate, Application.runInBackground), Is.EqualTo((2, 45, false)));
        }
    }
}
