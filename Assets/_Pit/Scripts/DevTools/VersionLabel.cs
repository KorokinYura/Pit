using Pit.UI;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.DevTools
{
    /// <summary>
    /// The game's version in the bottom right corner, under every window, so that a picture of the screen names its build.
    /// </summary>
    public sealed class VersionLabel
    {
        private readonly DevToolsConfig _tools;
        private readonly UiConfig _config;
        private readonly Canvas _canvas;

        public VersionLabel(DevToolsConfig tools, UiConfig config, Canvas canvas)
        {
            _tools = tools;
            _config = config;
            _canvas = canvas;
        }

        /// <summary>Once.</summary>
        public void Show(string version)
        {
            var text = Object.Instantiate(_tools.VersionPrefab, _canvas.transform, false);
            text.transform.SetAsFirstSibling();
            text.color = _config.DigitColor;
            text.GetComponent<PixelText>().Ring(_config.TextShadowColor);
            text.SetText(version);
        }
    }
}
