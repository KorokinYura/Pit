using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The look a unit is drawn with: a character's appearance body (its class's look without an appearance) tinted with
    /// its skin tone, or one of an enemy's looks, from the content assets, with
    /// <see cref="PresentationConfig.FallbackLook"/> for content without an asset and in place of each incomplete clip
    /// (a strike whose hit frames are wrong is one of them); a broken clip of another motion is left out. Each look is checked once
    /// and remembered; a substitution is logged once per look. Each look's pick bounds are read once too.
    /// </summary>
    public sealed class UnitLooks
    {
        private readonly ContentAssetIndex _assets;
        private readonly Dictionary<ContentId, BodyLook> _classes = new Dictionary<ContentId, BodyLook>();
        private readonly Dictionary<ContentId, BodyLook> _npcs = new Dictionary<ContentId, BodyLook>();
        // In the order of EnemyAsset.AllLooks.
        private readonly Dictionary<ContentId, BodyLook[]> _enemies = new Dictionary<ContentId, BodyLook[]>();
        private readonly Dictionary<ContentId, Color> _skins = new Dictionary<ContentId, Color>();
        // The appearance's bodies by the set asked for, checked on first use.
        private readonly Dictionary<(BodyType Body, WeaponSet Held), DrawnBody> _bodies = new Dictionary<(BodyType, WeaponSet), DrawnBody>();
        // By reference: a look is a content asset's object or the fallback, never rebuilt while the presentation runs.
        private readonly Dictionary<BodyLook, Rect> _pickBounds = new Dictionary<BodyLook, Rect>();

        public UnitLooks(ContentAssetIndex assets, PresentationConfig config)
        {
            _assets = assets;
            Fallback = config.FallbackLook;
            CheckFallback();
        }

        /// <summary>The look of a unit that is neither a character nor an enemy: the config's, without a broken motion's clip.</summary>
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
        /// <see cref="AppearanceAsset.FemaleBody"/>) with the clips of the set it holds, completed from the fallback as a class
        /// look is, or its class look, which has no sets, when it has no appearance. A body without the held set stands in
        /// <see cref="WeaponSet.OneHanded"/>, logged once. <see cref="UnitStyler"/> passes no appearance for content without an
        /// appearance asset.
        /// </summary>
        public DrawnBody ForCharacter(ContentId classId, Appearance? appearance, WeaponSet held)
        {
            if (appearance == null)
            {
                return new DrawnBody(ForClass(classId), WeaponSet.OneHanded);
            }

            // Only a known body (AppearanceOptions.IsKnownBody) reaches here; anything but female draws the default, male.
            return ForBody(appearance.Value.Body == BodyType.Female ? BodyType.Female : BodyType.Male, held);
        }

        private DrawnBody ForBody(BodyType type, WeaponSet held)
        {
            var key = (type, held);
            if (!_bodies.TryGetValue(key, out var body))
            {
                body = CheckBody(type, held);
                _bodies.Add(key, body);
            }

            return body;
        }

        private DrawnBody CheckBody(BodyType type, WeaponSet held)
        {
            var asset = _assets.Appearance!;
            bool isFemale = type == BodyType.Female;
            var look = (isFemale ? asset.FemaleBody : asset.MaleBody).Of(held);
            string owner = $"Appearance '{asset.name}' {(isFemale ? nameof(AppearanceAsset.FemaleBody) : nameof(AppearanceAsset.MaleBody))} {held}";
            if (look == null && held != WeaponSet.OneHanded)
            {
                Debug.LogWarning($"{owner} has no look; it stands as {WeaponSet.OneHanded}.");
                return ForBody(type, WeaponSet.OneHanded);
            }

            return new DrawnBody(Complete(look, owner), held);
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

        /// <summary>
        /// An enemy's look: one of <see cref="EnemyAsset.AllLooks"/>, by turns of the entity's
        /// index, so that enemies made together differ and one keeps its look however often it is asked for.
        /// </summary>
        public BodyLook ForEnemy(ContentId id, int entityIndex)
        {
            if (!_enemies.TryGetValue(id, out var looks))
            {
                looks = _assets.TryGetEnemy(id, out var asset) ? CompleteAll(asset) : new[] { Missing("enemy", id) };
                _enemies.Add(id, looks);
            }

            return looks[entityIndex % looks.Length];
        }

        /// <summary>An NPC's look, which only stands.</summary>
        public BodyLook ForNpc(ContentId id)
        {
            if (!_npcs.TryGetValue(id, out var look))
            {
                look = _assets.TryGetNpc(id, out var asset) ? Standing(asset.Look, $"NPC '{asset.name}'") : Missing("NPC", id);
                _npcs.Add(id, look);
            }

            return look;
        }

        /// <summary>A dummy's looks only stand, so they need no other clip.</summary>
        private BodyLook[] CompleteAll(EnemyAsset asset)
        {
            string owner = $"Enemy '{asset.name}'";
            if (asset.IsDummy)
            {
                return new[] { Standing(asset.Look, owner) };
            }

            return asset.AllLooks.Select((look, i) => Complete(look, i == 0 ? owner : $"{owner} {nameof(EnemyAsset.OtherLooks)} {i - 1}")).ToArray();
        }

        /// <summary>
        /// Where a click hits a body drawn with the look, relative to its feet and unscaled: <see cref="BodyLook.MeasuredFrame"/>,
        /// with its empty margins. One area for every frame and facing, so a click never misses on a frame change; read once per look. Its top is the body's height for the hit effects too (<see cref="PresentationConfig.HitHeightShare"/>).
        /// </summary>
        public Rect PickBoundsOf(in BodyLook look)
        {
            if (!_pickBounds.TryGetValue(look, out var bounds))
            {
                bounds = look.MeasuredFrame;
                _pickBounds.Add(look, bounds);
            }

            return bounds;
        }

        /// <summary>
        /// Where a styled view's figure is hit when its feet are drawn at <paramref name="feet"/>: its look's pick bounds, scaled as its
        /// layers are (mirroring doesn't change them), in the feet's space.
        /// </summary>
        public Rect PickAreaOf(UnitView view, Vector3 feet)
        {
            var bounds = PickBoundsOf(view.Look!);
            var scale = view.Layers.localScale;
            float width = Mathf.Abs(scale.x);
            float height = Mathf.Abs(scale.y);
            return new Rect(feet.x + bounds.x * width, feet.y + bounds.y * height, bounds.width * width, bounds.height * height);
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
            AddIfIncomplete(incomplete, "Die", fallback.Die);
            if (fallback.SwingOf(SwingMotion.Strike) is not { IsComplete: true })
            {
                incomplete.Add(nameof(SwingMotion.Strike));
            }

            if (incomplete.Count > 0)
            {
                Debug.LogError($"PresentationConfig.FallbackLook has incomplete clips ({string.Join(", ", incomplete)}): no frames, a missing frame, or hit frames that don't rise inside the strike. Units drawn with them will fail.");
            }

            // Its own stand-in, so nothing is replaced: this only leaves out broken motions.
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
        /// The look of a body that stands for good: its idle clip in place of every other, so whatever is asked of the view, it stands.
        /// Without an idle clip the fallback's stands.
        /// </summary>
        private BodyLook Standing(BodyLook look, string owner)
        {
            var stand = look.Idle;
            if (!stand.IsComplete)
            {
                Debug.LogWarning($"{owner} has no complete Idle clip; drawn with the fallback look's.");
                stand = Fallback.Idle;
            }

            return new BodyLook
            {
                Idle = stand,
                Walk = stand,
                Die = stand,
                Frame = look.Frame,
                Tint = look.Tint,
                ShadowWidth = look.ShadowWidth,
            };
        }

        /// <summary>
        /// The look itself when it is complete, else a copy with the fallback's clips in place of the incomplete ones and without
        /// the broken clips it can do without: another motion's, in whose place it strikes, the fight stance's and the block's. One of
        /// those that is missing is no mistake.
        /// </summary>
        private BodyLook Complete(BodyLook? look, string owner)
        {
            var fallback = Fallback;
            if (look == null)
            {
                Debug.LogWarning($"{owner} has no look; drawn with the fallback look.");
                return fallback;
            }

            var complete = new BodyLook
            {
                Idle = Pick(look.Idle, fallback.Idle),
                Ready = look.Ready.IsComplete ? look.Ready : new SpriteClip(),
                Block = look.Block.IsComplete ? look.Block : new SpriteClip(),
                Walk = Pick(look.Walk, fallback.Walk),
                Die = Pick(look.Die, fallback.Die),
                Frame = look.Frame,
                Tint = look.Tint,
                ShadowWidth = look.ShadowWidth,
                Trail = look.Trail,
            };
            var replaced = new List<string>();
            AddIfReplaced(replaced, nameof(BodyLook.Idle), look.Idle, complete.Idle);
            AddIfReplaced(replaced, nameof(BodyLook.Walk), look.Walk, complete.Walk);
            AddIfReplaced(replaced, nameof(BodyLook.Die), look.Die, complete.Die);
            var strike = look.SwingOf(SwingMotion.Strike);
            if (strike is not { IsComplete: true } && fallback.SwingOf(SwingMotion.Strike) != strike)
            {
                strike = fallback.SwingOf(SwingMotion.Strike);
                replaced.Add(nameof(SwingMotion.Strike));
            }

            if (strike != null)
            {
                complete.Swings.Add(strike);
            }

            var leftOut = new List<string>();
            if (!look.Ready.IsComplete && look.Ready.Frames.Length > 0)
            {
                leftOut.Add(nameof(BodyLook.Ready));
            }

            if (!look.Block.IsComplete && look.Block.Frames.Length > 0)
            {
                leftOut.Add(nameof(BodyLook.Block));
            }

            foreach (var swing in look.Swings)
            {
                if (swing.Motion == SwingMotion.Strike && swing == look.SwingOf(SwingMotion.Strike))
                {
                    continue;
                }

                if (swing.IsComplete && complete.SwingOf(swing.Motion) == null)
                {
                    complete.Swings.Add(swing);
                }
                else
                {
                    leftOut.Add(swing.Motion.ToString());
                }
            }

            if (leftOut.Count > 0)
            {
                Debug.LogWarning($"{owner} has broken clips ({string.Join(", ", leftOut)}): a missing frame, no frame rate, hit frames that don't rise inside the clip, or a motion that is there twice; left out, it stands idle, strikes or shows no block instead.");
            }

            if (replaced.Count == 0)
            {
                return leftOut.Count == 0 ? look : complete;
            }

            Debug.LogWarning($"{owner} has incomplete clips ({string.Join(", ", replaced)}): no frames, a missing frame, or hit frames that don't rise inside the strike; drawn with the fallback look's.");
            return complete;
        }

        private SpriteClip Pick(SpriteClip? clip, SpriteClip fallback)
        {
            return clip != null && clip.IsComplete ? clip : fallback;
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
