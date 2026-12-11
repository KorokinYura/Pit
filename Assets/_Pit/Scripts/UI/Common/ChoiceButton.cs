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

            image.sprite = isChosen ? Chosen : Plain;
            spriteState = isChosen ? default : _plainStates;
        }
    }
}
