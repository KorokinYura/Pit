using System;
using Unity.Collections;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The stamps in tall grass on the graphics card, for Plant.shader. The shader names the buffer in every draw, of props and units
    /// too, and Unity skips a draw whose buffer isn't bound: so one is bound as long as this lives, whether anything is pressed or not.
    /// Which grass is pressed stands in the buffer alone (<see cref="BinStamps.HeaderNumbers"/>), so whoever binds one, it is whole;
    /// all grass stands with a window of no bins.
    /// </summary>
    internal sealed class PressBuffers : IDisposable
    {
        /// <summary>
        /// The numbers a buffer holds (the shader's PRESS_NUMBERS), 256 KB: almost four times the 16,508 measured in a brawl of 50
        /// among 250 units, 235 items and 10 bodies in the field's third meadow at the farthest zoom (2026-12-24).
        /// </summary>
        public const int MostNumbers = 1 << 16;

        // Unity leaves it to the writer not to write what the graphics card still reads (UsageFlags.LockBufferForWrite): more
        // buffers than frames under way, taken in turn, one a frame (two when a new map shows a meadow at once). Were one still
        // read all the same, the shader's limits make it a wrong dent for a frame.
        private const int Frames = 4;

        private readonly int _stampsId = Shader.PropertyToID("_PressStamps");
        private readonly int _shapeId = Shader.PropertyToID("_PressShape");
        private readonly PresentationConfig _config;
        private readonly GraphicsBuffer[] _buffers = new GraphicsBuffer[Frames];
        private int _current;

        public PressBuffers(PresentationConfig config)
        {
            _config = config;
            for (int i = 0; i < Frames; i++)
            {
                _buffers[i] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.LockBufferForWrite, MostNumbers, sizeof(uint));
            }

            // Until something is pressed; what a new buffer holds is anything.
            using var empty = new NativeArray<uint>(BinStamps.HeaderNumbers, Allocator.Temp);
            for (int i = 0; i < Frames; i++)
            {
                Upload(empty);
            }
        }

        /// <summary>Binds the buffer again: another one (a test's) may have been bound and be gone.</summary>
        public void Bind()
        {
            Shader.SetGlobalBuffer(_stampsId, _buffers[_current]);
        }

        /// <param name="numbers">What <see cref="BinStamps"/> packed, at most <see cref="MostNumbers"/>, or a header of zeros: all grass stands.</param>
        public void Upload(NativeArray<uint> numbers)
        {
            _current = (_current + 1) % Frames;
            var buffer = _buffers[_current];
            var written = buffer.LockBufferForWrite<uint>(0, numbers.Length);
            // Without a graphics card (the EditMode tests) there is no memory behind it.
            if (written.IsCreated)
            {
                written.CopyFrom(numbers);
            }

            buffer.UnlockBufferAfterWrite<uint>(numbers.Length);
            Bind();
            Shader.SetGlobalVector(_shapeId, new Vector4(_config.GrassPressEdge, _config.GrassPressLean, _config.GrassPressRoots, 0f));
        }

        public void Dispose()
        {
            foreach (var buffer in _buffers)
            {
                buffer.Dispose();
            }
        }
    }
}
