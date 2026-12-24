using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Stamps of a test's own in tall grass, all the way down, given to the shader the game's own way, for a picture taken in the
    /// same frame: in the next one the game puts its own there again.
    /// </summary>
    internal sealed class PressedByHand : IDisposable
    {
        // Around the world's origin, where TilePhotographs stands its row.
        private const float Around = 16f;
        private const float Highest = 1f;

        private readonly PresentationConfig _config;
        private readonly PressBuffers _buffers;

        public PressedByHand(PresentationConfig config)
        {
            _config = config;
            _buffers = new PressBuffers(config);
        }

        /// <summary>One round patch.</summary>
        public void Press(Vector2 foot, float halfWidth, float loss)
        {
            Press(new[] { new PressStamp { Foot = foot, HalfWidth = halfWidth, Behind = halfWidth, Before = halfWidth, Loss = loss } });
        }

        public void Press(IReadOnlyList<PressStamp> stamps)
        {
            using var pressed = new NativeArray<PressedStamp>(stamps.Count, Allocator.TempJob);
            using var numbers = new NativeList<uint>(1024, Allocator.TempJob);
            var writable = pressed;
            for (int i = 0; i < stamps.Count; i++)
            {
                writable[i] = new PressedStamp { Stamp = stamps[i], Pressed = 1f };
            }

            var window = new PressWindow(-Around, Around);
            new BinStamps
            {
                Stamps = pressed,
                Window = window,
                Highest = Highest,
                PixelsPerUnit = _config.ArtPixelsPerUnit,
                MostNumbers = PressBuffers.MostNumbers,
                Numbers = numbers,
            }.Run();
            _buffers.Upload(numbers.AsArray(), window, float2.zero);
        }

        public void Dispose()
        {
            _buffers.Dispose();
        }
    }
}
