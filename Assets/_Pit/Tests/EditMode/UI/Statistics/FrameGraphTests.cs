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
            Assert.That(Heights(), Has.All.Zero);
        }

        /// <summary>One column a frame, a unit a millisecond, the newest at the right.</summary>
        [Test]
        public void Frames_AColumnEach_NewestRight()
        {
            _graph.Add(0.005f);
            _graph.Add(0.010f);
            _graph.Add(0.030f);

            Assert.That(Heights(), Is.EqualTo(new[] { 0, 0, 0, 0, 0, 5, 10, 30 }));
        }

        [Test]
        public void Full_SlidesByOne_OldestGoes()
        {
            for (int ms = 1; ms <= Columns + 3; ms++)
            {
                _graph.Add(ms / 1000f);
            }

            Assert.That(Heights(), Is.EqualTo(Enumerable.Range(4, Columns)));
        }

        /// <summary>At 60 a second a column ends at the mark and is not slow; one that rises over the mark is in the warning color. The mark goes through all.</summary>
        [Test]
        public void Mark_AtSixtyFrames_HigherIsWarning()
        {
            _graph.Add(1f / 60f);
            _graph.Add(0.018f);

            int mark = FrameGraph.MarkRows - 1;
            Assert.That(Enumerable.Range(0, Columns).Select(column => PixelAt(column, mark)), Has.All.EqualTo((Color32)Config.HotkeyColor));
            Assert.That(PixelAt(Columns - 2, 0), Is.EqualTo((Color32)Config.SuccessColor));
            Assert.That(PixelAt(Columns - 2, mark + 1), Is.EqualTo((Color32)Config.StatisticsGroundColor));
            Assert.That(PixelAt(Columns - 1, 0), Is.EqualTo((Color32)Config.WarningColor));
            Assert.That(PixelAt(Columns - 1, mark + 1), Is.EqualTo((Color32)Config.WarningColor));
        }

        /// <summary>A frame of just the graph's height is whole; a longer one is cut there, its top in a color of its own.</summary>
        [Test]
        public void HigherThanTheGraph_CutAtTheTop_InItsOwnColor()
        {
            _graph.Add(Rows / 1000f);
            _graph.Add(2f);

            Assert.That(PixelAt(Columns - 2, Rows - 1), Is.EqualTo((Color32)Config.WarningColor));
            Assert.That(PixelAt(Columns - 1, Rows - 1), Is.EqualTo((Color32)Config.DigitColor));
            Assert.That(PixelAt(Columns - 1, Rows - FrameGraph.CutRows), Is.EqualTo((Color32)Config.DigitColor));
            Assert.That(PixelAt(Columns - 1, Rows - FrameGraph.CutRows - 1), Is.EqualTo((Color32)Config.WarningColor));
        }

        [Test]
        public void Clear_EmptiesIt_AndItStartsAtTheRight()
        {
            _graph.Add(0.030f);
            _graph.Add(0.030f);
            _graph.Clear();
            Assert.That(Heights(), Has.All.Zero);

            _graph.Add(0.004f);
            Assert.That(Heights(), Is.EqualTo(new[] { 0, 0, 0, 0, 0, 0, 0, 4 }));
        }

        [Test]
        public void Dispose_DestroysTheTexture()
        {
            var texture = _image.texture;
            _graph.Dispose();

            Assert.That(texture == null, Is.True);
        }

        private int[] Heights()
        {
            var column = (Color32)Config.SuccessColor;
            var slow = (Color32)Config.WarningColor;
            // The mark's row is neither: it stands for the column when there is one over it or right under it.
            return Enumerable.Range(0, Columns).Select(x =>
            {
                int top = Enumerable.Range(0, Rows).LastOrDefault(row => PixelAt(x, row).Equals(column) || PixelAt(x, row).Equals(slow));
                return PixelAt(x, 0).Equals(column) || PixelAt(x, 0).Equals(slow) ? top + 1 : 0;
            }).ToArray();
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
