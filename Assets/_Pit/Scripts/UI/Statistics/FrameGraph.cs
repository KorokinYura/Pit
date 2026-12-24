using System;
using Pit.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Statistics
{
    /// <summary>
    /// The frame times' graph: one thin line on a dark ground, a column per frame with the newest at the right, a unit of
    /// height per millisecond; a slow frame is a spike of the line. A small texture used as a ring: a frame writes one column
    /// over the oldest and moves the picture's window by one, so nothing is redrawn but a quad on the graph's own canvas.
    /// </summary>
    public sealed class FrameGraph : IDisposable
    {
        private const float MsPerSecond = 1000f;
        private const int None = -1;

        private readonly RawImage _image;
        private readonly ViewDestroyer _destroyer;
        private readonly Texture2D _texture;
        private readonly Color32 _ground;
        private readonly Color32 _line;
        private int _next;
        // Where the line ended in the newest column; None before the first frame.
        private int _lastRow;

        /// <summary>As many columns and rows as the image is units wide and high.</summary>
        public FrameGraph(RawImage image, UiConfig config, ViewDestroyer destroyer)
        {
            _image = image;
            _destroyer = destroyer;
            var size = image.rectTransform.rect.size;
            Columns = Mathf.RoundToInt(size.x);
            Rows = Mathf.RoundToInt(size.y);
            _ground = config.StatisticsGroundColor;
            _line = config.SuccessColor;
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

        /// <summary>No frame yet: the ground alone. The next frame starts a new line.</summary>
        public void Clear()
        {
            for (int column = 0; column < Columns; column++)
            {
                Write(column, None, None);
            }

            _next = 0;
            _lastRow = None;
            Show();
        }

        /// <summary>
        /// Draws the line on to the newest frame at the right end; the oldest goes. The column holds every row from the last
        /// frame's to this one's, so the line has no gaps. A frame longer than the graph is high is cut at its top.
        /// </summary>
        public void Add(float seconds)
        {
            int row = Mathf.Clamp(Mathf.RoundToInt(seconds * MsPerSecond), 0, Rows - 1);
            int from = _lastRow == None ? row : _lastRow;
            Write(_next, Mathf.Min(from, row), Mathf.Max(from, row));
            _lastRow = row;
            _next = (_next + 1) % Columns;
            Show();
        }

        public void Dispose()
        {
            _destroyer.Destroy(_texture);
        }

        /// <summary>One column: the line from <paramref name="bottom"/> to <paramref name="top"/>, both in it, and the ground around it.</summary>
        private void Write(int column, int bottom, int top)
        {
            // The texture's own memory: no copy and no garbage.
            var pixels = _texture.GetPixelData<Color32>(0);
            for (int row = 0; row < Rows; row++)
            {
                pixels[row * Columns + column] = row >= bottom && row <= top ? _line : _ground;
            }
        }

        /// <summary>Uploads what was written and puts the oldest column at the left end.</summary>
        private void Show()
        {
            _texture.Apply(false);
            _image.uvRect = new Rect((float)_next / Columns, 0f, 1f, 1f);
        }
    }
}
