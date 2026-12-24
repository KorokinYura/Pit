using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Packs the stamps for the vertex shader (Plant.shader's PressAt reads them), sorted into the window's bins: first the number
    /// each bin's stamps start at, row by row, and where the last one's end; then <see cref="PlaceNumbers"/> numbers for each stamp
    /// in each bin it touches. When the buffer can't hold all, the stamps farthest from the middle of the screen are left out.
    /// How a stamp is packed is written down three times and changed in all of them together: here, in PressAt, and in the EditMode
    /// tests' PressedGrass, which check only this one; the shader's is checked by the PlayMode pictures alone.
    /// </summary>
    [BurstCompile]
    internal struct BinStamps : IJob
    {
        /// <summary>The numbers of a stamp in a bin: its foot; its reach and loss; how far down it is and its share of the blades.</summary>
        public const int PlaceNumbers = 3;

        /// <summary>The farthest a stamp may reach to a side (art pixels), but for the blades' own height: farther is cut off.</summary>
        public const float MostReach = 255f / ReachSteps;

        // How finely a foot and a reach are packed, per art pixel.
        private const float FootSteps = 8f;
        private const float ReachSteps = 2f;

        /// <summary>Sorted by the job only when they are too many.</summary>
        public NativeArray<PressedStamp> Stamps;
        public PressWindow Window;

        /// <summary>The middle of the screen.</summary>
        public float2 Middle;

        /// <summary>The height of the highest blade.</summary>
        public float Highest;
        public float PixelsPerUnit;

        /// <summary>The most <see cref="Numbers"/> the shader's buffer holds.</summary>
        public int MostNumbers;
        public NativeList<uint> Numbers;

        public void Execute()
        {
            int bins = Window.Bins.x * Window.Bins.y;
            int header = bins + 1;
            int count = CountFitting((MostNumbers - header) / PlaceNumbers);
            // Where the next stamp of each bin goes.
            using var next = new NativeArray<int>(header, Allocator.Temp);
            var places = next;
            for (int i = 0; i < count; i++)
            {
                var (low, high) = BinsOf(Stamps[i].Stamp);
                for (int y = low.y; y <= high.y; y++)
                {
                    for (int x = low.x; x <= high.x; x++)
                    {
                        places[y * Window.Bins.x + x]++;
                    }
                }
            }

            int start = 0;
            for (int bin = 0; bin < header; bin++)
            {
                int inBin = places[bin];
                places[bin] = start;
                start += inBin;
            }

            Numbers.ResizeUninitialized(header + PlaceNumbers * start);
            for (int bin = 0; bin < header; bin++)
            {
                Numbers[bin] = (uint)places[bin];
            }

            for (int i = 0; i < count; i++)
            {
                var (low, high) = BinsOf(Stamps[i].Stamp);
                var packed = Pack(Stamps[i]);
                for (int y = low.y; y <= high.y; y++)
                {
                    for (int x = low.x; x <= high.x; x++)
                    {
                        int at = header + PlaceNumbers * places[y * Window.Bins.x + x]++;
                        Numbers[at] = packed.x;
                        Numbers[at + 1] = packed.y;
                        Numbers[at + 2] = packed.z;
                    }
                }
            }
        }

        /// <summary>How many stamps fit in so many places of the bins; when not all do, the nearest to the middle come first.</summary>
        private int CountFitting(int most)
        {
            int places = 0;
            for (int i = 0; i < Stamps.Length; i++)
            {
                places += CountPlaces(Stamps[i].Stamp);
            }

            if (places <= most)
            {
                return Stamps.Length;
            }

            Stamps.Sort(new NearestFirst { Middle = Middle });
            int count = 0;
            for (places = CountPlaces(Stamps[0].Stamp); places <= most; places += CountPlaces(Stamps[count].Stamp))
            {
                count++;
            }

            return count;
        }

        private int CountPlaces(in PressStamp stamp)
        {
            var (low, high) = BinsOf(stamp);
            return math.max(high.x - low.x + 1, 0) * math.max(high.y - low.y + 1, 0);
        }

        /// <summary>The first and the last bin a stamp touches on each axis; the first past the last one when it is outside the window.</summary>
        private (int2 Low, int2 High) BinsOf(in PressStamp stamp)
        {
            var from = stamp.Foot - Window.Low;
            var low = math.floor((from - new float2(stamp.HalfWidth, stamp.Before + stamp.Blades * Highest)) * Window.PerUnit);
            var high = math.floor((from + new float2(stamp.HalfWidth, stamp.Behind)) * Window.PerUnit);
            return (math.max((int2)low, 0), math.min((int2)high, Window.Bins - 1));
        }

        private uint3 Pack(in PressedStamp pressed)
        {
            var stamp = pressed.Stamp;
            var foot = (uint2)math.clamp(math.round((stamp.Foot - Window.Low) * PixelsPerUnit * FootSteps), 0f, 65535f);
            var reach = (uint3)math.clamp(math.round(new float3(stamp.HalfWidth, stamp.Before, stamp.Behind) * PixelsPerUnit * ReachSteps), 1f, 255f);
            uint loss = (uint)math.round(math.saturate(stamp.Loss) * 255f);
            uint down = (uint)math.round(math.saturate(pressed.Pressed) * 65535f);
            uint blades = (uint)math.round(math.saturate(stamp.Blades) * 255f);
            return new uint3(foot.x | foot.y << 16, reach.x | reach.y << 8 | reach.z << 16 | loss << 24, down | blades << 16);
        }

        private struct NearestFirst : IComparer<PressedStamp>
        {
            public float2 Middle;

            public int Compare(PressedStamp first, PressedStamp second)
            {
                return math.distancesq(first.Stamp.Foot, Middle).CompareTo(math.distancesq(second.Stamp.Foot, Middle));
            }
        }
    }
}
