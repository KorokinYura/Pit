using TMPro;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation
{
    /// <summary>
    /// Every look-and-feel value of the presentation: sprites, tiles, the number font, colors, sizes, sorting layers, the zoom range, panning and the arrow-key step. Two kinds of tile:
    /// a ground tile is one unit of the simulation's local positions (snap distance; bodies take their size from the
    /// footprint, BodyRadius in ground tiles), a screen tile is the width of a grid cell on screen (health bar, loot and number sizes).
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Presentation Config")]
    public sealed class PresentationConfig : ScriptableObject
    {
        [Header("Map")]
        [Tooltip("Drawn on every walkable cell of the watched location.")]
        public TileBase FloorTile = null!;
        [Tooltip("Drawn on every blocked cell of the watched location.")]
        public TileBase WallTile = null!;

        [Header("Units")]
        [Tooltip("Body of every unit, pivot at its feet; tinted by team and scaled as wide as its ground footprint (BodyRadius) on screen.")]
        public Sprite UnitSprite = null!;
        public Color CharacterColor;
        public Color EnemyColor;
        [Tooltip("Sorting layer of unit bodies.")]
        public string UnitLayer = null!;
        [Tooltip("A unit that moved farther than this (ground tiles) between two observed ticks jumps there instead of sliding.")]
        public float SnapDistance;

        [Header("Health bars")]
        [Tooltip("White, pivot at its left middle; stretched to the bar size.")]
        public Sprite BarSprite = null!;
        public Color HealthBarBack;
        public Color HealthBarFill;
        [Tooltip("Width and height of the full bar, in screen tiles.")]
        public Vector2 HealthBarSize;
        [Tooltip("Gap between the top of the body and the bar, in screen tiles.")]
        public float HealthBarOffset;
        [Tooltip("Sorting layer of health bars, above the units.")]
        public string OverlayLayer = null!;

        [Header("Loot")]
        [Tooltip("A ground item, pivot at its center; tinted by rarity and scaled to the loot size.")]
        public Sprite LootSprite = null!;
        [Tooltip("Tint by rarity, indexed by the rarity value divided by 10 (common first); a rarity past the end takes the last color.")]
        public Color[] RarityColors = null!;
        [Tooltip("Width of a ground item on screen, in screen tiles.")]
        public float LootSize;
        [Tooltip("Sorting layer of ground items, above the floor and below the units.")]
        public string GroundLayer = null!;
        [Tooltip("Order of ground items within their layer; above the floor tilemap's order, so no floor tile covers an item.")]
        public int LootOrder;

        [Header("Damage and heal numbers")]
        [Tooltip("The one SDF font of the numbers, without fallbacks; drawn on the overlay layer.")]
        public TMP_FontAsset NumberFont = null!;
        [Tooltip("Damage to an enemy.")]
        public Color EnemyHitColor;
        [Tooltip("A crit on an enemy.")]
        public Color EnemyCritColor;
        [Tooltip("Damage to a character, crit or not.")]
        public Color CharacterHitColor;
        [Tooltip("Health restored, to anyone.")]
        public Color HealColor;
        [Tooltip("Height of a number's letters (one em), in screen tiles.")]
        public float NumberSize;
        [Tooltip("How high above its unit's drawn feet a number starts, in screen tiles: above the body, so it doesn't cover it.")]
        public float NumberStartHeight;
        [Tooltip("A crit's number is this many times bigger, on either side.")]
        public float CritNumberScale;
        [Tooltip("How far a number rises over its life, in screen tiles.")]
        public float NumberRise;
        [Tooltip("How long a number stays (seconds of scaled time); it fades out over that time.")]
        public float NumberSeconds;

        [Header("Camera")]
        [Tooltip("Orthographic size of the follow camera (half the screen height, in world units) at the start.")]
        public float DefaultZoom;
        [Tooltip("Smallest orthographic size: the closest zoom.")]
        public float MinZoom;
        [Tooltip("Largest orthographic size: the farthest zoom.")]
        public float MaxZoom;
        [Tooltip("Change of the orthographic size per zoom step (one mouse wheel notch).")]
        public float ZoomStep;
        [Tooltip("How far the camera moves per pixel of a middle-button drag: 1 keeps the ground under the cursor.")]
        public float PanSpeed;

        [Header("Input")]
        [Tooltip("How far ahead of the selected character (ground tiles) a held arrow key sends it on each tick.")]
        public float SteerDistance;
    }
}
