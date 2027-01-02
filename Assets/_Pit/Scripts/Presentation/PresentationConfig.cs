using Pit.ContentAssets;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using TMPro;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace Pit.Presentation
{
    /// <summary>
    /// Every look-and-feel value of the presentation but the maps (painted in each location's map prefab) and the looks of
    /// classes, enemies and items (on their content assets): the fallback look, the layer order, the prop fade, the wind, sprites, the font of the field's texts, colors, sizes, sorting
    /// layers, the zoom range and panning, the fade between two places. Two kinds of tile: a ground tile is one unit of the
    /// simulation's local positions (snap distance), a screen tile is the width of a grid cell on screen (move
    /// threshold, health bar, loot and number sizes). Bodies are drawn at their sprites' own size.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Presentation Config")]
    public sealed class PresentationConfig : ScriptableObject
    {
        // Tiles: far below any gust that can be seen.
        private const float MinGustSize = 0.01f;
        // Strength per second: at 0 the wind would never arrive.
        private const float MinWindEase = 0.01f;
        // Times a clip's own rate: at 0 the clip would stand, and the animator divides by it.
        private const float MinClipSpeed = 0.1f;

        [Header("Units")]
        [Tooltip("The look of a class or enemy without one, and the clip used in place of an incomplete one (no frames, a missing frame, a strike's hit frame outside its clip). Must itself be complete.")]
        public BodyLook FallbackLook = new BodyLook();
        [Tooltip("Sorting layer of unit bodies.")]
        public string UnitLayer = null!;
        [Tooltip("How a unit's layers sort, bottom first, whichever way it faces (units are drawn from the front only); each layer exactly once.")]
        [FormerlySerializedAs("FrontLayerOrder")]
        public UnitLayer[] LayerOrder = null!;
        [Tooltip("A standing unit starts walking when its drawn position moves at least this far (screen tiles) per simulation tick; less keeps it standing (idle, its facing kept).")]
        public float MoveThreshold;
        [Tooltip("A walking unit keeps walking while it moves at least this far (screen tiles) per tick; below it stops. At most MoveThreshold: the gap keeps units jostled in a crowd from flickering between walk and idle. Of a unit that walks slower than the ordinary speed both are as much lower.")]
        public float StopThreshold;
        [Tooltip("A move whose screen x is less than this share of its length keeps the unit's left or right side, so walking straight up or down the screen doesn't flip on rounding noise.")]
        [Range(0f, 0.5f)]
        public float FacingDeadZone;
        [Tooltip("A unit that moved farther than this (ground tiles) between two observed ticks jumps there instead of sliding.")]
        public float SnapDistance;
        [Tooltip("In a use of more hits than its clip has blows, how long the clip shows the last blow's hit frame before it winds up to it again (seconds of scaled time), at most the whole time between two hits. Between drawn blows it doesn't stop.")]
        [Min(0f)]
        public float HitHoldSeconds;
        [Tooltip("How long after its last swing's impact, or that swing's cancel, a standing unit stands ready instead of idle (seconds of scaled time). Longer than the wait between two shots of a bow.")]
        [Min(0f)]
        public float ReadySeconds;
        [Tooltip("How many times faster than in a walk the walk clip of a charging unit plays.")]
        [Min(MinClipSpeed)]
        public float ChargeClipSpeed = 1f;
        [Tooltip("How long a fallen unit lies on its die clip's last frame (seconds of scaled time) before it fades.")]
        public float CorpseSeconds;
        [Tooltip("How long a fallen unit takes to fade out after lying (seconds of scaled time); then it is gone.")]
        public float CorpseFadeSeconds;

        [Tooltip("The soft shadow under a standing unit, pivot at its center; drawn in its own colors, scaled to the width its unit's look gives (BodyLook.ShadowWidth).")]
        public Sprite ShadowSprite = null!;
        [Tooltip("Order of the shadows on the ground layer (GroundLayer): above LootOrder, so above every map's floor, its blends, the paths and the aimed skill's shape too.")]
        public int ShadowOrder;

        [Header("Projectiles")]
        [Tooltip("How high above the ground a projectile flies, in screen tiles: the hands of a character that shoots.")]
        public float ProjectileHeight;

        [Header("Map")]
        [Tooltip("The alpha a Walls prop (a tree crown, a wall) fades to while it alone is drawn over a unit behind it, and the most any prop over a unit keeps. At most 1 - PropFadeVisibleShare, or that share decides for a lone prop too.")]
        [Range(0f, 1f)]
        public float PropFadeAlpha;
        [Tooltip("How long a full fade takes, from opaque however deep and back the same way (seconds of unscaled time, so a fade finishes while the game is paused or sped up); 0 fades and returns at once.")]
        [Min(0f)]
        public float PropFadeSeconds;
        [Tooltip("The share of a unit meant to stay visible under several props: the more of them, the more see-through each, below PropFadeAlpha, until PropFadeMinAlpha stops it.")]
        [Range(0f, 1f)]
        public float PropFadeVisibleShare;
        [Tooltip("The least alpha a prop over a unit keeps, however many stand over it, so a wood over a unit never goes out of sight; it wins over PropFadeVisibleShare, so under very many props less than that share shows.")]
        [Range(0f, 1f)]
        public float PropFadeMinAlpha;
        [Tooltip("Props fade only over units on the screen or this close to it (screen tiles), so they are faded when the unit comes into view.")]
        [Min(0f)]
        public float PropFadeScreenMargin;
        [Tooltip("Draws every map's Walls and Decor in play, so the wind bends the plants on them (Plant.shader), and the short tufts of grass on the ground layer (TuftOrder); a prop without a sway mask stands still. The units and projectiles among them are drawn with it too, without wind. GPU instancing stays off. Play uses copies (Wind, with the values below; SortedSpriteMaterial).")]
        public Material PlantMaterial = null!;

        [Tooltip("Order of the short tufts of grass (MapTile.IsTuft), one mesh, on the ground layer: above every map's Ground and blend orders, below WaterOrder.")]
        public int TuftOrder;

        [Header("Water")]
        [Tooltip("Draws a map's waters (MapTile.Water, Water.shader): the bed's picture and the bank's colors are its own, a water's colors come from its WaterLook. Play uses copies (Wind).")]
        public Material WaterMaterial = null!;
        [Tooltip("The mean color of the bed's picture (WaterMaterial's), for what is drawn over the shallows in their color.")]
        public Color BedColor;
        [Tooltip("Which of a water's Tones (WaterLook) the shader gives most of its shallows, 0 the darkest; the bed shows through it.")]
        [Range(0, WaterLook.ToneCount - 1)]
        public int ShallowTone;
        [Tooltip("Order of the waters on the ground layer: above TuftOrder, below FlatOrder.")]
        public int WaterOrder;
        [Tooltip("Order of what lies flat on the water (a bridge's deck, a jetty, lily pads) on the ground layer: above WaterOrder, below EdgeShadeOrder.")]
        public int FlatOrder;
        [Tooltip("Where a water ends, and how high its bank is.")]
        public WaterEdge WaterEdge;
        [Tooltip("How fast the ripples run in the calm: times 13 it is art pixels per second along the screen (seconds of unscaled time, as the wind's).")]
        [Min(0f)]
        public float WaterCalmSpeed;
        [Tooltip("How much faster they run in a wind of strength 1, added to WaterCalmSpeed; a weaker wind adds its share.")]
        [Min(0f)]
        public float WaterWindSpeed;
        [Tooltip("The rings of fish on deep water.")]
        public WaterRings WaterRings;
        [Tooltip("The water around the feet of a human who wades: about boot-deep.")]
        public WadeClips Wade = new WadeClips();
        [Tooltip("The same of a beast (lower than GrassTallUnit): only the paws are under, so a rat in a ford stays readable.")]
        public WadeClips SmallWade = new WadeClips();
        [Tooltip("The same of a wide beast (WideWadeFrom), whose hind feet stand far from its middle.")]
        public WadeClips WideWade = new WadeClips();
        [Tooltip("From which half of its width on a beast has WideWade (units; a body is as wide as its shadow).")]
        [Min(0f)]
        public float WideWadeFrom;
        [Tooltip("The splash of a step in the shallows, gray, colored by the water's Foam; pivot at the soles.")]
        public SpriteClip Splash = new SpriteClip();
        [Tooltip("The same under a beast (lower than GrassTallUnit).")]
        public SpriteClip SmallSplash = new SpriteClip();
        [Tooltip("The middle gray of the patch's picture: in the color of the shallows divided by it the patch looks like the water around it.")]
        [Range(0.1f, 1f)]
        public float WadeGray = 1f;
        [Tooltip("How much the patch hides of the feet: 1 all.")]
        [Range(0f, 1f)]
        public float WadeCover;
        [Tooltip("How long the shore must leave the patch room again before a body that lost it there gets it back, so it doesn't flicker along the bank (seconds).")]
        [Min(0f)]
        public float WadeReturnSeconds;
        [Tooltip("The way between two splashes of one who wades (cells).")]
        [Min(0.1f)]
        public float SplashStride;
        [Tooltip("How far to the side of the feet a splash is, to the left and to the right in turns (units).")]
        [Min(0f)]
        public float SplashAside;
        [Tooltip("The most splashes at once in the watched location, on the screen or not; a new one past it is not drawn.")]
        [Min(0)]
        public int SplashMax;

        [Header("Wind")]
        [Tooltip("How far the light wind bends the plants: 0 none, 1 the strongest their sway masks have room for. The calm's strength is always 0.")]
        [Range(0f, 1f)]
        public float LightWindStrength;
        [Tooltip("How fast the light wind's gusts travel over the map, to the right (tiles, a cell's width on the screen, per second of unscaled time). In the calm they stand.")]
        [Min(0f)]
        public float LightGustSpeed;
        [Tooltip("How far the strong wind bends the plants, as LightWindStrength.")]
        [Range(0f, 1f)]
        public float StrongWindStrength;
        [Tooltip("How fast the strong wind's gusts travel, as LightGustSpeed.")]
        [Min(0f)]
        public float StrongGustSpeed;
        [Tooltip("How fast the wind goes over to what the player chose in the settings: strength per second of unscaled time. The gusts' speed changes along with it and arrives with it.")]
        [Min(MinWindEase)]
        public float ChosenWindEase;
        [Tooltip("The same when the wind changes by itself (the setting Changing).")]
        [Min(MinWindEase)]
        public float ChangingWindEase;
        [Tooltip("The shortest light spell of a wind that changes by itself (seconds of unscaled time, the change to it included).")]
        [Min(0f)]
        public float LightSpellSecondsMin;
        [Tooltip("The longest light spell; at least LightSpellSecondsMin.")]
        [Min(0f)]
        public float LightSpellSecondsMax;
        [Tooltip("The shortest strong spell (seconds of unscaled time, the change to it included).")]
        [Min(0f)]
        public float StrongSpellSecondsMin;
        [Tooltip("The longest strong spell; at least StrongSpellSecondsMin.")]
        [Min(0f)]
        public float StrongSpellSecondsMax;
        [Tooltip("A gust's length along the screen (x) and up it (y), in tiles; lifted to 0.01 at least, since the wind divides by it. A change while playing moves the gusts at once.")]
        public Vector2 GustSize;
        [Tooltip("The most one frame moves the wind (seconds): a longer frame, or the window back after hours, moves it by this much, so the plants don't jump.")]
        [Min(0f)]
        public float MaxWindStep;

        [Header("Grass")]
        [Tooltip("Tall grass and wheat (MapTile.Clumps) are drawn in strips across the screen, sorted among the units: from this orthographic size on in half as many, twice as high ones. Fewer cost less, but a strip covers whoever stands in it also with some of the grass behind, in the high ones more (the Behind of GrassTallReach and GrassLowReach presses it down).")]
        [Min(0f)]
        public float GrassWideZoom;
        [Tooltip("The most of those strips made in a frame for the meadows beside the screen, before the camera gets there; those on the screen are made at once. More are ready sooner and cost each of these frames more.")]
        [Min(1)]
        public int GrassAheadBands;
        [Tooltip("How far the wind moves a clump's tip at a bend of 1, as a share of its height; the strong wind's gusts bend it by up to 2.")]
        [Range(0f, 1f)]
        public float GrassLean;
        [Tooltip("The size of the patches the edges below fray in (art pixels along the screen and up it), at least 1.")]
        public Vector2 GrassPatchSize;
        [Tooltip("Where a meadow of grass ends, and how its clumps get lower there.")]
        public MeadowEdge GrassEdge;
        [Tooltip("Where the waist-high grass in a meadow ends and the knee-high begins, and how the high clumps get lower there.")]
        public MeadowEdge HighGrassEdge;
        [Tooltip("The share of the meadow around a clump's foot, before any noise, from which on it may be waist-high: nearer the outer edge it is knee-high, so in a meadow that also has knee-high cells a knee-high ring stands around a waist-high patch however it is painted; a meadow of waist-high cells alone has none. The high clumps rise from there to their whole height where the share is full.")]
        [Range(0.5f, 0.99f)]
        public float HighGrassShare;
        [Tooltip("Where a sown field ends (MapTile.IsSown): a short reach keeps its sides straight.")]
        public MeadowEdge SownEdge;
        [Tooltip("How much of its height a knee-high clump has right beside the waist-high grass: above 1, so the two meet halfway.")]
        [Range(1f, 2f)]
        public float GrassBesideHigh;
        [Tooltip("How fast tall grass goes down under who steps into it: higher is faster; after 1 / this many seconds about a third of the way is left. The seconds here and below are unscaled.")]
        [Min(0.1f)]
        public float GrassPressSpeed;
        [Tooltip("How long trodden grass stays down once nobody is on it (seconds). Whoever walks slowly leaves a new patch behind each time, so a shorter one costs more.")]
        [Min(0.05f)]
        public float GrassHoldSeconds;
        [Tooltip("How long it then takes to rise (seconds).")]
        [Min(0.01f)]
        public float GrassRiseSeconds;
        [Tooltip("The share of its height a blade loses under someone taller than GrassTallUnit: the grass covers their legs.")]
        [Range(0f, 0.95f)]
        public float GrassPressed;
        [Tooltip("The same under a lower one, a body and loot: so much that the blades don't cover it.")]
        [Range(0f, 0.95f)]
        public float GrassFlat;
        [Tooltip("Whoever is drawn at least this high (units, the top of its look's Frame) is seen over the grass and presses it to GrassPressed; for lower ones, bodies and loot it lies flat, and also as far toward the viewer as its blades are high. Between the beasts and the humans.")]
        [Min(0f)]
        public float GrassTallUnit;
        [Tooltip("How far tall grass is pressed around who is at least GrassTallUnit high.")]
        public PressReach GrassTallReach;
        [Tooltip("The same around a lower one, a body and a corpse. Much less, and in waist-high grass a rat is no longer seen well enough at the wide zooms (MeadowPictureTests).")]
        public PressReach GrassLowReach;
        [Tooltip("The same around loot.")]
        public PressReach GrassLootReach;
        [Tooltip("The outer share of the patch, in which the grass goes over from all the way down to standing.")]
        [Range(0.05f, 1f)]
        public float GrassPressEdge;
        [Tooltip("How far the tips of pressed blades lean away from who presses them, as a share of their height.")]
        [Range(0f, 1f)]
        public float GrassPressLean;
        [Tooltip("The share of a clump's picture, from its dark roots up, that blades all the way down don't show, or a dent would look like a hole.")]
        [Range(0f, 0.9f)]
        public float GrassPressRoots;

        [Header("Past the map")]
        [Tooltip("The darkness every location's surroundings fade into, black; the main camera's background is the same color. A color near black but not black would come out coarse on the props (a tile's color may reach the screen as a byte per channel in linear color).")]
        public Color EdgeDarkness;
        [Tooltip("The share of EdgeDarkness (in linear color) over the distance past the map's outline: 0 at the outline (time 0), 1 at the edge's depth (time 1) or before it. Ground and props darken alike; where it is 1 no prop is drawn.")]
        public AnimationCurve EdgeFade = null!;
        [Tooltip("The shade over the ground past the outline: an unlit sprite material drawing vertex colors, white itself.")]
        public Material EdgeShadeMaterial = null!;
        [Tooltip("Order of that shade on the ground layer: above every map's Ground and blend orders and TuftOrder, below EdgeWallsOrder.")]
        public int EdgeShadeOrder;
        [Tooltip("Order of a hall's walls past the map on the ground layer: above EdgeShadeOrder, below PathOrder, so paths, loot, shadows and units are drawn whole over them.")]
        public int EdgeWallsOrder;
        [Tooltip("The gap a leaving road gets: how many cells straight behind its own a tree covers on the screen, by its sprite.")]
        [Min(0)]
        public int RoadGapDepth;
        [Tooltip("And how many half steps to each side of it.")]
        [Min(0)]
        public int RoadGapAside;
        [Tooltip("How many of the road's last cells on the map are kept clear of the trees past it too.")]
        [Min(0)]
        public int RoadGapOnMap;

        [Header("Village")]
        [Tooltip("How the hub's walkers walk: their seed, speed, idle times and the walk spots' link distance.")]
        public VillageConfig Village = null!;

        [Header("Health bars")]
        [Tooltip("The bar's frame with its dark inside, pivot at its left middle, drawn in its own colors.")]
        public Sprite HealthBarFrame = null!;
        [Tooltip("The full bar's fill, pivot at its left middle, drawn in its own colors in the middle of the frame, as far inside it as the two sprites' sizes differ; it shrinks to its left edge with the health.")]
        public Sprite HealthBarFill = null!;
        [Tooltip("Width and height of the bar with its frame, in screen tiles; the frame's own size (its art px / 64) keeps its pixels whole.")]
        public Vector2 HealthBarSize;
        [Tooltip("Gap between the top of the body and the bar, in screen tiles.")]
        public float HealthBarOffset;
        [Tooltip("Gap under the sign of an effect (EffectAsset.Mark) over a unit's head, in screen tiles: from the top of the health bar while it is shown, else from the top of the body.")]
        [Min(0f)]
        public float MarkOffset;
        [Tooltip("Order of those signs within the overlay layer: over the health bars, which are at order 0, and below LootLabelOrder.")]
        public int MarkOrder;
        [Tooltip("The mark over a passage a group can go through; its pivot is the tip, which stands on the passage's place.")]
        public Sprite PassageMarkSprite = null!;
        [Tooltip("Order of that mark within the overlay layer: over the units and walls, below the hit effects (HitEffectOrder) and the health bars, so it hides no bar of somebody in front of the door.")]
        public int PassageMarkOrder;
        [Tooltip("Sorting layer of health bars, above the units.")]
        public string OverlayLayer = null!;

        [Header("Loot")]
        [Tooltip("Drawn for a ground item without an icon of its own, pivot at its center.")]
        public Sprite LootSprite = null!;
        [Tooltip("Width of a ground item's icon on screen, in screen tiles, whatever its sprite's own size.")]
        public float LootSize;
        [Tooltip("Sorting layer of ground items, above the floor and below the units.")]
        public string GroundLayer = null!;
        [Tooltip("Draws what the tall grass, though it is drawn later and over it, never covers: a ground item's icon and a path's goal ring (GroundMark.shader).")]
        public Material MarkMaterial = null!;
        [Tooltip("The same for what is a mesh in its vertices' colors: a path line, the lines of an aimed skill's shape. Not MarkMaterial: a mesh has no texture, and drawn right after a sprite of the same material it gets that sprite's.")]
        public Material MarkLineMaterial = null!;
        [Tooltip("Order of ground items within their layer; above the order of every map's Ground tilemap and of its blend tilemaps in play (one order above the Ground's per blending tile on the map), so no floor tile or blend covers an item.")]
        public int LootOrder;
        [Tooltip("The most names of ground items shown at once: those nearest to the middle of the screen.")]
        [Min(0)]
        public int LootLabelMax;
        [Tooltip("Height of a name's letters (one em of FieldFont), in screen tiles; drawn at the nearest size where a font pixel is whole screen pixels.")]
        public float LootLabelSize;
        [Tooltip("How far above its item's middle a name's plate stands, in screen tiles; a plate that would cover another or an item's icon stands above it.")]
        public float LootLabelOffset;
        [Tooltip("Margin of the plate around the name, left and right (x), top and bottom (y), in font pixels.")]
        public Vector2Int LootLabelPadding;
        [Tooltip("The least gap between two plates, and between a plate and an item's icon, in font pixels; at least one, since a plate is settled on the screen's pixels and an icon is not.")]
        [Min(1)]
        public int LootLabelSpacing;
        [Tooltip("The plate behind a name; dark, so every rarity's color reads on it.")]
        public Color LootLabelPlateColor;
        [Tooltip("Order of the plates within the overlay layer, their names one above: over the effects' signs (MarkOrder) and below RaiseNameOrder.")]
        public int LootLabelOrder;

        [Header("Paths")]
        [Tooltip("Length of one dash of the path line (world units: art px / 64), counted from the goal backwards.")]
        [Min(0f)]
        public float PathDashLength;
        [Tooltip("Gap between two dashes of the path line (world units: art px / 64).")]
        [Min(0f)]
        public float PathGapLength;
        [Tooltip("Thickness of a dash (world units), measured across the screen axis nearer its normal: vertically for a flat dash, horizontally for a steep one, as a pixel-art line is.")]
        [Min(0f)]
        public float PathThickness;
        [Tooltip("How far below its dash the dash's shadow is drawn (world units).")]
        [Min(0f)]
        public float PathShadowOffset;
        [Tooltip("The line stops this far along the path from the drawn feet (world units), so the feet stay clear.")]
        [Min(0f)]
        public float PathFeetClear;
        [Tooltip("With the goal ring shown, the line stops this far outside the ring's edge (world units).")]
        [Min(0f)]
        public float PathGoalClear;
        [Tooltip("Order of the path lines and goal rings on the ground layer: above every map's Ground and blend orders, EdgeShadeOrder and EdgeWallsOrder, below AimOrder.")]
        public int PathOrder;
        [Tooltip("The line and ring of a shown character's path.")]
        public Color PathColor;
        [Tooltip("The selected character's line and ring when every character's path is shown (All).")]
        public Color PathSelectedColor;
        [Tooltip("The dashes' shadow.")]
        public Color PathShadowColor;
        [Tooltip("The goal ring, white (tinted by PathColor or PathSelectedColor), pivot on the ring's center, its shadow row under it; its pixels per unit are the art grid the dashes snap to.")]
        public Sprite PathGoalSprite = null!;

        [Header("Aiming")]
        [Tooltip("The ground the aimed skill would hit, inside its edge.")]
        public Color AimFillColor;
        [Tooltip("Draws that ground: an unlit sprite material in the vertices' colors. Not MarkMaterial: it would leave a hole of the area's shape in tall grass.")]
        public Material AimFillMaterial = null!;
        [Tooltip("The edge of the ground the aimed skill would hit.")]
        public Color AimEdgeColor;
        [Tooltip("The edge and, with AimFillColor's transparency, the inside while a wall stands between the user and the aimed place, within the range of a skill that needs a clear line.")]
        public Color AimBlockedColor;
        [Tooltip("The thin ring as far as the aimed skill reaches.")]
        public Color AimRangeColor;
        [Tooltip("Width of the edge, inward, in ground tiles; on the screen it is thinnest where it runs flat, about a third: at least a pixel at MaxZoom on a 1080p screen.")]
        [Min(0f)]
        public float AimEdgeWidth;
        [Tooltip("Width of the range's ring, inward, in ground tiles; at least a pixel at MaxZoom on a 1080p screen, as AimEdgeWidth.")]
        [Min(0f)]
        public float AimRangeWidth;
        [Tooltip("How long left clicks do nothing once an aiming ended by a click or by itself, in seconds of real time, so that the second click of a double click, or one on its way, selects nobody. It holds for clicks on the world, and after an aiming at an ally or a dead member also for those on the members' entries of the group panel.")]
        [Min(0f)]
        public float AimClickGuard;
        [Tooltip("The points of a circle, and of a cone with its tip: more are rounder.")]
        [Min(8)]
        public int AimSegments = 8;
        [Tooltip("Order on the ground layer of the aimed skill's shape, of the part of a landed area that lies on the ground (AreaClip.Ground: a scorch, the taunt's wave) and of the trails of charges and knockbacks: above PathOrder, below LootOrder, so loot, shadows and units are drawn whole over them. The shape's lines are drawn with MarkLineMaterial, a landed area with GroundAreaMaterial, so tall grass covers neither those lines nor the area's edge.")]
        public int AimOrder;
        [Tooltip("Draws the part of a landed area that lies on the ground. Tall grass, though it is drawn later and over it, never covers what is at least as opaque as the material's Cut: the area's edge. The fainter rest lies under the grass (GroundArea.shader).")]
        public Material GroundAreaMaterial = null!;
        [Tooltip("The outline around whom a click would use the skill on that is aimed at a unit, while the cursor is on it: the body and gear of the enemy, the ally or the dead member (drawn with FlashShader; its alpha isn't used).")]
        public Color TargetOutlineColor;
        [Tooltip("Width of that outline, in the map's art pixels (ArtPixelsPerUnit), whatever the unit's sheet has; rounded up to whole screen pixels, so it is never thinner than one.")]
        [Min(0.01f)]
        public float TargetOutlineWidth = 1f;
        [Tooltip("How far above the outlined body's lying figure the plate with its name stands, in screen tiles; the name is drawn as the loot's names (LootLabelSize, LootLabelPadding, LootLabelPlateColor).")]
        public float RaiseNameOffset;
        [Tooltip("Order of that plate within the overlay layer, its name one above: over the loot's names (LootLabelOrder and the one after it) and below NumberOrder.")]
        public int RaiseNameOrder;

        [Header("Texts on the field")]
        [Tooltip("The font of every text on the field, the damage and heal numbers, the loot's names and that of the body a click would raise: the interface's pixel font (UiConfig.Font), without fallbacks; drawn on the overlay layer.")]
        [FormerlySerializedAs("NumberFont")]
        public TMP_FontAsset FieldFont = null!;

        [Header("Remarks of the NPCs")]
        [Tooltip("How near (tiles, from middle to middle) a living character of the watched group comes to an NPC to hear its remark.")]
        [Min(0f)]
        public float RemarkDistance;
        [Tooltip("The chance that the NPC speaks when somebody comes near; one with AlwaysRemarks does without it.")]
        [Range(0f, 1f)]
        public float RemarkChance;
        [Tooltip("How long a remark is shown, in real seconds.")]
        [Min(0f)]
        public float RemarkSeconds;
        [Tooltip("How long the same NPC is silent from the start of its remark, in real seconds.")]
        [Min(0f)]
        public float RemarkSilenceSeconds;
        [Tooltip("Gap between the top of the NPC's figure and the text, in screen tiles.")]
        [Min(0f)]
        public float RemarkOffset;
        [Tooltip("Height of the letters (one em of FieldFont), in screen tiles; drawn at the nearest size where a font pixel is whole screen pixels.")]
        [Min(0f)]
        public float RemarkSize;
        [Tooltip("The text's color; its outline is the numbers' (NumberOutlineColor, NumberOutlineWidth).")]
        public Color RemarkColor;
        [Tooltip("How far the text keeps from the screen's edge while its NPC is on the screen, in font pixels.")]
        [Min(0)]
        public int RemarkMargin;
        [Tooltip("The widest line, in font pixels: a wider remark is broken between two words into two lines of about the same width.")]
        [Min(1)]
        public int RemarkWidth;
        [Tooltip("Order of the text within the overlay layer: over the numbers (NumberOrder).")]
        public int RemarkOrder;

        [Header("Damage and heal numbers")]
        [Tooltip("Order of the numbers within the overlay layer: above the name of the body a click would raise (RaiseNameOrder and the one after it), which is above the loot's names and the health bars.")]
        public int NumberOrder;
        [Tooltip("Draws the numbers' glyphs with their outline (PixelTextOutline.shader).")]
        public Shader NumberShader = null!;
        [Tooltip("The line around every number; it fades with the number.")]
        public Color NumberOutlineColor;
        [Tooltip("Width of that line in font pixels, drawn as the nearest whole screen pixels, at least one. Below half, the lines of two neighboring digits don't overlap, except far zoomed out, where a font pixel is one screen pixel.")]
        [Range(0f, 1f)]
        public float NumberOutlineWidth;
        [Tooltip("Damage to an enemy.")]
        public Color EnemyHitColor;
        [Tooltip("A crit on an enemy.")]
        public Color EnemyCritColor;
        [Tooltip("Damage to a character, crit or not.")]
        public Color CharacterHitColor;
        [Tooltip("Health restored, to anyone, and health regenerated.")]
        public Color HealColor;
        [Tooltip("Mana restored and mana regenerated.")]
        public Color ManaColor;
        [Tooltip("The word and the number of a blocked hit, on anyone, crit or not, and the word of a parried one.")]
        public Color BlockColor;
        [Tooltip("Height of a number's letters (one em), in screen tiles; drawn at the nearest size where a font pixel is whole screen pixels.")]
        public float NumberSize;
        [Tooltip("Added to the width of a space in a number's text, which only a blocked hit's has, after its word; in hundredths of an em. -30 is three of the font's ten pixels, of the six that a space leaves empty: whole font pixels keep the number crisp. Read when a number's object is made.")]
        public float NumberWordSpacing;
        [Tooltip("How high above its unit's drawn feet a number starts, in screen tiles: above the body, so it doesn't cover it.")]
        public float NumberStartHeight;
        [Tooltip("The same for a mana number: a height of its own, a number's size or more away from the other, so health and mana that come back in one tick are both read.")]
        public float ManaNumberStartHeight;
        [Tooltip("The same for a blocked hit's word and number, crit or not, and for a parried one's word: above the health bar of whoever can hold a shield, and a number's size or more above a plain number. It may cover a mana number of the same moment.")]
        public float BlockNumberStartHeight;
        [Tooltip("A crit's number is this many times bigger, on either side, to the nearest whole screen pixels per font pixel.")]
        public float CritNumberScale;
        [Tooltip("How far a number rises over its life, in screen tiles.")]
        public float NumberRise;
        [Tooltip("How long a number stays (seconds of scaled time); it fades out after NumberHoldShare of that time.")]
        public float NumberSeconds;
        [Tooltip("Share of NumberSeconds a number stays at its color's full alpha before it fades, evenly, to nothing at the end; 0 fades from the start, 1 never fades.")]
        [Range(0f, 1f)]
        public float NumberHoldShare;
        [Tooltip("Numbers made at the game's start and kept hidden until the first hits; more at once are made as they appear.")]
        [Min(0)]
        public int HitNumberPrewarm;

        [Header("Hit reactions")]
        [Tooltip("Draws a flashing unit's layers (SpriteFlash.shader): as the default sprite material, mixed toward the flash's color.")]
        public Shader FlashShader = null!;
        [Tooltip("How much of the flash's color each step of a hit enemy's flash shows, first to last (1 is that color alone); then it is drawn as before.")]
        public float[] EnemyFlashSteps = { 0.9f, 0.6f, 0.2f };
        [Tooltip("The same for a character that is hit: softer, so its face and armor stay readable while many hit it.")]
        public float[] CharacterFlashSteps = { 0.5f, 0.33f, 0.11f };
        [Tooltip("The same for whoever is healed.")]
        public float[] HealFlashSteps = { 0.5f, 0.33f, 0.11f };
        [Tooltip("How long each step of a flash lasts (seconds of scaled time).")]
        [Min(0f)]
        public float FlashStepSeconds;
        [Tooltip("The flash of an enemy that is hit.")]
        public Color EnemyFlashColor;
        [Tooltip("The flash of a character that is hit.")]
        public Color CharacterFlashColor;
        [Tooltip("The flash of a unit that is healed (not of one that regenerates).")]
        public Color HealFlashColor;
        [Tooltip("How long an enemy that is hit takes to slide away from its attacker and back (seconds of scaled time).")]
        [Min(0f)]
        public float RecoilSeconds;
        [Tooltip("How far it slides, in screen tiles; settled on whole pixels of its sheet.")]
        public float RecoilDistance;
        [Tooltip("A crit slides it this many times farther; hits in a row never slide it beyond that.")]
        [Min(1f)]
        public float CritRecoilScale;

        [Header("Hit effects")]
        [Tooltip("The trails, stars, a block's and a parry's sparks, blood, dust and the lights of a heal, of mana and of a rise, and what a charge and a knockback leave on the ground.")]
        public HitEffectClips HitEffects = new HitEffectClips();
        [Tooltip("Order of blood, dust and a damage over time's clip within the overlay layer, trails, a blow's or a shot's own hit (SkillAsset.HitClip) and the light of a rise one above, the stars and a block's or a parry's sparks two above: all below the health bars, which are at order 0, and so below the loot's plates and names (LootLabelOrder and the one after it) and the numbers (NumberOrder).")]
        public int HitEffectOrder;
        [Tooltip("Where a spell grows in front of the one who casts it (SkillAsset.CastClip): from its feet, in the view's units, facing right; mirrored with it.")]
        public Vector2 CastOffset;
        [Tooltip("Where on the one who is hit the star and the blood are: this share of the height its look is measured by (BodyLook.Frame), from its feet.")]
        [Range(0f, 1f)]
        public float HitHeightShare;
        [Tooltip("New blood, dust, damage over time's clips and the trails of charges and knockbacks are drawn only while fewer effects than this play in the watched location (on the screen or not), so in a crush they go missing first.")]
        [Min(0)]
        public int HitDebrisMax;
        [Tooltip("The most effects at once in the watched location, on the screen or not, an area's, a struck ground's or a light's parts counted as one; a new one past it is not drawn. Of one tick's, areas, struck ground (SkillAsset.StruckClip) and the lights of heals, mana, landed effects and rises take the places left first, then trails, then stars and a block's or a parry's sparks.")]
        [Min(0)]
        public int HitEffectMax;
        [Tooltip("Sprites made at the game's start and kept hidden until the first hits: more than HitEffectMax, since an area or a light on a unit takes one for each of its parts.")]
        [Min(0)]
        public int HitEffectPrewarm;
        [Tooltip("How NumberShader and FlashShader are drawn in the built game (vertex layout, render target, blending), recorded in it on Direct3D 12: the graphics card's programs for them are made from it at the game's start, not at the first hit.")]
        public GraphicsStateCollection HitPipelines = null!;

        [Header("Groups")]
        [Tooltip("How long a group still shows as in combat after the last tick a living enemy targeted one of its living members (seconds of simulation time), so the icon doesn't flicker between swings.")]
        [Min(0f)]
        public float InCombatSeconds;
        [Tooltip("How long a member still shows as attacked after the last blow or shot that hit it, a parried one too (seconds of simulation time). Longer than the slowest basic attack of an enemy takes to come again, or the mark goes and comes between two of its hits.")]
        [Min(0f)]
        public float AttackedSeconds;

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
        [Tooltip("How long the view shakes after a crit of one of the player's characters, with that setting on (seconds of real time).")]
        [Min(0f)]
        public float ShakeSeconds;
        [Tooltip("The farthest the shake moves the view, at its start, in art pixels (ArtPixelsPerUnit); it dies away from there and is drawn in whole screen pixels, rounded down.")]
        [Min(0f)]
        public float ShakePixels;
        [Tooltip("How many times the shake goes round (right, up, left, down) in that time.")]
        [Min(0f)]
        public float ShakeTurns;

        [Header("Going to another place")]
        [Tooltip("The fade between the village and a location, either way, and into the first place after the game's start. Both times 0: no fade.")]
        public FadeTimes VillageFade;
        [Tooltip("The fade between two locations (a group watched elsewhere). Both times 0: no fade.")]
        public FadeTimes LocationFade;
        [Tooltip("The most one frame moves a fade (seconds): a longer frame, as the one a new map is built in, moves it by this much, so the fade is seen. While all frames are longer, a fade takes longer.")]
        [Min(0.001f)]
        public float MaxFadeStep = 0.034f;

        [Header("Window")]
        [Tooltip("Size of the built game's window in Windowed mode (screen pixels), clamped to the display; the player can resize it by its edges.")]
        public int2 WindowedSize;

        /// <summary>The field art's pixel grid, in pixels per unit: the goal ring's, drawn on it.</summary>
        public float ArtPixelsPerUnit => PathGoalSprite.pixelsPerUnit;

        private void OnValidate()
        {
            // Here, so the period the gusts wrap at and the size the shader divides by are the same value. A size typed over in play
            // passes through 0, and the gusts' way would stay no number for good.
            GustSize = Vector2.Max(GustSize, new Vector2(MinGustSize, MinGustSize));
            GrassPatchSize = Vector2.Max(GrassPatchSize, Vector2.one);
            WaterEdge.PatchSize = Vector2.Max(WaterEdge.PatchSize, Vector2.one);
            // A ring that lasts longer than its round would vanish when the next one begins.
            WaterRings.Rounds = Mathf.Max(WaterRings.Rounds, 1);
            WaterRings.Seconds = Mathf.Min(WaterRings.Seconds, (float)(Wind.ClockSeconds / WaterRings.Rounds));
        }
    }
}
