using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The drawn objects of one unit, the two tick positions it is drawn between, what it shows (look, facing, clip) and
    /// the values last written to its objects (a pooled view keeps them, so a write that would change nothing is
    /// skipped). Plain data: <see cref="UnitViews"/> moves and animates it, <see cref="UnitViewFactory"/> builds and
    /// styles it.
    /// </summary>
    public sealed class UnitView : IView
    {
        public UnitView(GameObject root, Transform layers, SpriteRenderer body, Transform healthBar, Transform healthFill)
        {
            Root = root;
            Layers = layers;
            Body = body;
            HealthBar = healthBar;
            HealthFill = healthFill;
        }

        /// <summary>Stands at the unit's feet in the view root's space; everything else is its child.</summary>
        public GameObject Root { get; }

        /// <summary>
        /// The body's sprite layers, sorted as one at the feet (a sorting group); its x scale is -1 for a mirrored facing.
        /// </summary>
        public Transform Layers { get; }

        public SpriteRenderer Body { get; }

        /// <summary>Back and fill of the health bar, sized and placed above the body.</summary>
        public Transform HealthBar { get; }

        /// <summary>Its x scale is the health fraction.</summary>
        public Transform HealthFill { get; }

        /// <summary>Local position at the tick before <see cref="Tick"/>.</summary>
        public float2 Previous { get; set; }

        /// <summary>Local position at <see cref="Tick"/>.</summary>
        public float2 Current { get; set; }

        /// <summary>The tick <see cref="Current"/> was read at.</summary>
        public uint Tick { get; set; }

        /// <summary>The look it is styled for (a complete one); null until it is first styled.</summary>
        public BodyLook? Look { get; set; }

        /// <summary>The direction it faces; the layers' mirroring is written with it.</summary>
        public Facing Facing { get; set; }

        /// <summary>The clip it plays.</summary>
        public UnitClip Clip { get; set; }

        /// <summary>Where in a looping clip the view runs relative to others (0..1 of a loop), so units don't animate in step.</summary>
        public float Phase { get; set; }

        /// <summary>When <see cref="Clip"/> started, in the presentation's (scaled) seconds.</summary>
        public float ClipStart { get; set; }

        /// <summary>The start tick of the swing whose attack clip it played last; null when none since it was taken.</summary>
        public uint? SwingStart { get; set; }

        /// <summary>The tick that swing lands in: a swing that is gone on a tick before this one was cancelled.</summary>
        public uint SwingImpact { get; set; }

        /// <summary>Seconds from that swing's start to its impact, when the attack clip shows its hit frame.</summary>
        public float SecondsToImpact { get; set; }

        /// <summary>The frame of <see cref="Clip"/> last written to the body; -1 when the next frame must be written.</summary>
        public int Frame { get; set; } = -1;

        /// <summary>The root's local position as last written.</summary>
        public Vector3 Position { get; set; }

        /// <summary>The health fill's x scale as last written.</summary>
        public float HealthFraction { get; set; }
    }
}
