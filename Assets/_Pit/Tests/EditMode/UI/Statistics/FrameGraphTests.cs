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

        /// <summary>Dark and translucent, only its top bright: many columns side by side make a line, not a block.</summary>
        [Test]
        public void Column_DarkBody_BrightTop()
        {
            _graph.Add(0.007f);

            Assert.That(Colors(Columns - 1, 0, 6), Has.All.EqualTo((Color32)Config.StatisticsColumnColor));
            Assert.That(PixelAt(Columns - 1, 6), Is.EqualTo((Color32)Config.SuccessColor));
            Assert.That(PixelAt(Columns - 1, 7), Is.EqualTo((Color32)Config.StatisticsGroundColor));
            Assert.That(Config.StatisticsColumnColor.a, Is.LessThan(1f), "the field shows through");
        }

        /// <summary>A steady 60 a second: the columns end right under the mark, which stays whole over them and their bright tops.</summary>
        [Test]
        public void SixtyFrames_MarkSeenOverTheColumns()
        {
            for (int i = 0; i < Columns; i++)
            {
                _graph.Add(1f / 60f);
            }

            int mark = FrameGraph.MarkRows;
            Assert.That(Row(mark), Has.All.EqualTo((Color32)Config.HotkeyColor));
            Assert.That(Row(mark - 1), Has.All.EqualTo((Color32)Config.SuccessColor));
            Assert.That(Row(mark + 1), Has.All.EqualTo((Color32)Config.StatisticsGroundColor));
        }

        /// <summary>A frame that reaches the mark is slow: one color over its whole height, through the mark, and the mark on both sides of it.</summary>
        [Test]
        public void OverTheMark_WarningOverTheWholeHeight()
        {
            _graph.Add(1f / 60f);
            _graph.Add(0.018f);
            _graph.Add(0.040f);
            _graph.Add(1f / 60f);

            Assert.That(Colors(Columns - 3, 0, 18), Has.All.EqualTo((Color32)Config.WarningColor));
            Assert.That(PixelAt(Columns - 3, 18), Is.EqualTo((Color32)Config.StatisticsGroundColor));
            Assert.That(Colors(Columns - 2, 0, 40), Has.All.EqualTo((Color32)Config.WarningColor));
            Assert.That(PixelAt(Columns - 4, FrameGraph.MarkRows), Is.EqualTo((Color32)Config.HotkeyColor));
            Assert.That(PixelAt(Columns - 1, FrameGraph.MarkRows), Is.EqualTo((Color32)Config.HotkeyColor));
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

        /// <summary>A column ends at its uppermost pixel of a frame's colors.</summary>
        private int[] Heights()
        {
            var top = (Color32)Config.SuccessColor;
            var slow = (Color32)Config.WarningColor;
            return Enumerable.Range(0, Columns).Select(x =>
                Enumerable.Range(0, Rows).Where(row => PixelAt(x, row).Equals(top) || PixelAt(x, row).Equals(slow)).Select(row => row + 1).DefaultIfEmpty(0).Max()).ToArray();
        }

        private Color32[] Colors(int x, int fromRow, int count)
        {
            return Enumerable.Range(fromRow, count).Select(row => PixelAt(x, row)).ToArray();
        }

        private Color32[] Row(int row)
        {
            return Enumerable.Range(0, Columns).Select(x => PixelAt(x, row)).ToArray();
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
