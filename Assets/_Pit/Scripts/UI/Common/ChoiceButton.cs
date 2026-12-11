using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>A button that can be shown as the chosen one: then it keeps that look whatever the pointer does.</summary>
    public sealed class ChoiceButton : Button
    {
        public Sprite Plain = null!;
        public Sprite Chosen = null!;

        // The hovered and pressed looks while it isn't chosen.
        private SpriteState _plainStates;

        private bool _isLit;

        public bool IsChosen { get; private set; }

        public void Choose(bool isChosen)
        {
            if (isChosen == IsChosen)
            {
                return;
            }

            IsChosen = isChosen;
            if (isChosen)
            {
                _plainStates = spriteState;
            }

            spriteState = isChosen ? default : _plainStates;
            Draw();
        }

        /// <summary>Whether it would take what is dragged: then, unless it is the chosen one, it looks as if hovered.</summary>
        public void Light(bool isLit)
        {
            if (isLit != _isLit)
            {
                _isLit = isLit;
                Draw();
            }
        }

        private void Draw()
        {
            image.sprite = IsChosen ? Chosen : _isLit ? spriteState.highlightedSprite : Plain;
        }
    }
}
