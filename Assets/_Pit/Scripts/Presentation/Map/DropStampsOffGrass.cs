using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Takes out the stamps that reach no meadow: in a brawl beside one most of those on the screen, each of which would be aged,
    /// sorted and sent to the shader for nothing. It asks all of the map's meadows, on the screen or not, so nobody's stamp comes
    /// or goes with the camera.
    /// </summary>
    [BurstCompile]
    internal struct DropStampsOffGrass : IJob
    {
        [ReadOnly] public NativeArray<MeadowArea> Meadows;
        public NativeList<PressStamp> Pressing;

        public void Execute()
        {
            for (int i = Pressing.Length - 1; i >= 0; i--)
            {
                if (!ReachesGrass(Pressing[i]))
                {
                    Pressing.RemoveAtSwapBack(i);
                }
            }
        }

        private bool ReachesGrass(in PressStamp stamp)
        {
            foreach (var meadow in Meadows)
            {
                // As far as BinStamps reckons it, by this meadow's own blades.
                var low = stamp.Foot - new float2(stamp.HalfWidth, stamp.Before + stamp.Blades * meadow.Highest);
                var high = stamp.Foot + new float2(stamp.HalfWidth, stamp.Behind);
                if (math.all(high >= meadow.Low) && math.all(low <= meadow.High))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
