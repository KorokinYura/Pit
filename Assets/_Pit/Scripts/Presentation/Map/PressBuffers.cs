using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The stamps in tall grass on the graphics card, for Plant.shader. The shader names the buffer in every draw, of props and units
    /// too, and Unity skips a draw whose buffer isn't bound: so one is bound as long as this lives, whether anything is pressed or not.
    /// </summary>
    internal sealed class PressBuffers : IDisposable
    {
        /// <summary>
        /// The numbers a buffer holds, 256 KB: almost three times the 23,331 measured in a brawl of 50 among 250 units, 235 items and
        /// 10 bodies in the field's third meadow at the farthest zoom (2026-12-24, with four numbers a stamp in a bin; now they are
        /// <see cref="BinStamps.PlaceNumbers"/>).
        /// </summary>
        public const int MostNumbers = 1 << 16;

        // Unity leaves it to the writer not to write what the graphics card still reads (UsageFlags.LockBufferForWrite): more
        // buffers than frames under way, taken in turn.
        private const int Frames = 4;

        private readonly int _stampsId = Shader.PropertyToID("_PressStamps");
        private readonly int _windowId = Shader.PropertyToID("_PressWindow");
        private readonly int _gridId = Shader.PropertyToID("_PressGrid");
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

            Bind();
            Clear();
        }

        /// <summary>Binds the buffer again: another one (a test's) may have been bound and be gone.</summary>
        public void Bind()
        {
            Shader.SetGlobalBuffer(_stampsId, _buffers[_current]);
        }

        /// <param name="numbers">What <see cref="BinStamps"/> packed, at most <see cref="MostNumbers"/>.</param>
        /// <param name="root">The view root's place in the world, where the shader finds its clumps.</param>
        public void Upload(NativeArray<uint> numbers, PressWindow window, float2 root)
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
            Shader.SetGlobalVector(_windowId, new float4(window.Low + root, window.High + root));
            Shader.SetGlobalVector(_gridId, new Vector4(window.PerUnit.x, window.PerUnit.y, window.Bins.x, window.Bins.x * window.Bins.y + 1));
            Shader.SetGlobalVector(_shapeId, new Vector4(_config.GrassPressEdge, _config.GrassPressLean, _config.GrassPressRoots, 0f));
        }

        /// <summary>All grass stands: the shader's window is empty.</summary>
        public void Clear()
        {
            Shader.SetGlobalVector(_windowId, Vector4.zero);
        }

        public void Dispose()
        {
            Clear();
            foreach (var buffer in _buffers)
            {
                buffer.Dispose();
            }
        }
    }
}
