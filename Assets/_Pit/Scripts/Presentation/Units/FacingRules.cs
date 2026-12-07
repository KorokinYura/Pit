using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>Which way a body faces from how it moves on screen, and how a facing is drawn.</summary>
    public readonly struct FacingRules
    {
        /// <summary>
        /// The facing of a body that moved by <paramref name="screenDelta"/>: right when x ≥ 0, back when y &gt; 0. A move
        /// shorter than <paramref name="threshold"/> keeps <paramref name="previous"/>; a move whose x (or y) is less than
        /// <paramref name="deadZone"/> of its length keeps the previous side (or front/back), so a straight vertical (or
        /// horizontal) move doesn't flip on rounding noise.
        /// </summary>
        public Facing From(Vector2 screenDelta, Facing previous, float threshold, float deadZone)
        {
            float length = screenDelta.magnitude;
            if (length < threshold || length <= 0f)
            {
                return previous;
            }

            float margin = deadZone * length;
            bool isRight = Mathf.Abs(screenDelta.x) >= margin ? screenDelta.x >= 0f : !IsMirrored(previous);
            bool isBack = Mathf.Abs(screenDelta.y) >= margin ? screenDelta.y > 0f : IsBack(previous);
            if (isBack)
            {
                return isRight ? Facing.BackRight : Facing.BackLeft;
            }

            return isRight ? Facing.FrontRight : Facing.FrontLeft;
        }

        /// <summary>The left facings are the right ones' mirror images.</summary>
        public bool IsMirrored(Facing facing) => facing == Facing.FrontLeft || facing == Facing.BackLeft;

        /// <summary>The back facings draw the clips' back frames.</summary>
        public bool IsBack(Facing facing) => facing == Facing.BackRight || facing == Facing.BackLeft;
    }
}
