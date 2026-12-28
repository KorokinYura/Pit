using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Projectiles
{
    /// <summary>The drawn object of one projectile in flight. Plain data: <see cref="ProjectileViews"/> builds, moves and turns it.</summary>
    public sealed class ProjectileView : IView
    {
        public ProjectileView(GameObject root, SpriteRenderer sprite)
        {
            Root = root;
            Sprite = sprite;
        }

        /// <summary>On the ground under the projectile, where it sorts among the units.</summary>
        public GameObject Root { get; }

        /// <summary>Lifted above the root and turned along the way; its picture points right.</summary>
        public SpriteRenderer Sprite { get; }

        /// <summary>The loop it shows; null for a skill without one, or an unknown one.</summary>
        public SpriteClip? Clip { get; set; }

        /// <summary>When the loop started, in the presentation's (scaled) seconds.</summary>
        public float ClipStart { get; set; }

        /// <summary>The frame of the loop last written to <see cref="Sprite"/>.</summary>
        public int Frame { get; set; }

        /// <summary>Where it was a tick before <see cref="Current"/>, local to the location.</summary>
        public float2 Previous { get; set; }

        /// <summary>Its newest place, local to the location.</summary>
        public float2 Current { get; set; }

        /// <summary>The tick <see cref="Current"/> was read in.</summary>
        public uint Tick { get; set; }

        /// <summary>From the height every shot flies at to where this one waited over its shooter's head; zero for one that waited nowhere.</summary>
        public Vector2 Rest { get; set; }

        /// <summary>From its launch to its target, in tiles; read only with a <see cref="Rest"/>.</summary>
        public float WayLength { get; set; }

        /// <summary>The share of <see cref="Rest"/> it was away from the usual height at <see cref="Previous"/>.</summary>
        public float PreviousLift { get; set; }

        /// <summary>The same at <see cref="Current"/>.</summary>
        public float CurrentLift { get; set; }

        /// <summary>The sprite's distance from the usual height last written.</summary>
        public Vector2 Lift { get; set; }

        /// <summary>The root's place last written, in the view root's space.</summary>
        public Vector3 Position { get; set; }
    }
}
