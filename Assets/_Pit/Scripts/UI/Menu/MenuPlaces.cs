using System.Linq;
using Pit.UI.Settings;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Menu
{
    /// <summary>
    /// Where the menu's frames stand: in the middle, on whole canvas units, or their pixels would be uneven on a canvas of an
    /// odd size. The settings window is moved by its title, as in the game (<see cref="WindowDrag"/>), and stays where it was
    /// put while the menu is open.
    /// </summary>
    public sealed class MenuPlaces
    {
        private readonly RectTransform _canvas;
        private readonly RectTransform _settings;
        private readonly WindowDrag _drag;
        // The frames with their places from the canvas's middle, as the prefab has them.
        private readonly (RectTransform Frame, Vector2 Place)[] _frames;
        private bool _isMoved;
        // The canvas's size in the last frame, and the one everything stands on.
        private Vector2 _lastSize;
        private Vector2? _placedSize;

        public MenuPlaces(MenuView menu, SettingsView settings, Canvas canvas, UiConfig config)
        {
            _canvas = (RectTransform)canvas.transform;
            _settings = settings.Frame.Rect;
            _drag = settings.Frame.TitleBand.gameObject.AddComponent<WindowDrag>();
            _drag.Attach(settings.Frame, canvas, config.WindowHandleWidth, () => _isMoved = true);
            _frames = new[] { menu.Title.rectTransform, menu.Main, menu.Slots, (RectTransform)menu.Credits.transform }.Select(frame => (frame, frame.anchoredPosition)).ToArray();
        }

        /// <summary>
        /// Every frame: places everything again once the canvas has a new size for two frames, since a resize across a scale
        /// step leaves it far too small for one.
        /// </summary>
        public void Sync()
        {
            var size = _canvas.rect.size;
            bool isSettled = _placedSize == null || size == _lastSize;
            _lastSize = size;
            if (!isSettled || size == _placedSize)
            {
                return;
            }

            _placedSize = size;
            foreach (var (frame, place) in _frames)
            {
                // Anchored to the middle by its own middle.
                var corner = (size - frame.rect.size) / 2f + place;
                frame.anchoredPosition = place + new Vector2(Mathf.Floor(corner.x), Mathf.Floor(corner.y)) - corner;
            }

            if (_isMoved)
            {
                _drag.KeepOnScreen();
            }
            else
            {
                _settings.anchoredPosition = Vector2.zero;
                _drag.KeepWhole(0f);
            }
        }
    }
}
