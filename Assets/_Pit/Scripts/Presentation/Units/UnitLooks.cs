using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The look a unit is drawn with: a character's appearance body (its class's look without an appearance) tinted with
    /// its skin tone, or an enemy's look, from the content assets, with
    /// <see cref="PresentationConfig.FallbackLook"/> for content without an asset and in place of each incomplete clip
    /// (an attack clip whose hit frame is outside it takes the fallback's hit frame too). Each look is checked once and
    /// remembered; a substitution is logged once per look. Each look's pick bounds are read once too.
    /// </summary>
    public sealed class UnitLooks
    {
        private readonly ContentAssetIndex _assets;
        private readonly Dictionary<ContentId, BodyLook> _classes = new Dictionary<ContentId, BodyLook>();
        private readonly Dictionary<ContentId, BodyLook> _enemies = new Dictionary<ContentId, BodyLook>();
        private readonly Dictionary<ContentId, Color> _skins = new Dictionary<ContentId, Color>();
        // The appearance's bodies, checked on first use.
        private BodyLook? _male;
        private BodyLook? _female;
        // By reference: a look is a content asset's object or the fallback, never rebuilt while the presentation runs.
        private readonly Dictionary<BodyLook, Rect> _pickBounds = new Dictionary<BodyLook, Rect>();

        public UnitLooks(ContentAssetIndex assets, PresentationConfig config)
        {
            _assets = assets;
            Fallback = config.FallbackLook;
            CheckFallback();
        }

        /// <summary>The look of a unit that is neither a character nor an enemy: the config's, without a broken shooting or casting clip.</summary>
        public BodyLook Fallback { get; private set; }

        public BodyLook ForClass(ContentId id)
        {
            if (!_classes.TryGetValue(id, out var look))
            {
                look = _assets.TryGetClass(id, out var asset) ? Complete(asset.Look, $"Class '{asset.name}'") : Missing("class", id);
                _classes.Add(id, look);
            }

            return look;
        }

        /// <summary>
        /// A character's look: its appearance's body (<see cref="AppearanceAsset.MaleBody"/> or
        /// <see cref="AppearanceAsset.FemaleBody"/>, completed from the fallback as a class look is), or its class look
        /// when it has none. <see cref="UnitStyler"/> passes none for content without an appearance asset.
        /// </summary>
        public BodyLook ForCharacter(ContentId classId, Appearance? appearance)
        {
            if (appearance == null)
            {
                return ForClass(classId);
            }

            var asset = _assets.Appearance!;

            // Only a known body (AppearanceOptions.IsKnownBody) reaches here; anything but female draws the default, male.
            return appearance.Value.Body == BodyType.Female
                ? _female ??= Complete(asset.FemaleBody, $"Appearance '{asset.name}' {nameof(AppearanceAsset.FemaleBody)}")
                : _male ??= Complete(asset.MaleBody, $"Appearance '{asset.name}' {nameof(AppearanceAsset.MaleBody)}");
        }

        /// <summary>
        /// The body layer's color: the look's tint, times the character's skin tone color when it is drawn with an
        /// appearance (an unknown skin tone leaves the tint alone, logged once per id).
        /// </summary>
        public Color TintOf(BodyLook look, Appearance? appearance)
        {
            if (appearance == null)
            {
                return look.Tint;
            }

            return look.Tint * SkinOf(appearance.Value.Skin);
        }

        public BodyLook ForEnemy(ContentId id)
        {
            if (!_enemies.TryGetValue(id, out var look))
            {
                look = _assets.TryGetEnemy(id, out var asset) ? Complete(asset.Look, $"Enemy '{asset.name}'") : Missing("enemy", id);
                _enemies.Add(id, look);
            }

            return look;
        }

        /// <summary>
        /// Where a click hits a body drawn with the look, relative to its feet and unscaled: the bounds of the look's first
        /// idle frame, the whole art frame with its empty margins. One area for every frame and facing, so a click never
        /// misses on a frame change; read once per look. Its top is the body's height for the hit effects too (<see cref="PresentationConfig.HitHeightShare"/>).
        /// </summary>
        public Rect PickBoundsOf(in BodyLook look)
        {
            if (!_pickBounds.TryGetValue(look, out var bounds))
            {
                var sprite = look.Idle.Frames[0].bounds;
                bounds = new Rect(sprite.min.x, sprite.min.y, sprite.size.x, sprite.size.y);
                _pickBounds.Add(look, bounds);
            }

            return bounds;
        }

        /// <summary>The fallback stands in for broken looks, so it must be complete itself: an error names what it lacks.</summary>
        private void CheckFallback()
        {
            var fallback = Fallback;
            var incomplete = new List<string>();
            if (fallback == null)
            {
                Debug.LogError("PresentationConfig.FallbackLook is not set; units without a complete look can't be drawn.");
                return;
            }

            AddIfIncomplete(incomplete, "Idle", fallback.Idle);
            AddIfIncomplete(incomplete, "Walk", fallback.Walk);
            if (fallback.Attack == null || !fallback.IsAttackComplete)
            {
                incomplete.Add("Attack");
            }

            AddIfIncomplete(incomplete, "Die", fallback.Die);
            if (incomplete.Count > 0)
            {
                Debug.LogError($"PresentationConfig.FallbackLook has incomplete clips ({string.Join(", ", incomplete)}): no frames, a missing frame, or the hit frame outside the attack clip. Units drawn with them will fail.");
            }

            // Its own stand-in, so nothing is replaced: this only leaves out a broken shooting or casting clip.
            Fallback = Complete(fallback, "PresentationConfig.FallbackLook");
        }

        private void AddIfIncomplete(List<string> incomplete, string name, SpriteClip? clip)
        {
            if (clip == null || !clip.IsComplete)
            {
                incomplete.Add(name);
            }
        }

        private Color SkinOf(ContentId id)
        {
            if (!_skins.TryGetValue(id, out var color))
            {
                color = Color.white;
                if (_assets.TryGetSkinTone(id, out var tone))
                {
                    color = tone.Color;
                }
                else
                {
                    Debug.LogWarning($"No skin tone with content id {id.Value} in the appearance asset; the body is drawn with its look's tint alone.");
                }

                _skins.Add(id, color);
            }

            return color;
        }

        private BodyLook Missing(string kind, ContentId id)
        {
            Debug.LogWarning($"No {kind} asset with content id {id.Value} in the content catalog; drawn with the fallback look.");
            return Fallback;
        }

        /// <summary>
        /// The look itself when it is complete, else a copy with the fallback's clips in place of the incomplete ones and without a
        /// broken shooting or casting clip, in whose place it strikes; an empty one of those two is no mistake.
        /// </summary>
        private BodyLook Complete(BodyLook? look, string owner)
        {
            var fallback = Fallback;
            if (look == null)
            {
                Debug.LogWarning($"{owner} has no look; drawn with the fallback look.");
                return fallback;
            }

            var attack = look.Attack != null && look.IsAttackComplete ? look.Attack : null;
            var complete = new BodyLook
            {
                Idle = Pick(look.Idle, fallback.Idle),
                Walk = Pick(look.Walk, fallback.Walk),
                Attack = attack ?? fallback.Attack,
                AttackHitFrame = attack != null ? look.AttackHitFrame : fallback.AttackHitFrame,
                Die = Pick(look.Die, fallback.Die),
                Shoot = look.IsShootComplete ? look.Shoot : new SpriteClip(),
                ShootHitFrame = look.ShootHitFrame,
                Cast = look.IsCastComplete ? look.Cast : new SpriteClip(),
                CastHitFrame = look.CastHitFrame,
                Tint = look.Tint,
                ShadowWidth = look.ShadowWidth,
                Trail = look.Trail,
            };
            var replaced = new List<string>();
            AddIfReplaced(replaced, "Idle", look.Idle, complete.Idle);
            AddIfReplaced(replaced, "Walk", look.Walk, complete.Walk);
            AddIfReplaced(replaced, "Attack", look.Attack, complete.Attack);
            AddIfReplaced(replaced, "Die", look.Die, complete.Die);
            var leftOut = new List<string>();
            AddIfLeftOut(leftOut, "Shoot", look.Shoot, look.IsShootComplete);
            AddIfLeftOut(leftOut, "Cast", look.Cast, look.IsCastComplete);
            if (leftOut.Count > 0)
            {
                Debug.LogWarning($"{owner} has broken clips ({string.Join(", ", leftOut)}): a missing frame, no frame rate, or the hit frame outside the clip; left out, it strikes instead.");
            }

            if (replaced.Count == 0)
            {
                return leftOut.Count == 0 ? look : complete;
            }

            Debug.LogWarning($"{owner} has incomplete clips ({string.Join(", ", replaced)}): no frames, a missing frame, or the hit frame outside the attack clip; drawn with the fallback look's.");
            return complete;
        }

        private SpriteClip Pick(SpriteClip? clip, SpriteClip fallback)
        {
            return clip != null && clip.IsComplete ? clip : fallback;
        }

        /// <summary>Names a shooting or casting clip that is broken, not one that is empty.</summary>
        private void AddIfLeftOut(List<string> leftOut, string name, SpriteClip? clip, bool isComplete)
        {
            if (!isComplete && (clip == null || clip.Frames.Length > 0))
            {
                leftOut.Add(name);
            }
        }

        private void AddIfReplaced(List<string> replaced, string name, SpriteClip? own, SpriteClip used)
        {
            if (!ReferenceEquals(own, used))
            {
                replaced.Add(name);
            }
        }
    }
}
