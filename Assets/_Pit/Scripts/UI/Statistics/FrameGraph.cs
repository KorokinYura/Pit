using System;
using Pit.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Statistics
{
    /// <summary>
    /// The frame times' graph: a column per frame, the newest at the right, a unit of height per millisecond, with a mark
    /// right over a frame at 60 a second. A column is dark with a bright top, a slow one in the warning color all over. A small
    /// texture used as a ring: a frame writes one column over the oldest and moves the picture's window by one, so nothing is
    /// redrawn but a quad on the graph's own canvas.
    /// </summary>
    public sealed class FrameGraph : IDisposable
    {
        /// <summary>The rows of a frame at 60 a second (16.7 ms); the mark is the row over them, and a column that reaches it is slow.</summary>
        public const int MarkRows = 17;
        /// <summary>The rows at the top that a frame higher than the graph has in a color of their own.</summary>
        public const int CutRows = 2;
        private const float MsPerSecond = 1000f;

        private readonly RawImage _image;
        private readonly ViewDestroyer _destroyer;
        private readonly Texture2D _texture;
        private readonly Color32 _ground;
        private readonly Color32 _column;
        private readonly Color32 _top;
        private readonly Color32 _slow;
        private readonly Color32 _cut;
        private readonly Color32 _mark;
        private int _next;

        /// <summary>As many columns and rows as the image is units wide and high.</summary>
        public FrameGraph(RawImage image, UiConfig config, ViewDestroyer destroyer)
        {
            _image = image;
            _destroyer = destroyer;
            var size = image.rectTransform.rect.size;
            Columns = Mathf.RoundToInt(size.x);
            Rows = Mathf.RoundToInt(size.y);
            _ground = config.StatisticsGroundColor;
            _column = config.StatisticsColumnColor;
            _top = config.SuccessColor;
            _slow = config.WarningColor;
            _cut = config.DigitColor;
            _mark = config.HotkeyColor;
            _texture = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false)
            {
                name = "FrameGraph",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.DontSave,
            };
            image.texture = _texture;
            Clear();
        }

        public int Columns { get; }

        public int Rows { get; }

        /// <summary>No frame yet: the ground and the mark.</summary>
        public void Clear()
        {
            for (int column = 0; column < Columns; column++)
            {
                Write(column, 0);
            }

            _next = 0;
            Show();
        }

        /// <summary>Draws the newest frame at the right end; the oldest goes.</summary>
        public void Add(float seconds)
        {
            Write(_next, Mathf.RoundToInt(seconds * MsPerSecond));
            _next = (_next + 1) % Columns;
            Show();
        }

        public void Dispose()
        {
            _destroyer.Destroy(_texture);
        }

        private void Write(int column, int height)
        {
            // The texture's own memory: no copy and no garbage.
            var pixels = _texture.GetPixelData<Color32>(0);
            for (int row = 0; row < Rows; row++)
            {
                pixels[row * Columns + column] = ColorOf(row, height);
            }
        }

        private Color32 ColorOf(int row, int height)
        {
            if (height > Rows && row >= Rows - CutRows)
            {
                return _cut;
            }

            if (row < height)
            {
                return height > MarkRows ? _slow : row == height - 1 ? _top : _column;
            }

            return row == MarkRows ? _mark : _ground;
        }

        /// <summary>Uploads what was written and puts the oldest column at the left end.</summary>
        private void Show()
        {
            _texture.Apply(false);
            _image.uvRect = new Rect((float)_next / Columns, 0f, 1f, 1f);
        }
    }
}
