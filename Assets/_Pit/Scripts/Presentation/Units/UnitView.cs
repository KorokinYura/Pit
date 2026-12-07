using Pit.Sim.Physics;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The drawn objects of one unit, the two tick positions it is drawn between and the values last written to its
    /// objects (a pooled view keeps them, so a write that would change nothing is skipped). Plain data:
    /// <see cref="UnitViews"/> moves it, <see cref="UnitViewFactory"/> builds and styles it.
    /// </summary>
    public sealed class UnitView : IView
    {
        public UnitView(GameObject root, SpriteRenderer body, Transform healthBar, Transform healthFill)
        {
            Root = root;
            Body = body;
            HealthBar = healthBar;
            HealthFill = healthFill;
        }

        /// <summary>Stands at the unit's feet in the view root's space; everything else is its child.</summary>
        public GameObject Root { get; }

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

        /// <summary>The team it is styled for; meaningful once <see cref="Radius"/> is set.</summary>
        public TeamKind Team { get; set; }

        /// <summary>The body radius (ground tiles) it is styled for; negative until it is first styled.</summary>
        public float Radius { get; set; } = -1f;

        /// <summary>The root's local position as last written.</summary>
        public Vector3 Position { get; set; }

        /// <summary>The health fill's x scale as last written.</summary>
        public float HealthFraction { get; set; }
    }
}
