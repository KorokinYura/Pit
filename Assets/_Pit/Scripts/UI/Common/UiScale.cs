using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>Draws the UI at a whole multiple of its art pixels, so the pixels stay crisp on every screen.</summary>
    public sealed class UiScale
    {
        private readonly UiConfig _config;
        private readonly CanvasScaler _scaler;
        private int _screenHeight;

        public UiScale(UiConfig config, CanvasScaler scaler)
        {
            _config = config;
            _scaler = scaler;
        }

        /// <summary>The largest whole scale at which the screen is at least <see cref="UiConfig.ReferenceHeight"/> times it tall, at least 1.</summary>
        public int ScaleFor(int screenHeight)
        {
            return Mathf.Max(1, screenHeight / _config.ReferenceHeight);
        }

        /// <summary>Every frame: scales the canvas when the screen height changed.</summary>
        public void Sync(int screenHeight)
        {
            if (screenHeight == _screenHeight)
            {
                return;
            }

            _screenHeight = screenHeight;
            _scaler.scaleFactor = ScaleFor(screenHeight);
        }
    }
}
