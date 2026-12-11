using Pit.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>The toggle that hides and shows a group's effects. It decides nothing.</summary>
    public sealed class EffectsSwitch : MonoBehaviour
    {
        private const string Name = "Effects";

        public Button Control = null!;
        public HoverTip Tip = null!;

        [Header("Shown")]
        public Sprite On = null!;
        public Sprite OnHover = null!;
        public Sprite OnPressed = null!;

        [Header("Hidden")]
        public Sprite Off = null!;
        public Sprite OffHover = null!;
        public Sprite OffPressed = null!;

        private bool _isOn;

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect the tooltip stands right of.</param>
        public void Attach(Tooltip tooltip, RectTransform beside)
        {
            Tip.Attach(tooltip, Name, "", beside);
            Draw(true);
        }

        public void Show(bool isOn)
        {
            if (isOn != _isOn)
            {
                Draw(isOn);
            }
        }

        private void Draw(bool isOn)
        {
            _isOn = isOn;
            Control.image.sprite = isOn ? On : Off;
            Control.spriteState = isOn
                ? new SpriteState { highlightedSprite = OnHover, pressedSprite = OnPressed }
                : new SpriteState { highlightedSprite = OffHover, pressedSprite = OffPressed };
            Tip.Say(Name, isOn ? "Hide this group's effects." : "Show this group's effects.");
        }
    }
}
