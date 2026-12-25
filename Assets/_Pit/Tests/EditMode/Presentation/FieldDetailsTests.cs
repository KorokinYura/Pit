using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Tests.Support;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>Left Alt over the field, from the keyboard's state to what is shown, a frame at a time.</summary>
    public sealed class FieldDetailsTests
    {
        private const float TapSeconds = 0.25f;
        private const float Frame = 0.02f;

        private EditModeInput _input = null!;
        private FakeScreen _screen = null!;
        private PresentationConfig _config = null!;
        private Controls _controls = null!;
        private FieldDetails _details = null!;
        private float _now;

        [SetUp]
        public void SetUp()
        {
            _now = 10f;
            _input = new EditModeInput();
            _screen = new FakeScreen(FullScreenMode.FullScreenWindow);
            _config = ScriptableObject.CreateInstance<PresentationConfig>();
            _config.DetailsTapSeconds = TapSeconds;
            _controls = new Controls();
            _controls.Start();
            _details = new FieldDetails(_controls, _screen, _config);
            _details.Sync(_now);
        }

        [TearDown]
        public void TearDown()
        {
            // The generated Dispose destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            _controls.Dispose();
            Object.DestroyImmediate(_config);
            _input.Dispose();
        }

        [Test]
        public void Held_Shows_ReleasedLate_Hides()
        {
            Assert.That(_details.IsShown, Is.False, "off at the start");

            Press(Key.LeftAlt);
            Assert.That((_details.IsShown, _details.IsHeld), Is.EqualTo((true, true)), "from the frame it goes down");
            NextFrame(TapSeconds);
            Assert.That((_details.IsShown, _details.IsHeld), Is.EqualTo((true, true)), "as long as it is held");
            Release();

            Assert.That((_details.IsShown, _details.IsHeld), Is.EqualTo((false, false)));
        }

        [Test]
        public void Tap_TogglesOn_SecondTapOff()
        {
            Tap();
            Assert.That(_details.IsShown, Is.True, "stays after the tap");
            Assert.That(_details.IsHeld, Is.False, "though the key is up");
            NextFrame(10f);
            Assert.That(_details.IsShown, Is.True);

            Tap();
            Assert.That(_details.IsShown, Is.False);
        }

        [Test]
        public void ToggledOn_HeldAndReleasedLate_StaysOn()
        {
            Tap();

            Press(Key.LeftAlt);
            NextFrame(TapSeconds);
            Assert.That((_details.IsShown, _details.IsHeld), Is.EqualTo((true, true)));
            Release();

            Assert.That((_details.IsShown, _details.IsHeld), Is.EqualTo((true, false)), "only a tap switches it off");
        }

        [Test]
        public void AltEnter_DoesNotToggle()
        {
            Press(Key.LeftAlt);
            Press(Key.LeftAlt, Key.Enter);
            Press(Key.LeftAlt);
            Release();

            Assert.That(_details.IsShown, Is.False);
        }

        /// <summary>Alt and Shift switch the keyboard's language in Windows, in either order; the last key up may be Alt.</summary>
        [Test]
        public void OtherKeyAlreadyDown_DoesNotToggle()
        {
            Press(Key.LeftShift);
            Press(Key.LeftShift, Key.LeftAlt);
            Press(Key.LeftAlt);
            Release();

            Assert.That(_details.IsShown, Is.False);
        }

        /// <summary>A hitch (the window's switch itself): the other key went down and up between two frames.</summary>
        [Test]
        public void OtherKeyDownAndUpInOneFrame_DoesNotToggle()
        {
            Press(Key.LeftAlt);
            _input.Queue(Key.LeftAlt, Key.Enter);
            Release();

            Assert.That(_details.IsShown, Is.False);
        }

        [Test]
        public void MouseButtonWhileHeld_DoesNotToggle()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                Press(Key.LeftAlt);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                Press(Key.LeftAlt);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                Press(Key.LeftAlt);
                Release();

                Assert.That(_details.IsShown, Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        [Test]
        public void TapWithinOneFrame_Toggles()
        {
            _input.Queue(Key.LeftAlt);
            Release();

            Assert.That(_details.IsShown, Is.True);
        }

        /// <summary>An input method that is on reads as a key held down (<c>IMESelectedObsoleteKey</c>); it is none.</summary>
        [Test]
        public void InputMethodOn_TapToggles()
        {
            _input.IsImeSelected = true;
            Release();
            Assert.That(Keyboard.current.imeSelected.isPressed, Is.True, "precondition: the input method is on");

            Tap();

            Assert.That(_details.IsShown, Is.True);
        }

        [Test]
        public void FocusLost_WhileHeld_HidesAndDoesNotToggle()
        {
            Press(Key.LeftAlt);

            // The input system resets the keys of a window that loses the keyboard: Alt reads as released.
            _screen.IsFocused = false;
            Release();
            Assert.That((_details.IsShown, _details.IsHeld), Is.EqualTo((false, false)), "hidden, and the release is no tap");
            NextFrame(1f);
            Assert.That(_details.IsShown, Is.False);

            _screen.IsFocused = true;
            NextFrame(Frame);
            Assert.That(_details.IsShown, Is.False, "not held after coming back");

            NextFrame(1f);
            Tap();
            Assert.That(_details.IsShown, Is.True, "and it works again");
        }

        /// <summary>The keys read as held through the loss and after it, as with a release that never came.</summary>
        [Test]
        public void FocusLost_ReleaseNeverSeen_NotStuckHeld()
        {
            Press(Key.LeftAlt);
            _screen.IsFocused = false;
            NextFrame(Frame);
            _screen.IsFocused = true;
            NextFrame(1f);

            Assert.That(_details.IsShown, Is.False);
            Release();
            Assert.That(_details.IsShown, Is.False);
        }

        /// <summary>Alt+Esc brings the game back with Alt still down, which the input system then reads as a press.</summary>
        [Test]
        public void FocusBack_AltStillDown_ReleaseDoesNotToggle()
        {
            _screen.IsFocused = false;
            NextFrame(Frame);
            _screen.IsFocused = true;
            NextFrame(Frame);

            Press(Key.LeftAlt);
            Release();

            Assert.That(_details.IsShown, Is.False);
        }

        [Test]
        public void FocusLost_ToggledOn_StaysOn()
        {
            Tap();
            _screen.IsFocused = false;
            NextFrame(1f);

            Assert.That(_details.IsShown, Is.True);
        }

        [Test]
        public void WhileTyping_Ignored()
        {
            var parent = new GameObject("Canvas", typeof(Canvas));
            try
            {
                var field = CreateField(parent.transform);
                _input.Focus(field);
                Assert.That(_controls.IsTyping, Is.True, "precondition: the field has the keyboard");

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
            NextFrame(Frame);
            Assert.That(_details.IsShown, Is.False, "one that opens ends the hold");
            Release();
            Tap();
            Assert.That(_details.IsShown, Is.False);

            _controls.CloseModal();
            Tap();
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
            _now += Frame;
            Assert.That(() => _details.Sync(_now), Is.Not.AllocatingGCMemory());

            Press(Key.LeftAlt);
            _now += Frame;
            Assert.That(() => _details.Sync(_now), Is.Not.AllocatingGCMemory(), "held");
        }

        private void Tap()
        {
            Press(Key.LeftAlt);
            Release();
        }

        /// <summary>A frame in which exactly these keys are down.</summary>
        private void Press(params Key[] keys)
        {
            _input.Press(keys);
            _now += Frame;
            _details.Sync(_now);
        }

        /// <summary>A frame with no key down.</summary>
        private void Release()
        {
            Press();
        }

        /// <summary>A frame without input, <paramref name="seconds"/> after the last one.</summary>
        private void NextFrame(float seconds)
        {
            InputSystem.Update();
            _now += seconds;
            _details.Sync(_now);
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
