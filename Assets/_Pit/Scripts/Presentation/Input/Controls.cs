using System;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The one owner of the game's input actions: the world's and the UI's input read them here. While the player types
    /// in a text field the keyboard is the field's: every reader of a key asks <see cref="IsPressed"/>, apart from the
    /// modal popups' own keys (Esc, and Enter on the save message), read while the popup is open. A text field is the
    /// EventSystem's selected TMP field.
    /// </summary>
    public sealed class Controls : IStartable, ITickable, IDisposable
    {
        // A field is left in the middle of a frame (by Enter, Esc or a click); that frame's keys are still its.
        private bool _wasTyping;
        // The modal popups open now.
        private int _modals;

        /// <summary>The enabled actions; null before the start and after the end.</summary>
        public PitControls? Actions { get; private set; }

        /// <summary>A text field has the keyboard, or had it when this frame started.</summary>
        public bool IsTyping => _wasTyping || IsFieldFocused();

        public void Start()
        {
            // Created here, not in the constructor: building the container doesn't start the input.
            Actions = new PitControls();
            Actions.World.Enable();
            Actions.Ui.Enable();
        }

        /// <summary>A modal popup has the keyboard: one or more are open.</summary>
        public bool IsModal => _modals > 0;

        /// <summary>A modal popup opened; each closes with <see cref="CloseModal"/>, so two never clear each other's hold.</summary>
        public void OpenModal()
        {
            _modals++;
        }

        public void CloseModal()
        {
            if (_modals > 0)
            {
                _modals--;
            }
        }

        /// <summary>The frame's start, before the event system and every reader.</summary>
        public void Tick()
        {
            _wasTyping = IsFieldFocused();
        }

        /// <summary>Whether a key of the game went down this frame; never while the player types or a modal popup is open.</summary>
        public bool IsPressed(InputAction key)
        {
            return key.WasPerformedThisFrame() && !IsTyping && !IsModal;
        }

        /// <summary>Whether a key other than <paramref name="key"/>'s, or a mouse button, is down now or went down this frame.</summary>
        public bool IsAnotherDown(InputAction key)
        {
            if (Actions == null)
            {
                return false;
            }

            var mouse = Actions.Ui.Press;
            if (mouse.IsPressed() || mouse.WasPressedThisFrame())
            {
                return true;
            }

            var keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return false;
            }

            // Reading wasPressedThisFrame registers a key for it once, the first time; each read after that is cheap.
            foreach (var other in keyboard.allKeys)
            {
                // A synthetic one is no key: an input method that is on reads as one held down. Pressed and released between
                // two frames counts too.
                if (!other.synthetic && (other.isPressed || other.wasPressedThisFrame) && !IsKeyOf(key, other))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether Shift is held now (either key), which changes what a click does; never before the start.</summary>
        public bool IsShiftHeld => Actions != null && Actions.Ui.Shift.IsPressed();

        /// <summary>Takes the keyboard from the text field, as Esc does; false when none had it this frame.</summary>
        public bool TryLeaveField()
        {
            if (!IsTyping)
            {
                return false;
            }

            if (IsFieldFocused())
            {
                // As the event system does for Esc, if it hasn't done it yet this frame.
                var eventSystem = EventSystem.current;
                ExecuteEvents.Execute(eventSystem.currentSelectedGameObject, new BaseEventData(eventSystem), ExecuteEvents.cancelHandler);
                eventSystem.SetSelectedGameObject(null);
            }

            return true;
        }

        public void Dispose()
        {
            if (Actions == null)
            {
                return;
            }

            // The generated finalizer asserts that every map is disabled.
            Actions.World.Disable();
            Actions.Ui.Disable();
            Actions.Dispose();
            Actions = null;
        }

        private bool IsKeyOf(InputAction action, InputControl key)
        {
            foreach (var control in action.controls)
            {
                if (control == key)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsFieldFocused()
        {
            var eventSystem = EventSystem.current;
            var selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            return selected != null && selected.TryGetComponent<TMP_InputField>(out var field) && field.isFocused;
        }
    }
}
