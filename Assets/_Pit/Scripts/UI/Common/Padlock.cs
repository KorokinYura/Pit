using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>A button that draws a closed or an open padlock. It decides nothing.</summary>
    public sealed class Padlock : MonoBehaviour
    {
        public Button Control = null!;

        [Header("Closed")]
        public Sprite Closed = null!;
        public Sprite ClosedHover = null!;
        public Sprite ClosedPressed = null!;

        [Header("Open")]
        public Sprite Open = null!;
        public Sprite OpenHover = null!;
        public Sprite OpenPressed = null!;

        public void Show(bool isClosed)
        {
            Control.image.sprite = isClosed ? Closed : Open;
            Control.spriteState = isClosed
                ? new SpriteState { highlightedSprite = ClosedHover, pressedSprite = ClosedPressed }
                : new SpriteState { highlightedSprite = OpenHover, pressedSprite = OpenPressed };
        }
    }
}
