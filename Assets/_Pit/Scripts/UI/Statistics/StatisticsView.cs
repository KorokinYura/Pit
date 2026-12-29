using System.Text;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Statistics
{
    /// <summary>
    /// The counter's prefab in the screen's top right corner, left of the quest plate while that shows, under every window: the frames per second on a line that ends
    /// above where the windows first open, and under it the details. It takes no pointer. The texts are on a canvas of their
    /// own and the graph on one inside it, so neither redraws the other or the rest of the interface.
    /// </summary>
    public sealed class StatisticsView : MonoBehaviour
    {
        private const string Unknown = "-";
        private const long BytesPerMegabyte = 1024 * 1024;

        [Tooltip("Frames per second; the one line of the setting FPS.")]
        public TMP_Text Fps = null!;
        [Tooltip("All that only the setting Details shows.")]
        public GameObject Details = null!;
        [Tooltip("The frame time's mean and its worst, over the graph.")]
        public TMP_Text Frame = null!;
        [Tooltip("A column per unit of its width, a millisecond per unit of its height; on a canvas of its own, since it moves every frame.")]
        public RawImage Graph = null!;
        [Tooltip("The processor's and the graphics card's time per frame.")]
        public TMP_Text Times = null!;
        public TMP_Text Memory = null!;
        [Tooltip("The living characters and enemies of the watched location; the last line, hidden in the hub.")]
        public TMP_Text Units = null!;

        private readonly StringBuilder _text = new StringBuilder(64);
        // Its place in the corner, as the prefab has it.
        private float _corner;

        /// <summary>Colors and rings the texts and hides it; once.</summary>
        public void Attach(UiConfig config)
        {
            _corner = ((RectTransform)transform).anchoredPosition.x;
            foreach (var text in GetComponentsInChildren<TMP_Text>(true))
            {
                text.color = config.DigitColor;
            }

            foreach (var pixels in GetComponentsInChildren<PixelText>(true))
            {
                pixels.Ring(config.TextShadowColor);
            }

            Hide();
        }

        /// <summary>Moves it left by the width of what stands in the corner, the quest plate; 0 for its own place.</summary>
        public void StandBeside(float width)
        {
            var rect = (RectTransform)transform;
            var place = new Vector2(_corner - width, rect.anchoredPosition.y);
            if (rect.anchoredPosition != place)
            {
                rect.anchoredPosition = place;
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>Shows it empty: what it said before is old.</summary>
        public void Show(bool hasDetails)
        {
            Fps.SetText("");
            Frame.SetText("");
            Times.SetText("");
            Memory.SetText("");
            Units.SetText("");
            Details.SetActive(hasDetails);
            gameObject.SetActive(true);
        }

        public void DrawFps(float frameSeconds)
        {
            var number = default(NumberText);
            Fps.SetText(number.AppendWhole(_text.Clear(), Mathf.RoundToInt(1f / frameSeconds)).Append(" FPS"));
        }

        public void DrawFrame(float meanSeconds, float worstSeconds)
        {
            _text.Clear().Append("Frame ");
            AppendMs(meanSeconds * 1000.0);
            _text.Append(", worst ");
            AppendMs(worstSeconds * 1000.0);
            Frame.SetText(_text);
        }

        /// <summary>Milliseconds; 0 is not known.</summary>
        public void DrawTimes(double processorMs, double graphicsCardMs)
        {
            _text.Clear().Append("CPU ");
            AppendMs(processorMs);
            _text.Append(", GPU ");
            AppendMs(graphicsCardMs);
            Times.SetText(_text);
        }

        /// <summary>0 is not known.</summary>
        public void DrawMemory(long bytes)
        {
            _text.Clear().Append("Memory ");
            if (bytes > 0)
            {
                default(NumberText).AppendGrouped(_text, bytes / BytesPerMegabyte).Append(" MB");
            }
            else
            {
                _text.Append(Unknown);
            }

            Memory.SetText(_text);
        }

        public void DrawUnits(int characters, int enemies)
        {
            var number = default(NumberText);
            number.AppendWhole(_text.Clear().Append("Characters "), characters).Append(", enemies ");
            Units.SetText(number.AppendWhole(_text, enemies));
        }

        public void HideUnits()
        {
            Units.SetText("");
        }

        private void AppendMs(double ms)
        {
            if (ms > 0.0)
            {
                default(NumberText).AppendOneDecimal(_text, (long)System.Math.Round(ms * 10.0)).Append(" ms");
            }
            else
            {
                _text.Append(Unknown);
            }
        }
    }
}
