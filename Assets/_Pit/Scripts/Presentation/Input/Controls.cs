using System;
using System.Collections.Generic;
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
    /// EventSystem's selected TMP field, or one an added <see cref="IKeyboardTaker"/> has.
    /// </summary>
    public sealed class Controls : IStartable, ITickable, IDisposable
    {
        private readonly List<IKeyboardTaker> _takers = new List<IKeyboardTaker>();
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

        /// <summary>A UI built in a child scope adds its fields here, since it can't replace what the root scope has already injected.</summary>
        public void Add(IKeyboardTaker taker)
        {
            _takers.Add(taker);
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

        /// <summary>Whether Shift is held now (either key), which changes what a click does; never before the start.</summary>
        public bool IsShiftHeld => Actions != null && Actions.Ui.Shift.IsPressed();

        /// <summary>Takes the keyboard from the text field, as Esc does; false when none had it this frame.</summary>
        public bool TryLeaveField()
        {
            if (!IsTyping)
            {
                return false;
            }

            foreach (var taker in _takers)
            {
                if (taker.HasKeyboard)
                {
                    taker.Release();
                }
            }

            if (IsSelectedFieldFocused())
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

        private bool IsFieldFocused()
        {
            foreach (var taker in _takers)
            {
                if (taker.HasKeyboard)
                {
                    return true;
                }
            }

            return IsSelectedFieldFocused();
        }

        private bool IsSelectedFieldFocused()
        {
            var eventSystem = EventSystem.current;
            var selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            return selected != null && selected.TryGetComponent<TMP_InputField>(out var field) && field.isFocused;
        }
    }
}
