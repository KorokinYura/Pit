using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Statistics;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.Tests.UI.Statistics
{
    /// <summary>The graph as it is seen: the texture read through the window the image shows of it.</summary>
    public sealed class FrameGraphTests
    {
        private const int Columns = 8;
        private const int Rows = 50;

        private UiStage _stage = null!;
        private RawImage _image = null!;
        private FrameGraph _graph = null!;

        private UiConfig Config => _stage.Config;

        [SetUp]
        public void SetUp()
        {
            _stage = new UiStage();
            var owner = new GameObject("Graph", typeof(RectTransform));
            owner.transform.SetParent(_stage.Canvas.transform, false);
            _image = owner.AddComponent<RawImage>();
            _image.rectTransform.sizeDelta = new Vector2(Columns, Rows);
            _graph = new FrameGraph(_image, Config, new ViewDestroyer());
        }

        [TearDown]
        public void TearDown()
        {
            _graph.Dispose();
            _stage.Dispose();
        }

        [Test]
        public void Size_AsTheImage_PointSampled_EmptyAtFirst()
        {
            Assert.That((_graph.Columns, _graph.Rows), Is.EqualTo((Columns, Rows)));
            Assert.That((_image.texture.width, _image.texture.height, _image.texture.filterMode), Is.EqualTo((Columns, Rows, FilterMode.Point)));
            Assert.That(Line(), Is.EqualTo("- - - - - - - -"));
        }

        /// <summary>A unit a millisecond, the newest at the right; the first frame comes from nowhere, and equal frames are one pixel each.</summary>
        [Test]
        public void EqualFrames_OnePixelEach_NewestRight()
        {
            _graph.Add(1f / 60f);
            _graph.Add(1f / 60f);
            _graph.Add(1f / 60f);

            Assert.That(Line(), Is.EqualTo("- - - - - 17 17 17"));
        }

        /// <summary>A slow frame is a spike: its column joins the last frame's row to its own, and the next one comes back down.</summary>
        [Test]
        public void Spike_JoinedUpAndDown()
        {
            _graph.Add(0.007f);
            _graph.Add(0.030f);
            _graph.Add(0.007f);
            _graph.Add(0.007f);

            Assert.That(Line(), Is.EqualTo("- - - - 7 7..30 7..30 7"));
        }

        /// <summary>Longer than the graph is high: the line runs along the top row and comes back from there.</summary>
        [Test]
        public void HigherThanTheGraph_CutAtTheTop()
        {
            _graph.Add(0.010f);
            _graph.Add(2f);
            _graph.Add(3f);
            _graph.Add(0.010f);

            Assert.That(Line(), Is.EqualTo("- - - - 10 10..49 49 10..49"));
        }

        /// <summary>A frame of no height still draws: at a thousand frames a second and more the line lies on the bottom.</summary>
        [Test]
        public void ShorterThanAPixel_OnTheBottom()
        {
            _graph.Add(0.0003f);

            Assert.That(Line(), Is.EqualTo("- - - - - - - 0"));
        }

        [Test]
        public void Full_SlidesByOne_OldestGoes()
        {
            for (int ms = 1; ms <= Columns + 3; ms++)
            {
                _graph.Add(ms / 1000f);
            }

            Assert.That(Line(), Is.EqualTo("3..4 4..5 5..6 6..7 7..8 8..9 9..10 10..11"));
        }

        /// <summary>After a restart nothing joins the new line to the old one.</summary>
        [Test]
        public void Clear_EmptiesIt_NextFrameStartsANewLine()
        {
            _graph.Add(0.030f);
            _graph.Add(0.030f);
            _graph.Clear();
            Assert.That(Line(), Is.EqualTo("- - - - - - - -"));

            _graph.Add(0.004f);
            _graph.Add(0.006f);
            Assert.That(Line(), Is.EqualTo("- - - - - - 4 4..6"));
        }

        [Test]
        public void Dispose_DestroysTheTexture()
        {
            var texture = _image.texture;
            _graph.Dispose();

            Assert.That(texture == null, Is.True);
        }

        /// <summary>The line's rows in each column from the left: "7", "7..30", or "-" for none. Every other pixel must be the ground.</summary>
        private string Line()
        {
            return string.Join(" ", Enumerable.Range(0, Columns).Select(LineIn));
        }

        private string LineIn(int x)
        {
            var line = (Color32)Config.SuccessColor;
            var rows = Enumerable.Range(0, Rows).Where(row => PixelAt(x, row).Equals(line)).ToArray();
            var others = Enumerable.Range(0, Rows).Except(rows).Select(row => PixelAt(x, row));
            Assert.That(others, Has.All.EqualTo((Color32)Config.StatisticsGroundColor), $"column {x} has no third color");
            if (rows.Length == 0)
            {
                return "-";
            }

            Assert.That(rows, Is.EqualTo(Enumerable.Range(rows[0], rows.Length)), $"column {x} has no gap");
            return rows.Length == 1 ? $"{rows[0]}" : $"{rows[0]}..{rows[rows.Length - 1]}";
        }

        /// <summary>A pixel of the picture on the screen, from its bottom left.</summary>
        private Color32 PixelAt(int x, int y)
        {
            var texture = (Texture2D)_image.texture;
            int column = (Mathf.RoundToInt(_image.uvRect.x * Columns) + x) % Columns;
            return texture.GetPixelData<Color32>(0)[y * Columns + column];
        }
    }
}
