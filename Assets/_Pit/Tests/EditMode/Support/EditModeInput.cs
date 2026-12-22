using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The keyboard and the event system of a test outside play mode: the input actions are updated as in play mode, by
    /// a keyboard of its own, and a text field can take the keyboard.
    /// </summary>
    public sealed class EditModeInput : IDisposable
    {
        // The input system's own switch for such tests.
        private const string RunInEditMode = "RUN_PLAYER_UPDATES_IN_EDIT_MODE";

        private readonly Keyboard _keyboard;
        private readonly GameObject _object;
        private readonly TestEventSystem _events;

        public EditModeInput()
        {
            InputSystem.settings.SetInternalFeatureFlag(RunInEditMode, true);
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _object = new GameObject("EventSystem");
            _events = _object.AddComponent<TestEventSystem>();
            _events.Begin();
        }

        /// <summary>Whether an input method (Japanese, Chinese) is on, which the keyboard's state then carries with the keys.</summary>
        public bool IsImeSelected { get; set; }

        /// <summary>A frame in which exactly these keys are down; <see cref="Release"/> them after.</summary>
        public void Press(params Key[] keys)
        {
            Queue(keys);
            InputSystem.Update();
        }

        /// <summary>Exactly these keys go down before the next frame, whose own keys follow them in the same frame.</summary>
        public void Queue(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(IsImeSelected, keys));
        }

        /// <summary>The next frame, with no key down.</summary>
        public void Release()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(IsImeSelected));
            InputSystem.Update();
        }

        /// <summary>The field takes the keyboard, as a click on it does.</summary>
        public void Focus(TMP_InputField field)
        {
            _events.SetSelectedGameObject(field.gameObject);
            // What the player loop calls; the field starts taking keys in it.
            typeof(TMP_InputField).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(field, null);
        }

        public void Dispose()
        {
            _events.End();
            Object.DestroyImmediate(_object);
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.SetInternalFeatureFlag(RunInEditMode, false);
        }

        /// <summary>Outside play mode nobody enables it.</summary>
        private sealed class TestEventSystem : EventSystem
        {
            public void Begin()
            {
                OnEnable();
            }

            public void End()
            {
                OnDisable();
            }
        }
    }
}
