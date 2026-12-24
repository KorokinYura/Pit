using System;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// How many frames a set of rendered frames has room for. A player with nothing holding it back draws far more frames
    /// between two ticks than the editor, for which the sets' own numbers were chosen.
    /// </summary>
    public readonly struct FrameRoom
    {
        // At 10 ticks a second, 1000 frames a second.
        private const int PlayerFramesPerTick = 100;

        private readonly bool _isPlayer;

        public FrameRoom(bool isPlayer)
        {
            _isPlayer = isPlayer;
        }

        /// <summary>
        /// The set's own room, in a player at least enough for its tick frames. A set with no more room than tick frames can't
        /// wait for them, so it keeps its room. One with more gets the player's room even when it doesn't wait for them, as the
        /// first hits' set (600 frames) and the switches' sets (3000, the dearest meadow's 14000), whose waits also last more frames there.
        /// </summary>
        public int Of(int capacity, int tickFrames)
        {
            return _isPlayer && capacity > tickFrames ? Math.Max(capacity, tickFrames * PlayerFramesPerTick) : capacity;
        }
    }
}
