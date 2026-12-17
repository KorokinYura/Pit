using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// One skin tone's swatch in the tavern's editor (manifest tavern.editor.skin): its frame (swatch, swatch_hover,
    /// swatch_selected when chosen) with the tone's color filled in, the tone's name in its tooltip. It draws only what
    /// changed.
    /// </summary>
    public sealed class SwatchView : MonoBehaviour, IViewReset
    {
        [Tooltip("The frame; Plain swatch, Chosen swatch_selected, highlighted swatch_hover; no navigation.")]
        public ChoiceButton Button = null!;
        [Tooltip("swatch_fill inside the frame, tinted with the tone's color; decoration.")]
        public Image Fill = null!;
        [Tooltip("The tone's name.")]
        public HoverTip Tip = null!;

        /// <summary>The tone the swatch shows; none for a hidden one.</summary>
        public ContentId Tone { get; private set; }

        /// <summary>Once, when the swatch is made.</summary>
        public void Attach(Tooltip tooltip)
        {
            Tip.Attach(tooltip, "", "");
        }

        /// <summary>A tone, its color (the fill off without one) and its name, written when the tone changed; chosen or not.</summary>
        public void Show(ContentId tone, bool hasColor, Color color, string name, bool isChosen)
        {
            if (tone != Tone)
            {
                Tone = tone;
                Fill.enabled = hasColor;
                Fill.color = color;
                Tip.Say(name, "");
            }

            Button.Choose(isChosen);
        }

        public void Forget()
        {
            Tone = default;
            Tip.Say("", "");
            Button.Choose(false);
        }
    }
}
