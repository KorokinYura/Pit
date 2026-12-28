using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Roster;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The drawn objects of one unit, the two tick positions it is drawn between, what it shows (look, facing, clip) and
    /// the values last written to its objects (a pooled view keeps them, so a write that would change nothing is
    /// skipped), the flash and recoil it plays and the outline it wears. Plain data: <see cref="UnitViews"/> moves and animates it,
    /// <c>HitReactions</c> starts and plays its flash and recoil, <see cref="UnitOutline"/> outlines it,
    /// <see cref="UnitViewFactory"/> builds and styles it and ends all three.
    /// </summary>
    public sealed class UnitView : IView
    {
        /// <param name="renderers">One per <see cref="UnitLayer"/>, by its value; the body first.</param>
        public UnitView(GameObject root, Transform layers, SpriteRenderer[] renderers, SpriteRenderer shadow, Transform healthBar, Transform healthFill)
        {
            Root = root;
            Layers = layers;
            Renderers = renderers;
            Body = renderers[(int)UnitLayer.Body];
            Shadow = shadow;
            HealthBar = healthBar;
            HealthFill = healthFill;
            LayerClips = new GearClips?[renderers.Length];
            LayerTints = new Color[renderers.Length];
            OwnMaterial = Body.sharedMaterial;
            Material = OwnMaterial;
        }

        /// <summary>Stands at the unit's feet in the view root's space; everything else is its child.</summary>
        public GameObject Root { get; }

        /// <summary>
        /// The body's sprite layers, under a still parent at the feet that sorts them as one (a sorting group), so moving
        /// them (<see cref="Offset"/>) never changes what the unit is drawn in front of; its x scale is -1 for a mirrored
        /// facing.
        /// </summary>
        public Transform Layers { get; }

        /// <summary>The renderer of each layer, by <see cref="UnitLayer"/> value, all under <see cref="Layers"/>.</summary>
        public SpriteRenderer[] Renderers { get; }

        public SpriteRenderer Body { get; }

        /// <summary>
        /// The clips each gear layer plays (by <see cref="UnitLayer"/> value), as last applied; null for a hidden layer and
        /// for the body (it plays <see cref="Look"/>).
        /// </summary>
        public GearClips?[] LayerClips { get; }

        /// <summary>Each gear layer's tint as last applied (by <see cref="UnitLayer"/> value).</summary>
        public Color[] LayerTints { get; }

        /// <summary>
        /// The shadow at the feet, on the ground layer and outside <see cref="Layers"/>, so it never mirrors; disabled while
        /// the view lies (a corpse, a body) or wades (<see cref="Wade"/>).
        /// </summary>
        public SpriteRenderer Shadow { get; }

        /// <summary>Frame and fill of the health bar, sized and placed above the body; active while <see cref="IsHealthBarShown"/>.</summary>
        public Transform HealthBar { get; }

        /// <summary>Its x scale is the health fraction.</summary>
        public Transform HealthFill { get; }

        /// <summary>Whether it lies (a corpse, a body), as last written.</summary>
        public bool IsLying { get; set; }

        /// <summary>The water around its feet, made when the view first comes into the shallows, null until then; shown while it wades.</summary>
        public UnitWade? Wade { get; set; }

        /// <summary>
        /// The sign over the head, outside <see cref="Layers"/>, so it never mirrors; made when the view first shows one, null
        /// until then.
        /// </summary>
        public SpriteRenderer? MarkRenderer { get; set; }

        /// <summary>The sign it shows, as last written; null for none.</summary>
        public Sprite? Mark { get; set; }

        /// <summary>The clip the sign plays, whose frame <see cref="Mark"/> is; null for a still sign or none.</summary>
        public SpriteClip? MarkClip { get; set; }

        /// <summary>Local position at the tick before <see cref="Tick"/>.</summary>
        public float2 Previous { get; set; }

        /// <summary>Local position at <see cref="Tick"/>.</summary>
        public float2 Current { get; set; }

        /// <summary>How many ticks lie between the two, at least 1: more when a frame ran several.</summary>
        public uint StepTicks { get; set; } = 1;

        /// <summary>The tick <see cref="Current"/> was read at.</summary>
        public uint Tick { get; set; }

        /// <summary>The look it is styled for (a complete one); null until it is first styled.</summary>
        public BodyLook? Look { get; set; }

        /// <summary>The body's color as last styled (its look's tint, times a character's skin tone); a corpse fades from it.</summary>
        public Color BodyTint { get; set; }

        /// <summary>What the body's and every layer's colors are multiplied by, for an effect the unit holds; white for none.</summary>
        public Color HolderTint { get; set; } = Color.white;

        /// <summary>
        /// The trail its swing leaves, as last styled: a character's main hand's, else its off hand's; an enemy's own.
        /// </summary>
        public SwingTrail Trail { get; set; }

        /// <summary>The appearance its layers were last applied with; null for a unit without one.</summary>
        public Appearance? Appearance { get; set; }

        /// <summary>The direction it faces; the layers' mirroring is written with it.</summary>
        public Facing Facing { get; set; }

        /// <summary>The clip it plays.</summary>
        public UnitClip Clip { get; set; }

        /// <summary>The motion of its swing's clip: Strike when the whole figure lacks the one asked for. Valid only while <see cref="Clip"/> is Swing.</summary>
        public SwingMotion Motion { get; set; }

        /// <summary>Where in a looping clip the view runs relative to others (0..1 of a loop), so units don't animate in step.</summary>
        public float Phase { get; set; }

        /// <summary>When <see cref="Clip"/> started, in the presentation's (scaled) seconds.</summary>
        public float ClipStart { get; set; }

        /// <summary>How many times its own rate <see cref="Clip"/> plays at: 1, but for the walk of a charge.</summary>
        public float ClipSpeed { get; set; } = 1f;

        /// <summary>
        /// The moment, in the presentation's (scaled) seconds, a stunned or pushed unit's clip stands at until it is free: when that
        /// came, or <see cref="ClipStart"/> for one whose swing it broke; null while the clip plays.
        /// </summary>
        public float? FrozenAt { get; set; }

        /// <summary>Whether a knockback carried the unit as of <see cref="Tick"/>, and so moves it in the next one.</summary>
        public bool IsPushed { get; set; }

        /// <summary>When a body that gets up stands, in the presentation's (scaled) seconds; null while it only lies or falls.</summary>
        public float? StandsAt { get; set; }

        /// <summary>The start tick of the swing whose clip it played last; null when none since it was taken, or when it was cancelled.</summary>
        public uint? SwingStart { get; set; }

        /// <summary>The tick that swing lands in: a swing that is gone on a tick before this one was cancelled.</summary>
        public uint SwingImpact { get; set; }

        /// <summary>Seconds from that swing's start to its impact, when the clip shows its hit frame.</summary>
        public float SecondsToImpact { get; set; }

        /// <summary>
        /// The spell that grows in front of it, under <see cref="Layers"/>, so it mirrors and recoils with them; made when the view
        /// first casts one, null until then.
        /// </summary>
        public SpriteRenderer? CastRenderer { get; set; }

        /// <summary>The frame of that spell it shows, as last written; null for none.</summary>
        public Sprite? CastSprite { get; set; }

        /// <summary>The frames that spell plays by the share of the cast that has passed; null while none grows.</summary>
        public Sprite[]? CastClip { get; set; }

        /// <summary>When that cast started, in the presentation's (scaled) seconds.</summary>
        public float CastStart { get; set; }

        /// <summary>Seconds from that cast's start until the spell leaves.</summary>
        public float CastSeconds { get; set; }

        /// <summary>The shots an effect has wait over its head, as the content draws them; null for none.</summary>
        public WaitingShot[]? WaitingShots { get; set; }

        /// <summary>
        /// What draws them, by their place, beside <see cref="Layers"/> in their sorting group, so they never mirror; made when the
        /// view first has some. Longer than <see cref="WaitingShots"/> after an effect with more.
        /// </summary>
        public List<OverheadShot> OverheadShots { get; } = new List<OverheadShot>();

        /// <summary>
        /// Until when it stands ready, in the presentation's (scaled) seconds: <see cref="PresentationConfig.ReadySeconds"/> after the
        /// impact of that swing, or after its cancel; 0 when it played none since it was taken.
        /// </summary>
        public float ReadyUntil { get; set; }

        /// <summary>Which hit of its use that swing lands, from 0: which of the clip's blows it draws.</summary>
        public int HitIndex { get; set; }

        /// <summary>The body's clip of <see cref="Motion"/> while <see cref="Clip"/> is a swing's, as found when its first frame was written.</summary>
        public SwingClip? SwingClip { get; set; }

        /// <summary>
        /// The frame of <see cref="Clip"/> last written to the body and its shown gear layers; -1 when the next frame must be
        /// written.
        /// </summary>
        public int Frame { get; set; } = -1;

        /// <summary>The root's local position as last written.</summary>
        public Vector3 Position { get; set; }

        /// <summary>Whether the health bar's object is active, as last written.</summary>
        public bool IsHealthBarShown { get; set; }

        /// <summary>The health fill's x scale as last written.</summary>
        public float HealthFraction { get; set; }

        /// <summary>The material its layers were built with, which draws them while it doesn't flash.</summary>
        public Material OwnMaterial { get; }

        /// <summary>The material every layer has, a hidden one too, as last written.</summary>
        public Material Material { get; set; }

        /// <summary>Where <see cref="Layers"/> stands from the feet, in the view's space, as last written.</summary>
        public Vector2 Offset { get; set; }

        /// <summary>The flash it shows; null for none.</summary>
        public FlashKind? Flash { get; set; }

        /// <summary>When <see cref="Flash"/> started, in the presentation's (scaled) seconds.</summary>
        public float FlashStart { get; set; }

        /// <summary>The outline it wears, which writes this itself; null for none.</summary>
        public UnitOutline? Outline { get; set; }

        /// <summary>Whether it plays a recoil; its points below are from its feet, in the view's space.</summary>
        public bool IsRecoiling { get; set; }

        /// <summary>When the recoil started, in the presentation's (scaled) seconds.</summary>
        public float RecoilStart { get; set; }

        /// <summary>Where the recoil started: where the one before had it, else at its feet. Valid only while <see cref="IsRecoiling"/>.</summary>
        public Vector2 RecoilFrom { get; set; }

        /// <summary>Where the recoil turns back to its feet. Valid only while <see cref="IsRecoiling"/>.</summary>
        public Vector2 RecoilPeak { get; set; }

        /// <summary>Where the recoil has it now, before <see cref="Offset"/> settles it on whole pixels; zero without one.</summary>
        public Vector2 RecoilPlace { get; set; }

        /// <summary>
        /// Whether <c>HitReactions</c> has it on its list; its own mark, which giving the view back leaves alone, so a view
        /// taken again and hit before the next sync is not listed twice.
        /// </summary>
        public bool IsReacting { get; set; }
    }
}
