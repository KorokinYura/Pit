using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Menu;
using Pit.UI.Settings;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.Tests.UI.Menu
{
    /// <summary>Where the shipped menu's frames and its settings window stand on canvases of any size.</summary>
    public sealed class MenuPlacesTests
    {
        private const float Tolerance = 0.01f;

        private UiStage _ui = null!;
        private MenuView _view = null!;
        private SettingsView _settings = null!;
        private MenuPlaces _places = null!;

        [SetUp]
        public void SetUp()
        {
            _ui = new UiStage();
            try
            {
                _ui.UseShippedWindows();
                var canvas = _ui.Canvas.transform;
                var tooltip = Object.Instantiate(_ui.Config.TooltipPrefab, canvas, false);
                tooltip.Attach(_ui.Config);
                _view = Object.Instantiate(_ui.Config.MenuPrefab, canvas, false);
                _view.Attach(_ui.Config, tooltip);
                _settings = Object.Instantiate(_ui.Config.WindowPrefabs.Single(window => window.Id == WindowId.Settings).Prefab, canvas, false).GetComponent<SettingsView>();
                var catalog = new SettingsCatalog(TestSettings.Make(), new SettingsDefaults(TestSettings.Make()), new FakeScreen(FullScreenMode.FullScreenWindow));
                _settings.Attach(_ui.Config, tooltip, catalog.Categories);
                _places = new MenuPlaces(_view, _settings, _ui.Canvas, _ui.Config);
            }
            catch
            {
                // NUnit skips the tear-down when the set-up throws.
                _ui.Dispose();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _ui.Dispose();
        }

        [TestCase(960f, 540f)]
        [TestCase(1367f, 769f)]
        [TestCase(683.5f, 384.5f)]
        public void EveryFrame_InTheMiddle_OnWholeUnits(float width, float height)
        {
            Resize(width, height);

            foreach (var frame in Frames())
            {
                var place = OnCanvas(frame);
                Assert.That((place.xMin % 1f, place.yMin % 1f), Is.EqualTo((0f, 0f)), $"{frame.name} at {place.position}");
                Assert.That(place.center.x, Is.EqualTo(width / 2f).Within(1f), frame.name);
            }

            Assert.That(OnCanvas(_view.Main).center.y, Is.EqualTo(height / 2f).Within(1f));
        }

        [Test]
        public void SizeChanges_FramesSettleAgain()
        {
            Resize(1367f, 769f);
            Resize(960f, 540f);

            Assert.That(_view.Main.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(OnCanvas(_settings.Frame.Rect).center, Is.EqualTo(new Vector2(480f, 270f)));
        }

        /// <summary>As every window of the game: by its title, and it stays there.</summary>
        [Test]
        public void Settings_DraggedByTheTitle_StaysWhereItWasPut()
        {
            Resize(960f, 540f);
            var start = OnCanvas(_settings.Frame.Rect).position;

            Drag(new Vector2(41f, -30f));
            _settings.gameObject.SetActive(false);
            _places.Sync();
            _settings.gameObject.SetActive(true);
            _places.Sync();

            var moved = OnCanvas(_settings.Frame.Rect).position;
            Assert.That(moved - start, Is.EqualTo(new Vector2(21f, -15f)), "on whole units");
        }

        [Test]
        public void Settings_DraggedPastAnEdge_OrTheScreenShrinks_HandleStays()
        {
            Resize(960f, 540f);
            Drag(new Vector2(10000f, 0f));
            Assert.That(OnCanvas(_settings.Frame.TitleBand).xMin, Is.EqualTo(960f - _ui.Config.WindowHandleWidth).Within(Tolerance));

            Resize(700f, 400f);

            Assert.That(OnCanvas(_settings.Frame.TitleBand).xMin, Is.EqualTo(700f - _ui.Config.WindowHandleWidth).Within(Tolerance));
        }

        /// <summary>A resize across a scale step leaves the canvas far too small for one frame: that moves nothing.</summary>
        [Test]
        public void CanvasTooSmallForOneFrame_SettingsStay()
        {
            Resize(960f, 540f);
            Drag(new Vector2(700f, 0f));
            var place = OnCanvas(_settings.Frame.Rect).position;

            ((RectTransform)_ui.Canvas.transform).sizeDelta = new Vector2(480f, 270f);
            _places.Sync();
            Resize(960f, 540f);

            Assert.That(OnCanvas(_settings.Frame.Rect).position, Is.EqualTo(place));
        }

        private IEnumerable<RectTransform> Frames()
        {
            return new[] { _view.Title.rectTransform, _view.Main, _view.Slots, (RectTransform)_view.Credits.transform, _settings.Frame.Rect };
        }

        /// <summary>The canvas at this size, for as long as the menu waits before it trusts it.</summary>
        private void Resize(float width, float height)
        {
            ((RectTransform)_ui.Canvas.transform).sizeDelta = new Vector2(width, height);
            _places.Sync();
            _places.Sync();
        }

        /// <param name="pixels">The pointer's way on the screen.</param>
        private void Drag(Vector2 pixels)
        {
            var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(_settings.Frame.TitleBand.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = pixels;
            ExecuteEvents.Execute(_settings.Frame.TitleBand.gameObject, pointer, ExecuteEvents.dragHandler);
        }

        /// <summary>From the canvas's bottom left, in its units.</summary>
        private Rect OnCanvas(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var canvas = (RectTransform)_ui.Canvas.transform;
            var min = (Vector2)canvas.InverseTransformPoint(corners[0]) - canvas.rect.min;
            var max = (Vector2)canvas.InverseTransformPoint(corners[2]) - canvas.rect.min;
            // A float's rounding is not half a unit.
            return Rect.MinMaxRect(Mathf.Round(min.x * 100f) / 100f, Mathf.Round(min.y * 100f) / 100f, Mathf.Round(max.x * 100f) / 100f, Mathf.Round(max.y * 100f) / 100f);
        }
    }
}
