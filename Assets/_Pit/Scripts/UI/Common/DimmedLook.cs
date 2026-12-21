using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// The one look of what can't be used now, wherever it shows: its image drawn grey (UiConfig.DimmedIconMaterial), so
    /// it reads apart from a cooldown's dark sweep, and darkened. A slot (<see cref="SlotView"/>) is darkened by its overlay
    /// (UiConfig.DimmedSlotColor) and only greys its icon and background here; an image with no overlay over it (a forge
    /// recipe's or a tavern class's row icon) takes the overlay's darkening as its tint, so both look alike.
    /// </summary>
    public readonly struct DimmedLook
    {
        private readonly Material _grey;

        public DimmedLook(UiConfig config)
        {
            _grey = config.DimmedIconMaterial;
            // The overlay blends in linear color, black at its alpha: it leaves 1 - alpha of what is under it. A tint is
            // given in gamma space and turned linear by the canvas.
            float left = 1f - config.DimmedSlotColor.a;
            Darkening = new Color(left, left, left, 1f).gamma;
        }

        /// <summary>The tint that darkens an image as a dimmed slot's overlay darkens its icon.</summary>
        public Color Darkening { get; }

        /// <summary>Grey or the default UI material (null); a slot's overlay darkens it.</summary>
        public void Grey(Image image, bool isDimmed)
        {
            image.material = isDimmed ? _grey : null;
        }

        /// <summary>Grey and darkened, or the default material in its plain tint: for an image with no overlay over it.</summary>
        public void Paint(Image image, bool isDimmed, Color plain)
        {
            Grey(image, isDimmed);
            image.color = isDimmed ? Darkening : plain;
        }
    }
}
