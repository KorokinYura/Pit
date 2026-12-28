using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>One shot of an effect that launches them (<see cref="EffectAsset.LaunchedSkill"/>) as it waits over its holder.</summary>
    [Serializable]
    public sealed class WaitingShot
    {
        [Tooltip("It grows into its place, played once, and its last frame stays until it flies. Pivot in its middle, seen from the front, never mirrored.")]
        public SpriteClip Clip = new SpriteClip();
        [Tooltip("Its middle, in world units of the view from the holder's feet.")]
        public Vector2 Offset;
    }
}
