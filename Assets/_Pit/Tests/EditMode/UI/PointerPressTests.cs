using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Tests.Support;
using Pit.UI.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Pit.Tests.UI
{
    public sealed class PointerPressTests
    {
        private EditModeInput _input = null!;
        private Mouse _mouse = null!;
        private Controls _controls = null!;
        private GameObject _object = null!;
        private TestRaycaster _raycaster = null!;

        [SetUp]
        public void SetUp()
        {
            _input = new EditModeInput();
            _mouse = InputSystem.AddDevice<Mouse>();
            _controls = new Controls();
            _controls.Start();
            _object = new GameObject("Raycaster");
            _raycaster = _object.AddComponent<TestRaycaster>();
            _raycaster.Begin();
            _raycaster.Hit = _object;
        }

        [TearDown]
        public void TearDown()
        {
            _raycaster.End();
            Object.DestroyImmediate(_object);
            // The generated Dispose destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            _controls.Dispose();
            InputSystem.RemoveDevice(_mouse);
            _input.Dispose();
        }

        /// <summary>The window focus and the item card ask in the same frame: one raycast, one answer.</summary>
        [Test]
        public void TryFind_TwiceInAFrame_RaycastsOnce_SameAnswer()
        {
            var press = new PointerPress(_controls);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(5f, 5f) }.WithButton(MouseButton.Left));
            InputSystem.Update();

            Assert.That(press.TryFind(out var first), Is.True);
            Assert.That(first, Is.SameAs(_object));
            _raycaster.Hit = null;
            Assert.That(press.TryFind(out var second), Is.True);

            Assert.That(second, Is.SameAs(_object), "the frame's answer");
            Assert.That(_raycaster.Calls, Is.EqualTo(1));
        }

        /// <summary>Says what is under the pointer, and counts the questions.</summary>
        private sealed class TestRaycaster : BaseRaycaster
        {
            public GameObject? Hit { get; set; }

            public int Calls { get; private set; }

            public override Camera eventCamera => null!;

            public void Begin()
            {
                OnEnable();
            }

            public void End()
            {
                OnDisable();
            }

            public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
            {
                Calls++;
                if (Hit != null)
                {
                    resultAppendList.Add(new RaycastResult { gameObject = Hit, module = this });
                }
            }
        }
    }
}
