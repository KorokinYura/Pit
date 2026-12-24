using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using Pit.UI.Statistics;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using VContainer;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Statistics
{
    /// <summary>The shipped counter in the corner under each choice of the setting, over the engine's counters of the test.</summary>
    public sealed class StatisticsControllerTests
    {
        private const float Frame = 0.0625f;
        private const int FramesPerRefresh = 8;
        // By Unity's page of the FrameTimingManager.
        private const int EngineFramesLate = 4;

        private GroupPanelStage _stage = null!;

        private StatisticsView View => _stage.Statistics;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Off_ShowsNothing_ReadsNothing()
        {
            Run(FramesPerRefresh * 2);

            Assert.That(View.gameObject.activeSelf, Is.False);
            Assert.That((_stage.Counters.Starts, _stage.Counters.Reads), Is.EqualTo((0, 0)));
        }

        /// <summary>One line, refreshed twice a second; the engine's counters stay off and the graph isn't drawn.</summary>
        [Test]
        public void Fps_OneLine_NoCounters()
        {
            Choose(StatisticsDisplay.Fps);
            Run(FramesPerRefresh + FrameTimes.LeftOut - 1);
            Assert.That(View.Fps.text, Is.Empty, "the first frames are left out");
            Run(1);

            Assert.That(View.Fps.text, Is.EqualTo("16 FPS"));
            Assert.That(View.gameObject.activeSelf, Is.True);
            Assert.That(View.Details.activeSelf, Is.False);
            Assert.That(View.Graph.uvRect.x, Is.Zero, "no column was drawn");
            Assert.That((_stage.Counters.Starts, _stage.Counters.Reads), Is.EqualTo((0, 0)));

            View.Fps.SetText("mark");
            Run(FramesPerRefresh - 1);
            Assert.That(View.Fps.text, Is.EqualTo("mark"), "not written between refreshes");
            Run(1);
            Assert.That(View.Fps.text, Is.EqualTo("16 FPS"));
        }

        [Test]
        public void Details_EveryLine_GraphMovesEachFrame()
        {
            _stage.Counters.ProcessorMs = 5.2;
            _stage.Counters.GraphicsCardMs = 3.0;
            _stage.Counters.MemoryBytes = 1234L * 1024 * 1024;
            Choose(StatisticsDisplay.Details);
            Run(FramesPerRefresh + FrameTimes.LeftOut - 1);
            Assert.That(View.Graph.uvRect.x * View.Graph.texture.width, Is.EqualTo(FramesPerRefresh - 1).Within(0.01f), "a column a frame, the first ones left out");
            Run(1 + FramesPerRefresh);

            Assert.That(_stage.Counters.IsRunning, Is.True);
            Assert.That(View.Details.activeSelf, Is.True);
            Assert.That(View.Fps.text, Is.EqualTo("16 FPS"));
            Assert.That(View.Frame.text, Is.EqualTo("Frame 62.5 ms, worst 62.5 ms"));
            Assert.That(View.Times.text, Is.EqualTo("CPU 5.2 ms, GPU 3.0 ms"));
            Assert.That(View.Memory.text, Is.EqualTo("Memory 1,234 MB"));
        }

        [Test]
        public void NotGiven_IsADash_NeverZero()
        {
            Choose(StatisticsDisplay.Details);
            Run(FramesPerRefresh * 2 + FrameTimes.LeftOut);

            Assert.That(View.Times.text, Is.EqualTo("CPU -, GPU -"));
            Assert.That(View.Memory.text, Is.EqualTo("Memory -"));
        }

        /// <summary>A time that is known but rounds to nothing is a number, not a dash.</summary>
        [Test]
        public void TinyTime_IsZeroWithItsDecimal()
        {
            _stage.Counters.ProcessorMs = 0.01;
            _stage.Counters.GraphicsCardMs = 2.96;
            Choose(StatisticsDisplay.Details);
            Run(FramesPerRefresh * 2 + FrameTimes.LeftOut);

            Assert.That(View.Times.text, Is.EqualTo("CPU 0.0 ms, GPU 3.0 ms"));
        }

        [Test]
        public void Units_LivingOfTheWatchedLocation_NoLineInTheHub()
        {
            Choose(StatisticsDisplay.Details);
            _stage.Refresh();
            Run(FramesPerRefresh + FrameTimes.LeftOut);
            Assert.That(View.Units.text, Is.Empty, "the hub");

            var group = _stage.CreateGroup(2, "arena");
            _stage.Sim.Observe(group);
            _stage.Refresh();
            _stage.Units.Sync(1f);
            int enemies = _stage.Units.Visible.Count(unit => !unit.IsCharacter);
            Assert.That(_stage.Units.Visible.Count - enemies, Is.EqualTo(2), "precondition: the two are drawn");
            Run(FramesPerRefresh);

            Assert.That(View.Units.text, Is.EqualTo($"Characters 2, enemies {enemies}"));
        }

        /// <summary>Off again stops the counters; on again starts empty, without the frames from before.</summary>
        [Test]
        public void OffAndOnAgain_StartsAnew()
        {
            Choose(StatisticsDisplay.Details);
            Run(FrameTimes.LeftOut);
            _stage.StatisticsController.Refresh(4f);
            Assert.That(View.Frame.text, Does.Contain("worst 4000.0 ms"), "precondition");

            Choose(StatisticsDisplay.Off);
            Assert.That(View.gameObject.activeSelf, Is.False);
            Assert.That(_stage.Counters.IsRunning, Is.False);
            int reads = _stage.Counters.Reads;
            Run(FramesPerRefresh);
            Assert.That(_stage.Counters.Reads, Is.EqualTo(reads));

            Choose(StatisticsDisplay.Details);
            Assert.That(View.Frame.text, Is.Empty);
            Assert.That(View.Graph.uvRect.x, Is.Zero, "the graph is empty");
            Run(FramesPerRefresh + FrameTimes.LeftOut);
            Assert.That(View.Frame.text, Is.EqualTo("Frame 62.5 ms, worst 62.5 ms"));
        }

        /// <summary>The long frame of coming back to the window, or of the load, is never the worst, nor are those queued behind it.</summary>
        [Test]
        public void BackToTheWindow_OrLoaded_LongFrameLeftOut([Values] bool isLoad)
        {
            Choose(StatisticsDisplay.Details);
            Run(FramesPerRefresh);
            if (isLoad)
            {
                _stage.Load.Finish(hasFailed: false, canSave: true);
            }
            else
            {
                _stage.Screen.IsFocused = false;
                Run(1);
                _stage.Screen.IsFocused = true;
            }

            for (int i = 0; i <= FrameTimes.LeftOut; i++)
            {
                _stage.StatisticsController.Refresh(9f);
            }

            Run(FramesPerRefresh);

            Assert.That(View.Frame.text, Is.EqualTo("Frame 62.5 ms, worst 62.5 ms"));
        }

        /// <summary>The engine's times come frames late, so those of the load's frame arrive when frames count again: they are left out too.</summary>
        [Test]
        public void AfterTheLoad_ItsLateTimesLeftOut()
        {
            _stage.Counters.ProcessorMs = 5.0;
            _stage.Counters.GraphicsCardMs = 5.0;
            Choose(StatisticsDisplay.Details);
            Run(FramesPerRefresh * 2);
            _stage.Load.Finish(hasFailed: false, canSave: true);
            Run(1 + FrameTimes.LeftOut);
            _stage.Counters.ProcessorMs = 900.0;
            _stage.Counters.GraphicsCardMs = 900.0;
            Run(EngineFramesLate);
            _stage.Counters.ProcessorMs = 5.0;
            _stage.Counters.GraphicsCardMs = 5.0;
            Run(FramesPerRefresh - EngineFramesLate);
            Assert.That(View.Frame.text, Is.EqualTo("Frame 62.5 ms, worst 62.5 ms"), "refreshed");
            Assert.That(View.Times.text, Is.EqualTo("CPU -, GPU -"), "not the load's times");
            Run(FramesPerRefresh);

            Assert.That(View.Times.text, Is.EqualTo("CPU 5.0 ms, GPU 5.0 ms"));
        }

        [Test]
        public void Dispose_StopsTheCounters_FreesTheTexture()
        {
            Choose(StatisticsDisplay.Details);
            var texture = View.Graph.texture;
            Assert.That((_stage.Counters.IsRunning, texture != null), Is.EqualTo((true, true)), "precondition");
            _stage.StatisticsController.Dispose();

            Assert.That((_stage.Counters.IsRunning, texture != null), Is.EqualTo((false, false)));
        }

        /// <summary>A graph's frame writes one column; the editor's text allocates, but only at a refresh.</summary>
        [Test]
        public void BetweenRefreshes_NoAllocation([Values] StatisticsDisplay display)
        {
            Choose(display);
            Run(FramesPerRefresh + FrameTimes.LeftOut);

            Assert.That(() => Run(FramesPerRefresh - 1), Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// The canvases of 1366x768 and 1280x720 (scale 1), 1920x1080 and 2560x1080 (scale 2): whole on the screen, clear of
        /// the top bar, the group panel with its effects and the bottom bar's height, and the FPS over the windows' first places.
        /// </summary>
        [TestCase(1366f, 768f)]
        [TestCase(1280f, 720f)]
        [TestCase(960f, 540f)]
        [TestCase(1280f, 540f)]
        public void Corner_CoversNoBar(float width, float height)
        {
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(width, height);
            _stage.CreateGroup(4, "arena");
            _stage.Refresh();
            Choose(StatisticsDisplay.Details);
            Canvas.ForceUpdateCanvases();
            var screen = Bounds(canvas);
            var counter = Bounds(View);

            Assert.That(counter.xMin >= screen.xMin && counter.xMax <= screen.xMax && counter.yMin >= screen.yMin && counter.yMax <= screen.yMax, Is.True, "whole on the screen");
            foreach (var part in View.GetComponentsInChildren<Graphic>(true))
            {
                var place = Bounds(part);
                Assert.That(place.xMin >= counter.xMin && place.xMax <= counter.xMax && place.yMin >= counter.yMin && place.yMax <= counter.yMax, Is.True, part.name);
            }

            Assert.That(counter.Overlaps(Bounds(_stage.TopBar)), Is.False, "the top bar");
            Assert.That(counter.xMin, Is.GreaterThan(Bounds(_stage.View).xMax + _stage.Ui.Config.GroupEffectsWidth), "the group panel and the effects beside it");
            Assert.That(counter.yMin, Is.GreaterThan(screen.yMin + _stage.BarHeight), "the bottom bar");
            Assert.That(screen.yMax - Bounds(View.Fps).yMin, Is.LessThanOrEqualTo(_stage.Ui.Config.FreeWindowFirstPlace.y), "the FPS stay in sight over a window at its first place");
            foreach (var part in View.Details.GetComponentsInChildren<Graphic>(true))
            {
                Assert.That(screen.yMax - Bounds(part).yMax, Is.GreaterThanOrEqualTo(_stage.Ui.Config.FreeWindowFirstPlace.y), part.name + " is under such a window whole, not cut by its edge");
            }
        }

        /// <summary>The longest texts are whole, and no graphic takes the pointer.</summary>
        [Test]
        public void LongestTexts_Fit_NothingTakesThePointer()
        {
            View.Show(hasDetails: true);
            View.DrawFps(0.0001f);
            View.DrawFrame(9.9999f, 9.9999f);
            View.DrawTimes(9999.9, 9999.9);
            View.DrawMemory(99_999L * 1024 * 1024);
            View.DrawUnits(9999, 9999);

            foreach (var text in View.GetComponentsInChildren<TMP_Text>(true))
            {
                Assert.That(text.text, Is.Not.Empty, text.name);
                Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width), text.name);
            }

            Assert.That(View.GetComponentsInChildren<Graphic>(true).Select(graphic => graphic.raycastTarget), Has.All.False);
            Assert.That(View.GetComponentsInChildren<GraphicRaycaster>(true), Is.Empty);
        }

        /// <summary>The graph moves every frame on a canvas of its own, the texts on another: the rest of the interface isn't rebuilt.</summary>
        [Test]
        public void Canvases_GraphAndTextsApart_NoneSnapsAgain()
        {
            Assert.That(View.GetComponent<Canvas>(), Is.Not.Null);
            Assert.That(View.Graph.GetComponent<Canvas>(), Is.Not.Null);
            var canvases = View.GetComponentsInChildren<Canvas>(true);
            Assert.That(canvases, Has.Length.EqualTo(2));
            Assert.That(canvases.Select(canvas => (canvas.overridePixelPerfect, canvas.pixelPerfect)), Has.All.EqualTo((true, false)), "Pixel Perfect overridden off");
        }

        [Test]
        public void InTheGame_UnderTheWindows()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var ui = new UiStage();
            using var container = new GameContainer(sim, rig, ui).Builder.Build();

            var view = container.Resolve<StatisticsView>();
            var layer = container.Resolve<WindowStack>().Layer;

            Assert.That(view.transform.parent, Is.SameAs(layer.parent));
            Assert.That(view.transform.GetSiblingIndex(), Is.LessThan(layer.GetSiblingIndex()));
        }

        private void Choose(StatisticsDisplay display)
        {
            _stage.Settings.Statistics = display;
            _stage.StatisticsController.Refresh(Frame);
        }

        private void Run(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _stage.StatisticsController.Refresh(Frame);
            }
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
