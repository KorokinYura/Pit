using System.Text;
using UnityEngine.InputSystem;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// The keys bound to an action as a tooltip names them: "I, Tab". Read from each binding's path, not from the keyboard,
    /// so they don't follow its layout (on a Russian one the key I would read "Ш").
    /// </summary>
    public sealed class KeyNames
    {
        private const string Separator = ", ";

        private readonly StringBuilder _text = new StringBuilder();

        /// <summary>The path of its first binding that is no composite; "" for an action without one.</summary>
        public string FirstPathOf(InputAction action)
        {
            foreach (var binding in action.bindings)
            {
                if (!binding.isComposite && !binding.isPartOfComposite && !string.IsNullOrEmpty(binding.effectivePath))
                {
                    return binding.effectivePath;
                }
            }

            return "";
        }

        /// <summary>What a binding's path is called: "Space", "Middle Button".</summary>
        public string NameOf(string path)
        {
            return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        }

        /// <summary>Its bindings' keys joined by commas, a composite's parts left out; "" for an action without one.</summary>
        public string Of(InputAction action)
        {
            _text.Clear();
            foreach (var binding in action.bindings)
            {
                if (binding.isComposite || binding.isPartOfComposite || string.IsNullOrEmpty(binding.effectivePath))
                {
                    continue;
                }

                if (_text.Length > 0)
                {
                    _text.Append(Separator);
                }

                _text.Append(NameOf(binding.effectivePath));
            }

            return _text.ToString();
        }
    }
}
