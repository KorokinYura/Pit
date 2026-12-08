using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The look a unit is drawn with: its class's or enemy's look from the content assets, with
    /// <see cref="PresentationConfig.FallbackLook"/> for content without an asset and in place of each incomplete clip
    /// (an attack clip whose hit frame is outside it takes the fallback's hit frame too). Each look is checked once and
    /// remembered; a substitution is logged once per look. Each look's pick bounds are read once too.
    /// </summary>
    public sealed class UnitLooks
    {
        private readonly ContentAssetIndex _assets;
        private readonly PresentationConfig _config;
        private readonly Dictionary<ContentId, BodyLook> _classes = new Dictionary<ContentId, BodyLook>();
        private readonly Dictionary<ContentId, BodyLook> _enemies = new Dictionary<ContentId, BodyLook>();
        // By reference: a look is a content asset's object or the fallback, never rebuilt while the presentation runs.
        private readonly Dictionary<BodyLook, Rect> _pickBounds = new Dictionary<BodyLook, Rect>();

        public UnitLooks(ContentAssetIndex assets, PresentationConfig config)
        {
            _assets = assets;
            _config = config;
            CheckFallback();
        }

        /// <summary>The look of a unit that is neither a character nor an enemy.</summary>
        public BodyLook Fallback => _config.FallbackLook;

        public BodyLook ForClass(ContentId id)
        {
            if (!_classes.TryGetValue(id, out var look))
            {
                look = _assets.TryGetClass(id, out var asset) ? Complete(asset.Look, $"Class '{asset.name}'") : Missing("class", id);
                _classes.Add(id, look);
            }

            return look;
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
        /// idle front frame (its trimmed mesh). One area for every frame and facing, so a click never misses on a frame
        /// change; read once per look.
        /// </summary>
        public Rect PickBoundsOf(in BodyLook look)
        {
            if (!_pickBounds.TryGetValue(look, out var bounds))
            {
                var sprite = look.Idle.Front[0].bounds;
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
                Debug.LogError($"PresentationConfig.FallbackLook has incomplete clips ({string.Join(", ", incomplete)}): no frames, front and back of different lengths, or the hit frame outside the attack clip. Units drawn with them will fail.");
            }
        }

        private void AddIfIncomplete(List<string> incomplete, string name, SpriteClip? clip)
        {
            if (clip == null || !clip.IsComplete)
            {
                incomplete.Add(name);
            }
        }

        private BodyLook Missing(string kind, ContentId id)
        {
            Debug.LogWarning($"No {kind} asset with content id {id.Value} in the content catalog; drawn with the fallback look.");
            return Fallback;
        }

        /// <summary>The look itself when it is complete, else a copy with the fallback's clips in place of the incomplete ones.</summary>
        private BodyLook Complete(BodyLook? look, string owner)
        {
            var fallback = Fallback;
            if (look == null)
            {
                Debug.LogWarning($"{owner} has no look; drawn with the fallback look.");
                return fallback;
            }

            bool isAttackComplete = look.Attack != null && look.IsAttackComplete;
            var complete = new BodyLook
            {
                Idle = Pick(look.Idle, fallback.Idle),
                Walk = Pick(look.Walk, fallback.Walk),
                Attack = isAttackComplete ? look.Attack : fallback.Attack,
                AttackHitFrame = isAttackComplete ? look.AttackHitFrame : fallback.AttackHitFrame,
                Die = Pick(look.Die, fallback.Die),
                Tint = look.Tint,
            };
            var replaced = new List<string>();
            AddIfReplaced(replaced, "Idle", look.Idle, complete.Idle);
            AddIfReplaced(replaced, "Walk", look.Walk, complete.Walk);
            AddIfReplaced(replaced, "Attack", look.Attack, complete.Attack);
            AddIfReplaced(replaced, "Die", look.Die, complete.Die);
            if (replaced.Count == 0)
            {
                return look;
            }

            Debug.LogWarning($"{owner} has incomplete clips ({string.Join(", ", replaced)}): no frames, front and back of different lengths, or the hit frame outside the attack clip; drawn with the fallback look's.");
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
