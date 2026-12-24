using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Collections;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>What a blade does at its root in the world, read from the numbers for the shader alone, as Plant.shader's PressAt reads them.</summary>
    internal readonly struct PressedGrass
    {
        private readonly NativeArray<uint> _numbers;
        private readonly PresentationConfig _config;

        public PressedGrass(NativeArray<uint> numbers, PresentationConfig config)
        {
            _numbers = numbers;
            _config = config;
        }

        /// <summary>The share of its height a blade so high (units) loses.</summary>
        public float LossAt(float2 root, float height)
        {
            return PressAt(root, height).x;
        }

        /// <summary>To which side it leans, 1 fully to the right.</summary>
        public float LeanAt(float2 root, float height)
        {
            return PressAt(root, height).y;
        }

        private float2 PressAt(float2 root, float height)
        {
            var from = root - math.asfloat(new uint2(Read(0), Read(1)));
            var bins = new uint2(Read(2), Read(3));
            var bin = (uint2)math.max(from * default(PressWindow).PerUnit, 0f);
            if (math.any(from < 0f) || math.any(bin >= bins))
            {
                return 0f;
            }

            uint first = math.min(BinStamps.HeaderNumbers + bin.y * bins.x + bin.x, PressBuffers.MostNumbers - 2);
            uint places = BinStamps.HeaderNumbers + bins.x * bins.y + 1;
            uint start = Read(first);
            uint last = math.min(Read(first + 1), start + BinStamps.MostInBin);
            float pixels = _config.ArtPixelsPerUnit;
            from *= pixels;
            float most = 0f;
            float lean = 0f;
            for (uint i = start; i < last; i++)
            {
                uint at = math.min(places + BinStamps.PlaceNumbers * i, PressBuffers.MostNumbers - BinStamps.PlaceNumbers);
                uint place = Read(at);
                uint shape = Read(at + 1);
                uint press = Read(at + 2);
                var way = from - new float2(place & 0xffff, place >> 16) / 8f;
                float before = (shape >> 8 & 0xff) / 2f + (press >> 16 & 0xff) / 255f * height * pixels;
                var share = way / new float2((shape & 0xff) / 2f, way.y < 0f ? before : (shape >> 16 & 0xff) / 2f);
                float pressed = math.saturate((1f - math.length(share)) / _config.GrassPressEdge) * (press & 0xffff) / 65535f;
                float loss = pressed * (shape >> 24) / 255f;
                if (loss > most)
                {
                    most = loss;
                    lean = pressed * math.clamp(share.x / (1f - 0.5f * _config.GrassPressEdge), -1f, 1f);
                }
            }

            return new float2(most, lean);
        }

        /// <summary>0 past what was written: the shader finds an older frame's numbers there, or none.</summary>
        private uint Read(uint at)
        {
            return at < _numbers.Length ? _numbers[(int)at] : 0;
        }
    }
}
