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

        private int FramesSince(float framesPerSecond, float elapsed)
        {
            return elapsed > 0f ? Mathf.FloorToInt(elapsed * framesPerSecond) : 0;
        }
    }
}
