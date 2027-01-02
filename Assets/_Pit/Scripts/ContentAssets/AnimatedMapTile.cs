using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A map tile that moves where it stands (a campfire): its tilemap plays the <see cref="Frames"/>, no code of ours does.
    /// A type of its own, since Unity calls an override of <see cref="GetTileAnimationData"/> for every tile of its type when a map is made.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Animated Map Tile")]
    public sealed class AnimatedMapTile : MapTile
    {
        [Tooltip("The pictures of a thing that moves where it stands, a campfire, played one after another for ever: sprites of one size and one pivot, the tile's own first. Empty: it stands still.")]
        public Sprite[] Frames = Array.Empty<Sprite>();

        [Min(0f)]
        [Tooltip("Frames a second of the Frames; at 0 they stand still.")]
        public float FrameRate;

        /// <summary>
        /// The <see cref="Frames"/>, if there are any, begun at a place of the loop picked by the cell, so that two fires don't flicker
        /// alike. Unscaled, as the wind: a fire burns on in a paused game and doesn't race in a fast one.
        /// </summary>
        public override bool GetTileAnimationData(Vector3Int position, ITilemap tilemap, ref TileAnimationData tileAnimationData)
        {
            if (Frames.Length == 0 || FrameRate <= 0f)
            {
                return false;
            }

            tileAnimationData.animatedSprites = Frames;
            tileAnimationData.animationSpeed = FrameRate;
            tileAnimationData.animationStartTime = Unity.Mathematics.Random.CreateFromIndex(math.hash(new int2(position.x, position.y)) >> 1).NextFloat(Frames.Length / FrameRate);
            tileAnimationData.flags = TileAnimationFlags.UnscaledTime;
            return true;
        }
    }
}
