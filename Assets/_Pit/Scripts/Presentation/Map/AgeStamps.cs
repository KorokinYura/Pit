using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The life of the stamps in tall grass, a step of time on: whoever presses has one that goes with it and sinks in, and leaves
    /// others behind on its way, each of which holds a moment, rises and goes. So trodden grass rises in the order it was trodden.
    /// </summary>
    [BurstCompile]
    internal struct AgeStamps : IJob
    {
        // How far somebody goes before it leaves the next stamp, as a share of the patch: they overlap, so its way has no gaps.
        private const float StepShare = 0.5f;

        /// <summary>Everything that presses now.</summary>
        [ReadOnly] public NativeArray<PressStamp> Pressing;
        public NativeHashMap<StampKey, LiveStamp> Live;

        /// <summary>The stamps left behind.</summary>
        public NativeList<PressedStamp> Trail;

        /// <summary>All stamps after the step.</summary>
        public NativeList<PressedStamp> Stamps;

        /// <summary>The window of the step before: who is new outside of it stood there already, so its grass is down at once.</summary>
        public PressWindow Before;
        public PressWindow Window;

        /// <summary>A number no step before had.</summary>
        public uint Step;
        public float Seconds;
        public float Speed;
        public float HoldSeconds;
        public float RiseSeconds;

        public void Execute()
        {
            Raise();
            SinkIn();
            LeaveTheGone();
            Stamps.Clear();
            foreach (var pair in Live)
            {
                Stamps.Add(pair.Value.Now);
            }

            Stamps.AddRange(Trail.AsArray());
        }

        private void Raise()
        {
            for (int i = Trail.Length - 1; i >= 0; i--)
            {
                var left = Trail[i];
                left.Held -= Seconds;
                // A step that ends the hold rises only for the rest of it.
                left.Pressed -= math.clamp(-left.Held, 0f, Seconds) / RiseSeconds;
                if (left.Pressed <= 0f || !Window.Contains(left.Stamp.Foot))
                {
                    Trail.RemoveAtSwapBack(i);
                    continue;
                }

                Trail[i] = left;
            }
        }

        private void SinkIn()
        {
            float sink = 1f - math.exp(-Speed * Seconds);
            foreach (var stamp in Pressing)
            {
                if (!Live.TryGetValue(stamp.Key, out var live))
                {
                    live = new LiveStamp { Now = new PressedStamp { Pressed = Before.Contains(stamp.Foot) ? 0f : 1f }, Anchor = stamp.Foot };
                }

                live.Now.Pressed = math.lerp(live.Now.Pressed, 1f, sink);
                var way = (stamp.Foot - live.Anchor) / new float2(stamp.HalfWidth, stamp.Behind);
                if (math.lengthsq(way) > StepShare * StepShare)
                {
                    LeaveAt(live.Now, live.Anchor);
                    live.Anchor = stamp.Foot;
                }

                live.Now.Stamp = stamp;
                live.Step = Step;
                Live[stamp.Key] = live;
            }
        }

        /// <summary>Who is no longer there (picked up, gone, out of the window) leaves its stamp where it was.</summary>
        private void LeaveTheGone()
        {
            if (Live.Count == Pressing.Length)
            {
                return;
            }

            using var keys = Live.GetKeyArray(Allocator.Temp);
            foreach (var key in keys)
            {
                var live = Live[key];
                if (live.Step != Step)
                {
                    LeaveAt(live.Now, live.Now.Stamp.Foot);
                    Live.Remove(key);
                }
            }
        }

        private void LeaveAt(PressedStamp stamp, float2 foot)
        {
            stamp.Stamp.Foot = foot;
            stamp.Held = HoldSeconds;
            Trail.Add(stamp);
        }
    }
}
