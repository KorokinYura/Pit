using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A tile of a location map: a plain <see cref="Tile"/> that knows which of the map's tilemaps it is painted on. The
    /// bake (MapReader) rejects a map tile on another layer's tilemap and any tile that is not a map tile.
    /// A ground tile may blend into its neighbors in play (see maps.md): painting shows its own sprite, a full diamond, and
    /// the drawn map puts <see cref="Under"/> in its cells and draws <see cref="Blend"/> on a dual grid over them (the
    /// presentation's GroundBlend). A Decor tile with <see cref="Clumps"/> is tall grass or wheat: the drawn map takes it off
    /// Decor and draws the clumps (MeadowStrips), what is sown on its <see cref="Soil"/>, put on Ground. The bake never reads these fields.
    /// A ground tile with a <see cref="Water"/> depth is water; the bake blocks the deep cells. Its sprite is only for painting: the
    /// drawn map puts <see cref="Under"/> in its cells and draws the water as its <see cref="WaterLook"/> says (WaterSurface).
    /// A Decor tile with a <see cref="Flat"/> has something lying on the ground: a cell of a bridge's deck or of a jetty, lily pads. The drawn
    /// map puts it under all that stands (FlatDecor); the tile's own sprite stays on Decor only when it is another one, a rail.
    /// A tile with <see cref="Frames"/> moves where it stands (a campfire): its tilemap plays them, no code of ours does.
    /// A building is drawn in strips, one Walls tile per cell of its two front edges, the rest of its footprint holding a
    /// sprite-less block tile; a building with a window (the hub's) has its <see cref="Building"/> kind on every strip and
    /// block and a lit copy of each strip in <see cref="HoverSprite"/>. A walk spot is a Zones tile with
    /// <see cref="IsWalkSpot"/>: the hub's walkers stand there; it is no spawn zone. Building kinds and walk spots are
    /// allowed only on the hub's map, one building of each kind there, each strip with its lit copy (MapReader checks them); presentation reads them, the baked blob never holds them.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Map Tile")]
    public sealed class MapTile : Tile
    {
        public MapLayer Layer;

        [Tooltip("Empty, or exactly 16 sprites indexed by the corner mask: drawn in play on the corners between cells, each picked by which of the corner's four cells hold this tile (bit 0 the cell (i, j), bit 1 (i + 1, j), bit 2 (i, j + 1), bit 3 (i + 1, j + 1)). The floor's diamond, pivoted at its center.")]
        public Sprite[] Blend = Array.Empty<Sprite>();

        [Tooltip("The ground tile drawn in play in this tile's cells, under its blend or its water. Required with Blend, and with Water, where it must not blend itself.")]
        public MapTile? Under;

        [Tooltip("Blend tiles draw in this order, low first (ties by name), so a higher one covers a lower one where they meet.")]
        public int BlendOrder;

        [Tooltip("A ground nothing grows on (a road, dirt, cobbles, a stone floor, a sown field's soil, water): the edge of a meadow beside it never frays onto it. Leave it off for every kind of grass.")]
        public bool IsBare;

        [Tooltip("Stops feet but not shots: a fence, a stump, a log. On a Walls tile only. Low is what stands up no higher than an arrow flies (PresentationConfig.ProjectileHeight); a test holds every tile's sprite to it.")]
        public bool IsLow;

        [Tooltip("Water, on a Ground tile only. Deep stops feet but not shots; Shallow is waded through; Covered is the water under a bridge or a jetty, walked on dry.")]
        public WaterDepth Water;

        [Tooltip("How the water looks in play; required with Water. Touching cells of one look are one water, whatever their depth.")]
        public WaterLook? WaterLook;

        [Tooltip("The hub's building with a window this strip or block belongs to; None for a plain building or any other tile. Only the hub's map may hold one.")]
        public BuildingKind Building;

        [Tooltip("A building strip's lit copy, drawn while the pointer is over its building: the same rect and pivot as the strip's sprite. Only with a Building kind.")]
        public Sprite? HoverSprite;

        [Tooltip("A walk spot (a Zones tile): the hub's walkers stand and walk between these. Only the hub's map may hold one, on a walkable cell.")]
        public bool IsWalkSpot;

        [Tooltip("A short tuft of grass (a Decor tile): a map holds thousands, so play draws them together, flat on the ground under everything that stands there. Its sprite must be its whole texture, with a sway mask.")]
        public bool IsTuft;

        [Tooltip("What lies flat in this cell (a Decor tile): a piece of a bridge's deck or of a jetty, lily pads, a ruin's floor. Play draws it over the water and under everything that stands or lies on the ground. The tile's sprite is only for painting when it is the same one; a different one (a rail) stands on Decor as any other.")]
        public Sprite? Flat;

        [Tooltip("Tall grass or wheat (a Decor tile): play fills the whole cell with these clumps instead of drawing the tile's sprite, which is only for painting (MeadowStrips). Every clump of every tile is cut from one texture, its pivot in the middle of its lowest row; the more there are, the less they repeat.")]
        public Sprite[] Clumps = Array.Empty<Sprite>();

        [Tooltip("The ground tile drawn in play under what is sown; only with IsSown. Tall grass stands on the ground as painted: it hides it, and more tiles that blend cost time in every frame.")]
        public MapTile? Soil;

        [Tooltip("The clumps keep to their cells, as a sown field does; without it a meadow's corners are rounded and its edge frays.")]
        public bool IsSown;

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
