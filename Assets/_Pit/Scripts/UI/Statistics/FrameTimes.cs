using System;

namespace Pit.UI.Statistics
{
    /// <summary>
    /// How long the last frames took, in one ring that both the numbers and the graph read: the caller hands every frame's
    /// real time in, and twice a second (<see cref="IsRefreshed"/>) the mean and the worst are worked out of the ring.
    /// </summary>
    public sealed class FrameTimes
    {
        /// <summary>The frames left out after a restart: the one that holds it, and the two Unity may have queued behind it, which wait for it.</summary>
        public const int LeftOut = 3;

        private readonly float[] _seconds;
        private readonly float _meanSeconds;
        private readonly float _worstSeconds;
        private int _newest = -1;
        private int _count;
        private float _sinceRefresh;
        private int _toLeaveOut;

        /// <param name="capacity">The frames kept: enough for <paramref name="worstSeconds"/> at the highest frame rate, else the worst looks back less far.</param>
        /// <param name="meanSeconds">What the mean is over, and how often the numbers are refreshed.</param>
        /// <param name="worstSeconds">How long a slow frame stays the worst.</param>
        public FrameTimes(int capacity, float meanSeconds, float worstSeconds)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            _seconds = new float[capacity];
            _meanSeconds = meanSeconds;
            _worstSeconds = worstSeconds;
        }

        /// <summary>The newest frame's time, in seconds; 0 with none.</summary>
        public float Newest => _count > 0 ? _seconds[_newest] : 0f;

        /// <summary>The mean of the frames of the last moment as of the last refresh, in seconds; 0 before the first.</summary>
        public float Mean { get; private set; }

        /// <summary>The slowest frame that ended in the last few seconds as of the last refresh, in seconds; 0 before the first.</summary>
        public float Worst { get; private set; }

        /// <summary>Whether the newest frame refreshed <see cref="Mean"/> and <see cref="Worst"/>.</summary>
        public bool IsRefreshed { get; private set; }

        /// <summary>Forgets every frame, and the next <see cref="LeftOut"/> too: they hold what the restart is about (a load, the way back to the window).</summary>
        public void Restart()
        {
            _newest = -1;
            _count = 0;
            _sinceRefresh = 0f;
            _toLeaveOut = LeftOut;
            Mean = 0f;
            Worst = 0f;
            IsRefreshed = false;
        }

        /// <summary>Takes a frame's real time; false when it doesn't count (the first <see cref="LeftOut"/> after a restart, or no time at all).</summary>
        public bool TryAdd(float seconds)
        {
            IsRefreshed = false;
            if (_toLeaveOut > 0)
            {
                _toLeaveOut--;
                return false;
            }

            if (seconds <= 0f)
            {
                return false;
            }

            _newest = (_newest + 1) % _seconds.Length;
            _seconds[_newest] = seconds;
            _count = Math.Min(_count + 1, _seconds.Length);
            _sinceRefresh += seconds;
            if (_sinceRefresh >= _meanSeconds)
            {
                _sinceRefresh = 0f;
                IsRefreshed = true;
                Measure();
            }

            return true;
        }

        /// <summary>From the newest frame back, while a frame's end is inside the span; the newest always is.</summary>
        private void Measure()
        {
            float age = 0f;
            float meanSum = 0f;
            int meanCount = 0;
            float worst = 0f;
            for (int i = 0; i < _count && (i == 0 || age < _worstSeconds); i++)
            {
                float seconds = _seconds[(_newest - i + _seconds.Length) % _seconds.Length];
                if (i == 0 || age < _meanSeconds)
                {
                    meanSum += seconds;
                    meanCount++;
                }

                worst = Math.Max(worst, seconds);
                age += seconds;
            }

            Mean = meanSum / meanCount;
            Worst = worst;
        }
    }
}
