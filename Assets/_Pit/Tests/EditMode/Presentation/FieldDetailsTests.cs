using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Tests.Support;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>Left Alt over the field, from the keyboard's state to what is shown, a frame at a time.</summary>
    public sealed class FieldDetailsTests
    {
        private EditModeInput _input = null!;
        private FakeScreen _screen = null!;
        private Controls _controls = null!;
        private FieldDetails _details = null!;

        [SetUp]
        public void SetUp()
        {
            _input = new EditModeInput();
            _screen = new FakeScreen(FullScreenMode.FullScreenWindow);
            _controls = new Controls();
            _controls.Start();
            _details = new FieldDetails(_controls, _screen);
            _details.Sync();
        }

        [TearDown]
        public void TearDown()
        {
            // The generated Dispose destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            _controls.Dispose();
            _input.Dispose();
        }

        [Test]
        public void Held_Shows_UntilReleased()
        {
            Assert.That(_details.IsShown, Is.False, "off at the start");

            Press(Key.LeftAlt);
            Assert.That(_details.IsShown, Is.True, "from the frame it goes down");
            NextFrame();
            Assert.That(_details.IsShown, Is.True, "as long as it is held");
            Release();

            Assert.That(_details.IsShown, Is.False);
        }

        /// <summary>However short the press: nothing is switched on by it.</summary>
        [Test]
        public void PressedAndReleasedInOneFrame_NotShown()
        {
            _input.Queue(Key.LeftAlt);
            Release();
            Assert.That(_details.IsShown, Is.False);

            NextFrame();
            Assert.That(_details.IsShown, Is.False);
        }

        [Test]
        public void FocusLost_WhileHeld_Hides()
        {
            Press(Key.LeftAlt);

            // The input system resets the keys of a window that loses the keyboard: Alt reads as released.
            _screen.IsFocused = false;
            Release();
            Assert.That(_details.IsShown, Is.False);

            _screen.IsFocused = true;
            NextFrame();
            Assert.That(_details.IsShown, Is.False, "not held after coming back");
            Press(Key.LeftAlt);
            Assert.That(_details.IsShown, Is.True, "and it works again");
        }

        /// <summary>The keys read as held through the loss and after it, as with a release that never came.</summary>
        [Test]
        public void FocusLost_ReleaseNeverSeen_NotStuckHeld()
        {
            Press(Key.LeftAlt);
            _screen.IsFocused = false;
            NextFrame();
            _screen.IsFocused = true;
            NextFrame();

            Assert.That(_details.IsShown, Is.False);
            Release();
            Assert.That(_details.IsShown, Is.False);
        }

        /// <summary>Alt+Esc brings the game back with Alt still down, which the input system then reads as a press.</summary>
        [Test]
        public void FocusBack_AltStillDown_ShowsUntilReleased()
        {
            _screen.IsFocused = false;
            NextFrame();
            _screen.IsFocused = true;
            NextFrame();

            Press(Key.LeftAlt);
            Assert.That(_details.IsShown, Is.True);
            Release();
            Assert.That(_details.IsShown, Is.False);
        }

        [Test]
        public void WhileTyping_Ignored()
        {
            var parent = new GameObject("Canvas", typeof(Canvas));
            try
            {
                var field = CreateField(parent.transform);
                Press(Key.LeftAlt);
                Assert.That(_details.IsShown, Is.True, "precondition: held");
                _input.Focus(field);
                Assert.That(_controls.IsTyping, Is.True, "precondition: the field has the keyboard");
                NextFrame();
                Assert.That(_details.IsShown, Is.False, "typing ends the hold");
                Release();

                Press(Key.LeftAlt);
                Assert.That(_details.IsShown, Is.False);
                Release();
                Assert.That(_details.IsShown, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        /// <summary>As every key of the world: not while a dialog has the keyboard.</summary>
        [Test]
        public void ModalPopupOpen_Ignored()
        {
            Press(Key.LeftAlt);
            _controls.OpenModal();
            NextFrame();
            Assert.That(_details.IsShown, Is.False, "one that opens ends the hold");
            Release();
            Press(Key.LeftAlt);
            Assert.That(_details.IsShown, Is.False);

            _controls.CloseModal();
            NextFrame();
            Assert.That(_details.IsShown, Is.False, "a press of before is not the field's");
            Release();
            Press(Key.LeftAlt);
            Assert.That(_details.IsShown, Is.True);
        }

        /// <summary>AltGr comes from Windows as left Ctrl and right Alt.</summary>
        [Test]
        public void RightAlt_Ignored()
        {
            Press(Key.RightAlt);
            Assert.That(_details.IsShown, Is.False);
            Release();
            Assert.That(_details.IsShown, Is.False);

            Press(Key.LeftCtrl, Key.RightAlt);
            Assert.That(_details.IsShown, Is.False);
            Release();
            Assert.That(_details.IsShown, Is.False);
        }

        [Test]
        public void SteadyFrames_NoAllocation()
        {
            Press(Key.LeftAlt);
            Release();
            Assert.That(() => _details.Sync(), Is.Not.AllocatingGCMemory());

            Press(Key.LeftAlt);
            Assert.That(() => _details.Sync(), Is.Not.AllocatingGCMemory(), "held");
        }

        /// <summary>A frame in which exactly these keys are down.</summary>
        private void Press(params Key[] keys)
        {
            _input.Press(keys);
            _details.Sync();
        }

        /// <summary>A frame with no key down.</summary>
        private void Release()
        {
            Press();
        }

        /// <summary>A frame without input.</summary>
        private void NextFrame()
        {
            InputSystem.Update();
            _details.Sync();
        }

        private TMP_InputField CreateField(Transform parent)
        {
            var text = new GameObject("Text").AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            var field = new GameObject("Field", typeof(RectTransform)).AddComponent<TMP_InputField>();
            field.transform.SetParent(parent, false);
            field.textComponent = text;
            return field;
        }
    }
}
