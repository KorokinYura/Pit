using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>Which frame of a clip shows a time after the clip started.</summary>
    public readonly struct ClipPlayer
    {
        /// <summary>The frame of a looping clip <paramref name="elapsed"/> seconds after its start; 0 before it.</summary>
        public int LoopFrame(int frameCount, float framesPerSecond, float elapsed)
        {
            return frameCount > 0 ? FramesSince(framesPerSecond, elapsed) % frameCount : 0;
        }

        /// <summary>The frame of a clip played once: it holds the last frame after the end.</summary>
        public int OnceFrame(int frameCount, float framesPerSecond, float elapsed)
        {
            return frameCount > 0 ? Mathf.Min(FramesSince(framesPerSecond, elapsed), frameCount - 1) : 0;
        }

        /// <summary>
        /// The frame of a clip played once backward, from its last frame to its first: it holds the last one before the start
        /// and the first one after the end.
        /// </summary>
        public int BackwardFrame(int frameCount, float framesPerSecond, float elapsed)
        {
            return Mathf.Max(frameCount - 1 - FramesSince(framesPerSecond, elapsed), 0);
        }

        /// <summary>The frame of a clip played once that then ends: -1 once it is over.</summary>
        public int PassingFrame(int frameCount, float framesPerSecond, float elapsed)
        {
            int frame = FramesSince(framesPerSecond, elapsed);
            return frame < frameCount ? frame : -1;
        }

        /// <summary>The frame that shows a share of a clip that has no rate of its own: the frames share the whole evenly, the last one holds past it.</summary>
        public int ShareFrame(int frameCount, float share)
        {
            return Mathf.Clamp(Mathf.FloorToInt(share * frameCount), 0, frameCount - 1);
        }

        /// <summary>
        /// The frame of a swing's clip <paramref name="elapsed"/> seconds after its swing started, so that its
        /// <paramref name="hitFrame"/> shows exactly at the impact, <paramref name="secondsToImpact"/> after the start: the
        /// frames before the hit frame share that time evenly (a hit on frame 0 holds it until then), the rest play at
        /// <paramref name="framesPerSecond"/>; -1 once the clip is over. A clip that goes on from an earlier blow starts on
        /// <paramref name="firstFrame"/>: only the frames from there share the time.
        /// </summary>
        public int AttackFrame(int frameCount, int hitFrame, float framesPerSecond, float elapsed, float secondsToImpact, int firstFrame = 0)
        {
            if (frameCount <= 0)
            {
                return -1;
            }

            if (elapsed < secondsToImpact)
            {
                int windUp = elapsed > 0f ? Mathf.FloorToInt(elapsed / secondsToImpact * (hitFrame - firstFrame)) : 0;
                return firstFrame + Mathf.Min(windUp, Mathf.Max(hitFrame - 1 - firstFrame, 0));
            }

            int frame = hitFrame + FramesSince(framesPerSecond, elapsed - secondsToImpact);
            return frame < frameCount ? frame : -1;
        }

        /// <summary>
        /// <see cref="AttackFrame"/> of a clip whose <paramref name="heldCount"/> frames from <paramref name="heldFrom"/> on, before the
        /// hit frame, are held for as long as the impact takes. With time to spare the frames before them play at
        /// <paramref name="framesPerSecond"/>, they go round, and the frames after them end exactly at the impact. With less, the
        /// frames before and after them share the time evenly and they are skipped.
        /// </summary>
        public int HeldAttackFrame(int frameCount, int hitFrame, float framesPerSecond, float elapsed, float secondsToImpact, int heldFrom, int heldCount)
        {
            if (heldCount == 0 || elapsed >= secondsToImpact)
            {
                return AttackFrame(frameCount, hitFrame, framesPerSecond, elapsed, secondsToImpact);
            }

            int moving = hitFrame - heldCount;
            int frame;
            if (secondsToImpact * framesPerSecond <= moving)
            {
                frame = AttackFrame(moving + 1, moving, framesPerSecond, elapsed, secondsToImpact);
                return frame < heldFrom ? frame : frame + heldCount;
            }

            int left = Mathf.CeilToInt((secondsToImpact - elapsed) * framesPerSecond);
            if (left <= moving - heldFrom)
            {
                return hitFrame - left;
            }

            frame = FramesSince(framesPerSecond, elapsed);
            return frame < heldFrom ? frame : heldFrom + (frame - heldFrom) % heldCount;
        }

        /// <summary>
        /// The frame of a swing's clip that winds up again to the blow just drawn, for a use's next hit,
        /// <paramref name="elapsed"/> seconds after the hit before it: the hit frame for <paramref name="holdSeconds"/> (at
        /// most the whole time to the impact), then <see cref="AttackFrame"/> from <paramref name="firstFrame"/>, so the hit
        /// frame shows again exactly at the next impact.
        /// </summary>
        public int NextHitFrame(int frameCount, int hitFrame, float framesPerSecond, float elapsed, float secondsToImpact, float holdSeconds, int firstFrame = 0)
        {
            if (elapsed >= secondsToImpact)
            {
                return AttackFrame(frameCount, hitFrame, framesPerSecond, elapsed, secondsToImpact);
            }

            // The start of a clip without time to its impact is its hit frame.
            return elapsed < holdSeconds
                ? AttackFrame(frameCount, hitFrame, framesPerSecond, 0f, 0f)
                : AttackFrame(frameCount, hitFrame, framesPerSecond, elapsed - holdSeconds, secondsToImpact - holdSeconds, firstFrame);
        }

        private int FramesSince(float framesPerSecond, float elapsed)
        {
            return elapsed > 0f ? Mathf.FloorToInt(elapsed * framesPerSecond) : 0;
        }
    }
}
