using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Collections;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>What a blade does at its root, read from the numbers for the shader as Plant.shader's PressAt reads them.</summary>
    internal readonly struct PressedGrass
    {
        private readonly NativeArray<uint> _numbers;
        private readonly PressWindow _window;
        private readonly PresentationConfig _config;

        public PressedGrass(NativeArray<uint> numbers, PressWindow window, PresentationConfig config)
        {
            _numbers = numbers;
            _window = window;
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

        /// <summary>Whether nothing of a blade that roots in the place's bin is drawn there: Plant.shader's IsBare, not rounded to whole texels.</summary>
        public bool IsBareAt(float2 place)
        {
            int bin = BinOf(place);
            int header = _window.Bins.x * _window.Bins.y + 1;
            var from = (place - _window.Low) * _config.ArtPixelsPerUnit;
            for (uint i = _numbers[bin]; i < _numbers[bin + 1]; i++)
            {
                int at = header + BinStamps.PlaceNumbers * (int)i;
                uint foot = _numbers[at];
                uint bare = _numbers[at + 3];
                float down = (_numbers[at + 2] & 0xffff) / 65535f;
                var way = (from - new float2(foot & 0xffff, foot >> 16) / 8f - new float2(0f, (bare >> 16 & 0xff) / 2f)) / (new float2(bare & 0xff, bare >> 8 & 0xff) / 2f * down);
                if (bare != 0 && math.csum(way * way * way * way) < 1f)
                {
                    return true;
                }
            }

            return false;
        }

        private float2 PressAt(float2 root, float height)
        {
            if (!_window.Contains(root))
            {
                return 0f;
            }

            int bin = BinOf(root);
            int header = _window.Bins.x * _window.Bins.y + 1;
            float pixels = _config.ArtPixelsPerUnit;
            var from = (root - _window.Low) * pixels;
            float most = 0f;
            float lean = 0f;
            for (uint i = _numbers[bin]; i < _numbers[bin + 1]; i++)
            {
                int at = header + BinStamps.PlaceNumbers * (int)i;
                uint place = _numbers[at];
                uint shape = _numbers[at + 1];
                uint press = _numbers[at + 2];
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

        private int BinOf(float2 root)
        {
            var bin = (int2)math.floor((root - _window.Low) * _window.PerUnit);
            return bin.y * _window.Bins.x + bin.x;
        }
    }
}
