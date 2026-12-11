using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>A button with a text on it, which goes down with the pressed button and turns muted on a disabled one.</summary>
    public sealed class TextButton : Button
    {
        public TMP_Text Label = null!;

        private float _pressedDrop;
        private Color _usable = Color.white;
        private Color _disabled = Color.white;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config)
        {
            _pressedDrop = config.PressedLabelDrop;
            _usable = config.TextColor;
            _disabled = config.DisabledTextColor;
            DoStateTransition(currentSelectionState, true);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            // Also called while the component is being added.
            if (Label == null)
            {
                return;
            }

            Label.rectTransform.anchoredPosition = new Vector2(0f, state == SelectionState.Pressed ? -_pressedDrop : 0f);
            Label.color = state == SelectionState.Disabled ? _disabled : _usable;
        }
    }
}
