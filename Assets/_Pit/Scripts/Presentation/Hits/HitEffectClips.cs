using System;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// The clips <see cref="HitEffects"/> plays, each complete and drawn for a blow to the right, and those
    /// <see cref="Units.MoveTrails"/> leaves on the ground. A damage over time's own clip is on its effect
    /// (<see cref="EffectAsset.TickClip"/>).
    /// </summary>
    [Serializable]
    public sealed class HitEffectClips
    {
        [Tooltip("The trail of a one-handed blade (SwingTrail Blade), pivot at the attacker's feet.")]
        public SpriteClip Trail = new SpriteClip();
        [Tooltip("The same when a hit of the swing is a crit.")]
        public SpriteClip TrailCrit = new SpriteClip();
        [Tooltip("The trail of a two-handed weapon (SwingTrail Wide), pivot at the attacker's feet.")]
        public SpriteClip TrailWide = new SpriteClip();
        [Tooltip("The same when a hit of the swing is a crit.")]
        public SpriteClip TrailWideCrit = new SpriteClip();
        [Tooltip("The star where a hit lands, pivot at that point.")]
        public SpriteClip Impact = new SpriteClip();
        [Tooltip("A crit's star.")]
        public SpriteClip ImpactCrit = new SpriteClip();
        [Tooltip("The sparks of a blocked hit, in place of the star and the blood, pivot at the point of the shield they fly from.")]
        public SpriteClip BlockSparks = new SpriteClip();
        [Tooltip("The sparks of a parried hit, all that is drawn of it on the one who is hit (the attacker's trail stays), pivot at the point between the two swords they fly from.")]
        public SpriteClip ParrySparks = new SpriteClip();
        [Tooltip("The blood of a hit, pivot at the point it lands on: one clip after another, so two hits in a row don't bleed alike.")]
        public SpriteClip[] Blood = Array.Empty<SpriteClip>();
        [Tooltip("A crit's blood.")]
        public SpriteClip BloodCrit = new SpriteClip();
        [Tooltip("The dust a hit raises, pivot at the feet of the one who is hit.")]
        public SpriteClip Dust = new SpriteClip();
        [Tooltip("The light of a heal that is neither regeneration nor healing over time, at the feet of the one who is healed: a circle on the ground under it and what climbs behind and before its body.")]
        public AreaClip Heal = new AreaClip();
        [Tooltip("The same for mana from a skill or a potion, never for regeneration.")]
        public AreaClip Mana = new AreaClip();
        [Tooltip("The light over a dead member's body as it starts to get up, pivot at the place the body lies at; about as long as SimConfig.RiseTicks.")]
        public SpriteClip Rise = new SpriteClip();
        [Tooltip("The streaks of light behind each step of a charge, pivot at the feet where the step ends. One for each drawn way on the screen, as a cone's clips (SkillAsset.ConeClips): straight up, then every 22.5 degrees clockwise to straight down; the ways to the left are mirrored. A sheet is drawn for a step of one tile, a ChargeSpeed of the simulation's TicksPerSecond: at a lower speed neighbouring streaks overlap, at a higher one they leave gaps.")]
        public SpriteClip[] ChargeStreaks = Array.Empty<SpriteClip>();
        [Tooltip("The dust at each step of a unit that is knocked back, pivot at its feet.")]
        public SpriteClip PushDust = new SpriteClip();
    }
}
