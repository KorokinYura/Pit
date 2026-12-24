using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// The sixteen ways on the screen that a clip with a direction is shown for. <see cref="SkillAsset.DrawnConeWays"/> are
    /// drawn, numbered from 0 (straight up) every 22.5 degrees clockwise to the last (straight down); the ways to the left are
    /// their mirror images.
    /// </summary>
    public readonly struct ScreenWays
    {
        /// <summary>
        /// The drawn way nearest to a move on the screen, and whether it is shown mirrored; straight up and straight down never
        /// are.
        /// </summary>
        public int Nearest(Vector2 move, out bool isMirrored)
        {
            const int last = SkillAsset.DrawnConeWays - 1;
            float fromUp = Mathf.Atan2(Mathf.Abs(move.x), move.y) / Mathf.PI;
            int way = Mathf.RoundToInt(fromUp * last);
            isMirrored = move.x < 0f && way > 0 && way < last;
            return way;
        }
    }
}
