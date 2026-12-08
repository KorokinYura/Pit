using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>Which way a body faces from how it moves on screen, and how a facing is drawn.</summary>
    public readonly struct FacingRules
    {
        /// <summary>
        /// The facing of a body that moved by <paramref name="screenDelta"/>: right when x &gt; 0, left when x &lt; 0. A move
        /// shorter than <paramref name="threshold"/> keeps <paramref name="previous"/>, and so does a move whose x is at
        /// most <paramref name="deadZone"/> of its length (x = 0 always), so a straight vertical move never flips.
        /// </summary>
        public Facing From(Vector2 screenDelta, Facing previous, float threshold, float deadZone)
        {
            float length = screenDelta.magnitude;
            if (length < threshold || length <= 0f || Mathf.Abs(screenDelta.x) <= deadZone * length)
            {
                return previous;
            }

            return screenDelta.x > 0f ? Facing.Right : Facing.Left;
        }

        /// <summary>Left is the drawn right side's mirror image.</summary>
        public bool IsMirrored(Facing facing) => facing == Facing.Left;
    }
}
