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

        // Less than this off the last one, as a share of the patch's shorter side, it leaves none for a turn or a rest: hardly any grass comes free.
        private const float RestShare = 0.05f;

        // The cosine of the turn, about 25 degrees, from which on it leaves one at the corner.
        private const float TurnCosine = 0.9f;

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
                    live = new LiveStamp { Now = new PressedStamp { Stamp = stamp, Pressed = Before.Contains(stamp.Foot) ? 0f : 1f }, Anchor = stamp.Foot };
                }

                live.SinceLeft += Seconds;
                live.Now.Pressed = math.lerp(live.Now.Pressed, 1f, sink);
                if (IsLeaving(live, stamp))
                {
                    // At its last place, where the grass is still down: at the older anchor it may have risen and would go down again.
                    Leave(live.Now);
                    live.Anchor = live.Now.Stamp.Foot;
                    live.SinceLeft = 0f;
                }

                live.Now.Stamp = stamp;
                live.Step = Step;
                Live[stamp.Key] = live;
            }
        }

        /// <summary>
        /// Whether the grass that comes free as it goes on to <paramref name="next"/> needs a stamp to rise from, or it would stand up at
        /// once: half a patch on, at a turn, and when what it left last has begun to rise, as after a rest.
        /// </summary>
        private bool IsLeaving(in LiveStamp live, in PressStamp next)
        {
            var sinceAnchor = live.Now.Stamp.Foot - live.Anchor;
            var step = next.Foot - live.Now.Stamp.Foot;
            if (math.length((sinceAnchor + step) / new float2(next.HalfWidth, next.Behind)) > StepShare)
            {
                return true;
            }

            // Going up the screen it frees the grass before it, where the patch may be shorter.
            var shorter = new float2(next.HalfWidth, math.min(next.Behind, next.Before));
            sinceAnchor /= shorter;
            step /= shorter;
            bool isTurning = math.dot(sinceAnchor, step) < TurnCosine * math.length(sinceAnchor) * math.length(step);
            return isTurning
                ? math.length(sinceAnchor) > RestShare
                : math.length(sinceAnchor + step) > RestShare && live.SinceLeft > HoldSeconds;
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
                    Leave(live.Now);
                    Live.Remove(key);
                }
            }
        }

        private void Leave(PressedStamp stamp)
        {
            stamp.Held = HoldSeconds;
            Trail.Add(stamp);
        }
    }
}
