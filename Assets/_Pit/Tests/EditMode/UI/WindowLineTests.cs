using NUnit.Framework;
using Pit.UI;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.Tests.UI
{
    /// <summary>The window's line of the village windows: what it says, for UiConfig.RejectionSeconds from when it was said.</summary>
    public sealed class WindowLineTests
    {
        private UiConfig _config = null!;
        private WindowLine _line = null!;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<UiConfig>();
            _config.RejectionSeconds = 3f;
            _line = new WindowLine(_config);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void Say_Shown_ClearedRejectionSecondsLater()
        {
            _line.Advance(10f);
            _line.Say("Locked.", false);
            Assert.That((_line.Text, _line.IsSuccess), Is.EqualTo(("Locked.", false)));

            _line.Advance(12.9f);
            Assert.That(_line.Text, Is.EqualTo("Locked."), "still within its time");
            _line.Advance(13f);
            Assert.That(_line.Text, Is.Empty, "gone");
        }

        [Test]
        public void Success_Kept_UntilAnotherLine()
        {
            _line.Say("Made: 1 x Long sword.", true);
            Assert.That(_line.IsSuccess, Is.True);
            _line.Say("Not enough items.", false);
            Assert.That((_line.Text, _line.IsSuccess), Is.EqualTo(("Not enough items.", false)));
        }

        /// <summary>The rule of every village window: the same words said again count their time from the second saying.</summary>
        [Test]
        public void SameTextAgain_RestartsItsTime()
        {
            _line.Advance(0f);
            _line.Say("Locked.", false);
            _line.Advance(2f);
            _line.Say("Locked.", false);

            _line.Advance(4f);
            Assert.That(_line.Text, Is.EqualTo("Locked."), "timed from the second saying");
            _line.Advance(5f);
            Assert.That(_line.Text, Is.Empty);
        }

        [Test]
        public void Empty_SaysNothing_LineKept()
        {
            _line.Advance(0f);
            _line.Say("Locked.", false);
            _line.Advance(2f);
            _line.Say("", true);

            Assert.That((_line.Text, _line.IsSuccess), Is.EqualTo(("Locked.", false)));
            _line.Advance(3f);
            Assert.That(_line.Text, Is.Empty, "its time not restarted");
        }
    }
}
