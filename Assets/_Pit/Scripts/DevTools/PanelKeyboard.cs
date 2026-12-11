using Pit.Presentation.Input;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>
    /// The debug panel has the keyboard: one of its number fields (the only elements in it that take focus) is focused.
    /// Added to <see cref="Controls"/>, so typing a count or gold doesn't press the game's keys (the bar's digits).
    /// </summary>
    public sealed class PanelKeyboard : IKeyboardTaker
    {
        private readonly UIDocument _document;

        public PanelKeyboard(UIDocument document)
        {
            _document = document;
        }

        public bool HasKeyboard => Focused != null;

        public void Release()
        {
            Focused?.Blur();
        }

        /// <summary>Null while the document has no panel, or after it is gone.</summary>
        private Focusable? Focused
        {
            get
            {
                var panel = _document != null ? _document.rootVisualElement?.panel : null;
                return panel?.focusController?.focusedElement;
            }
        }
    }
}
