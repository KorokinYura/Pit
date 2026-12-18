using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.Tests.UI
{
    public sealed class WindowDragTests
    {
        private const float Tolerance = 0.01f;

        private UiStage _stage = null!;
        private WindowId _inventory;
        private WindowId _global;
        private WindowId _otherGlobal;
        private WindowStack _stack = null!;
        private Entity _hero;

        private float Handle => _stage.Config.WindowHandleWidth;

        [SetUp]
        public void SetUp()
        {
            _stage = new UiStage();
            _inventory = _stage.Add(1010, WindowKind.Character);
            _global = _stage.Add(1020, WindowKind.Global);
            _otherGlobal = _stage.Add(1030, WindowKind.Global);
            _stack = _stage.CreateStack();
            _hero = _stage.World.EntityManager.CreateEntity();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Drag_MovesByDeltaOverScale()
        {
            var view = Open(_hero);

            Drag(view, new Vector2(60f, -40f));

            Assert.That(Position(view), Is.EqualTo(new Vector2(60f, -40f) / UiStage.Scale));
        }

        [Test]
        public void Drag_WithTheRightButton_MovesNothing()
        {
            var view = Open(_hero);

            Drag(view, new Vector2(60f, -40f), PointerEventData.InputButton.Right);

            Assert.That(Position(view), Is.EqualTo(Vector2.zero));
        }

        /// <summary>Only a handle stays: the title's whole height, and beside the close button a part of its width.</summary>
        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(0f, -1f)]
        [TestCase(1f, 1f)]
        [TestCase(-1f, 1f)]
        [TestCase(1f, -1f)]
        [TestCase(-1f, -1f)]
        public void Window_MayLeaveEachEdge_HandleStays(float x, float y)
        {
            var view = Open(_hero);
            var start = BandOnCanvas(view);
            Assert.That(start.height, Is.EqualTo(UiStage.TitleBandHeight).Within(Tolerance), "precondition");

            Drag(view, new Vector2(x, y) * 10000f);

            var band = BandOnCanvas(view);
            var screen = ((RectTransform)_stage.Canvas.transform).rect;
            float left = x > 0f ? screen.xMax - Handle : x < 0f ? screen.xMin + Handle + UiStage.CloseWidth - band.width : start.xMin;
            float bottom = y > 0f ? screen.yMax - band.height : y < 0f ? screen.yMin : start.yMin;
            Assert.That(band.xMin, Is.EqualTo(left).Within(Tolerance));
            Assert.That(band.yMin, Is.EqualTo(bottom).Within(Tolerance));
        }

        /// <summary>A drag past the edge and back leaves the window under the pointer, as before the edge.</summary>
        [Test]
        public void Drag_PastTheEdgeAndBack_FollowsThePointer()
        {
            var view = Open(_hero);
            var drag = view.TitleBand.GetComponent<WindowDrag>();
            var pointer = new PointerEventData(null) { pressPosition = Vector2.zero, position = Vector2.zero };

            drag.OnBeginDrag(pointer);
            pointer.position = new Vector2(10000f, 0f);
            drag.OnDrag(pointer);
            pointer.position = new Vector2(20f, 0f);
            drag.OnDrag(pointer);

            Assert.That(Position(view), Is.EqualTo(new Vector2(20f, 0f) / UiStage.Scale));
        }

        [Test]
        public void ScreenShrinks_HandleComesBack()
        {
            var view = Open(_hero);
            Drag(view, new Vector2(10000f, 0f));
            _stack.Refresh(0f);

            ((RectTransform)_stage.Canvas.transform).sizeDelta = _stage.ScreenSize / 2f;
            _stack.Refresh(0f);
            _stack.Refresh(0f);

            Assert.That(BandOnCanvas(view).xMin, Is.EqualTo(_stage.ScreenSize.x / 4f - Handle).Within(Tolerance));
        }

        /// <summary>
        /// A resize across a scale step changes the pixels and the scale in different frames, so the canvas may be far too
        /// small for one frame: that must not pull the windows in.
        /// </summary>
        [Test]
        public void CanvasTooSmallForOneFrame_WindowStays()
        {
            var view = Open(_hero);
            Drag(view, new Vector2(700f, 0f));
            _stack.Refresh(0f);
            _stack.Refresh(0f);
            var position = Position(view);

            ((RectTransform)_stage.Canvas.transform).sizeDelta = _stage.ScreenSize / 2f;
            _stack.Refresh(0f);
            ((RectTransform)_stage.Canvas.transform).sizeDelta = _stage.ScreenSize;
            _stack.Refresh(0f);
            _stack.Refresh(0f);

            Assert.That(Position(view), Is.EqualTo(position));
        }

        [Test]
        public void Drag_RightButtonPressedMeanwhile_GoesOn()
        {
            var view = Open(_hero);
            var drag = view.TitleBand.GetComponent<WindowDrag>();
            var left = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            var right = new PointerEventData(null) { button = PointerEventData.InputButton.Right };

            drag.OnBeginDrag(left);
            left.position = new Vector2(20f, 0f);
            drag.OnDrag(left);
            drag.OnBeginDrag(right);
            right.position = new Vector2(500f, 0f);
            drag.OnDrag(right);
            left.position = new Vector2(60f, 0f);
            drag.OnDrag(left);

            Assert.That(Position(view), Is.EqualTo(new Vector2(60f, 0f) / UiStage.Scale));
        }

        /// <summary>A drag held through the window's close and its pooled view's next opening moves nothing.</summary>
        [Test]
        public void DragBegunBeforeClose_DragAfterReopen_MovesNothing()
        {
            var view = Open(_hero);
            var drag = view.TitleBand.GetComponent<WindowDrag>();
            var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            drag.OnBeginDrag(pointer);
            _stack.TryCloseFocused();

            var again = Open(_hero);
            Assert.That(again, Is.SameAs(view), "precondition: the pooled view");
            pointer.position = new Vector2(60f, -40f);
            drag.OnDrag(pointer);

            Assert.That(Position(again), Is.EqualTo(Vector2.zero));
            _stack.TryCloseFocused();
            Assert.That(Position(Open(_hero)), Is.EqualTo(Vector2.zero), "nothing was kept as its place");
        }

        [Test]
        public void Reopen_SameSession_KeepsPosition()
        {
            var view = Open(_hero);
            Drag(view, new Vector2(60f, -40f));
            var position = Position(view);
            _stack.TryCloseFocused();

            Assert.That(Position(Open(_hero)), Is.EqualTo(position));
            _stack.TryCloseFocused();
            Assert.That(Position(Open(_stage.World.EntityManager.CreateEntity())), Is.EqualTo(Vector2.zero), "another character's window has its own place");
        }

        [TestCase(1f, 0f)]
        [TestCase(-1f, -1f)]
        public void Reopen_OffTheScreen_KeepsPosition(float x, float y)
        {
            var view = Open(_hero);
            Drag(view, new Vector2(x, y) * 10000f);
            var position = Position(view);
            var band = BandOnCanvas(view);
            var screen = ((RectTransform)_stage.Canvas.transform).rect;
            Assert.That(x > 0f ? band.xMax > screen.xMax : band.xMin < screen.xMin, Is.True, "precondition: off the screen");
            _stack.TryCloseFocused();

            Assert.That(Position(Open(_hero)), Is.EqualTo(position));
        }

        [Test]
        public void GlobalWindow_Moved_ReopensWhereItWas()
        {
            var view = OpenGlobal();
            Assert.That(Position(view), Is.EqualTo(Vector2.zero), "in the middle the first time");
            Drag(view, new Vector2(60f, -40f));
            var position = Position(view);
            Assert.That(position, Is.EqualTo(new Vector2(60f, -40f) / UiStage.Scale));

            _stack.Open(_otherGlobal);
            Assert.That(_stack.IsOpen(_global), Is.False, "still one at a time");

            Assert.That(Position(OpenGlobal()), Is.EqualTo(position));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MovedGlobalWindow_KeptOnScreen_WhenCanvasShrinks(bool isOpen)
        {
            var view = OpenGlobal();
            Drag(view, new Vector2(10000f, -10000f));
            _stack.Refresh(0f);
            if (!isOpen)
            {
                _stack.TryCloseFocused();
            }

            ((RectTransform)_stage.Canvas.transform).sizeDelta = _stage.ScreenSize / 2f;
            if (!isOpen)
            {
                view = OpenGlobal();
            }

            _stack.Refresh(0f);
            _stack.Refresh(0f);

            var band = BandOnCanvas(view);
            Assert.That(band.xMin, Is.EqualTo(_stage.ScreenSize.x / 4f - Handle).Within(Tolerance));
            Assert.That(band.yMin, Is.EqualTo(-_stage.ScreenSize.y / 4f).Within(Tolerance));
        }

        /// <summary>An odd number of pixels at scale 2 puts the canvas's edges and middle between whole units.</summary>
        [TestCase(0f, 0f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(1f, 1f)]
        public void MovedWindow_StaysOnWholeUnits(float wider, float higher)
        {
            ((RectTransform)_stage.Canvas.transform).sizeDelta = _stage.ScreenSize + new Vector2(wider, higher);
            var view = Open(_hero);
            AssertOnWholeUnits(view);

            Drag(view, new Vector2(33f, -21f));
            AssertOnWholeUnits(view);

            Drag(view, new Vector2(10000f, 10000f));
            AssertOnWholeUnits(view);
            var band = BandOnCanvas(view);
            var screen = ((RectTransform)_stage.Canvas.transform).rect;
            Assert.That(band.xMin, Is.LessThanOrEqualTo(screen.xMax - Handle + Tolerance));
            Assert.That(band.yMax, Is.LessThanOrEqualTo(screen.yMax + Tolerance));
        }

        private WindowView OpenGlobal()
        {
            return ((TestWindow)_stack.Open(_global)).View;
        }

        private WindowView Open(Entity character)
        {
            return ((TestWindow)_stack.Open(_inventory, character)).View;
        }

        private Vector2 Position(WindowView view)
        {
            return ((RectTransform)view.transform).anchoredPosition;
        }

        private void Drag(WindowView view, Vector2 screenDelta, PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            _stage.DragTitle(view, screenDelta, button);
        }

        /// <summary>From the canvas's bottom left corner.</summary>
        private void AssertOnWholeUnits(WindowView view)
        {
            var canvas = (RectTransform)_stage.Canvas.transform;
            var corner = (Vector2)view.Rect.localPosition + view.Rect.rect.min - canvas.rect.min;
            Assert.That(corner.x, Is.EqualTo(Mathf.Round(corner.x)).Within(Tolerance));
            Assert.That(corner.y, Is.EqualTo(Mathf.Round(corner.y)).Within(Tolerance));
        }

        private Rect BandOnCanvas(WindowView view)
        {
            var corners = new Vector3[4];
            view.TitleBand.GetWorldCorners(corners);
            Vector2 min = _stage.Canvas.transform.InverseTransformPoint(corners[0]);
            Vector2 max = _stage.Canvas.transform.InverseTransformPoint(corners[2]);
            return new Rect(min, max - min);
        }
    }
}
