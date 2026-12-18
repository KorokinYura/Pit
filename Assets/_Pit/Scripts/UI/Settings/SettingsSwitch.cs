using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Settings
{
    /// <summary>
    /// A settings line's checkbox: a button whose box swaps between an off and an on set of looks, each with its hover and
    /// disabled one, so hovering and a switch that is off look right in both states (a <c>ChoiceButton</c> drops its states
    /// while chosen; a click on an on switch does something). Its label is its child, so a click on the label toggles it too.
    /// </summary>
    public sealed class SettingsSwitch : Button
    {
        public Sprite Off = null!;
        public Sprite OffHover = null!;
        public Sprite OffDisabled = null!;
        public Sprite On = null!;
        public Sprite OnHover = null!;
        public Sprite OnDisabled = null!;

        public bool IsOn { get; private set; }

        /// <summary>Draws the state: the box and its hover, pressed and disabled looks.</summary>
        public void Set(bool isOn)
        {
            IsOn = isOn;
            image.sprite = isOn ? On : Off;
            spriteState = new SpriteState
            {
                highlightedSprite = isOn ? OnHover : OffHover,
                pressedSprite = isOn ? OnHover : OffHover,
                selectedSprite = null,
                disabledSprite = isOn ? OnDisabled : OffDisabled,
            };
            DoStateTransition(currentSelectionState, true);
        }
    }
}
