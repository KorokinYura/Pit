using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// What a unit view shows of its look: the facing and clip from its drawn movement and its swings, and the clip's
    /// frame over time, on the body and on every shown gear layer (the same clip and frame; <see cref="UnitLayers"/>).
    /// Writes the sprites only when the frame, the front/back side, the look or the gear changed. Looping clips
    /// (idle, walk) run at a phase taken from the entity index, so units that start together don't animate in step;
    /// clips played once (attack, die) start at their first frame and a new tick's move neither turns them nor switches
    /// them to walk or idle: attack plays out facing its target (then the view stands) unless its swing is cancelled or,
    /// after its impact, the unit walks on; die holds its last frame.
    /// </summary>
    public sealed class UnitAnimator
    {
        private readonly PresentationConfig _config;
        private readonly UnitLayers _layers;
        private readonly FacingRules _facing = default;
        private readonly ClipPlayer _player = default;

        public UnitAnimator(PresentationConfig config, UnitLayers layers)
        {
            _config = config;
            _layers = layers;
            CheckThresholds();
        }

        /// <summary>A view just taken for a unit (its look applied): facing front right, idle, at the index's phase.</summary>
        public void Begin(UnitView view, int entityIndex, float now)
        {
            view.Phase = Phase(entityIndex);
            view.SwingStart = null;
            Turn(view, Facing.FrontRight, isNew: true);
            Play(view, UnitClip.Idle, now, isNew: true);
        }

        /// <summary>
        /// A new tick moved the view by <paramref name="step"/> per tick (view units; <paramref name="screenTile"/> view
        /// units per screen tile): it walks and faces along a long enough move, else stands and keeps its facing. Long
        /// enough is <see cref="PresentationConfig.MoveThreshold"/> to start walking and the lower
        /// <see cref="PresentationConfig.StopThreshold"/> to keep walking. Ignored while die plays and while attack plays
        /// up to its impact; after the impact a long enough move ends the attack clip.
        /// </summary>
        public void Move(UnitView view, Vector2 step, float screenTile, float now)
        {
            float threshold = (view.Clip == UnitClip.Walk ? _config.StopThreshold : _config.MoveThreshold) * screenTile;
            bool isMoving = step.sqrMagnitude >= threshold * threshold;
            // A swing keeps facing its target until its impact and a fall keeps its pose, even when the body is pushed;
            // after the impact a walk ends the attack clip's tail, so the unit doesn't glide on it.
            if (IsOnce(view.Clip) && !(isMoving && IsPastImpact(view, now)))
            {
                return;
            }

            Turn(view, _facing.From(step, view.Facing, threshold, _config.FacingDeadZone), isNew: false);
            Play(view, isMoving ? UnitClip.Walk : UnitClip.Idle, now, isNew: false);
        }

        /// <summary>
        /// A swing first seen on a new tick (<paramref name="startTick"/> differs from the last one played): the view
        /// turns toward its target (<paramref name="toTarget"/>, the screen move from the unit to the target; none keeps
        /// the facing) and plays the attack clip from its start, <paramref name="elapsed"/> seconds ago, so that the hit
        /// frame shows <paramref name="secondsToImpact"/> after it.
        /// </summary>
        public void Swing(UnitView view, uint startTick, uint impactTick, Vector2 toTarget, float secondsToImpact, float elapsed, float now)
        {
            view.SwingStart = startTick;
            view.SwingImpact = impactTick;
            view.SecondsToImpact = secondsToImpact;
            Turn(view, _facing.From(toTarget, view.Facing, 0f, _config.FacingDeadZone), isNew: false);
            Play(view, UnitClip.Attack, now - elapsed, isNew: true);
        }

        /// <summary>The swing of the attack clip playing was cancelled before its impact: the view stands.</summary>
        public void Cancel(UnitView view, float now)
        {
            if (view.Clip == UnitClip.Attack)
            {
                Play(view, UnitClip.Idle, now, isNew: false);
            }
        }

        /// <summary>The unit fell: the die clip plays once from its first frame and holds the last.</summary>
        public void Fall(UnitView view, float now)
        {
            Play(view, UnitClip.Die, now, isNew: true);
        }

        /// <summary>
        /// A view just taken for a fallen character's body (its look applied), facing <paramref name="facing"/>: the die
        /// clip from its first frame when it is <paramref name="isFalling"/>, else held on its last frame at once.
        /// </summary>
        public void Lie(UnitView view, Facing facing, bool isFalling, float now)
        {
            view.SwingStart = null;
            Turn(view, facing, isNew: true);
            Play(view, UnitClip.Die, isFalling ? now : now - DieSeconds(view), isNew: true);
        }

        /// <summary>How long the view's die clip plays before it holds its last frame.</summary>
        public float DieSeconds(UnitView view)
        {
            var die = view.Look!.Die;
            return die.Front.Length / die.FramesPerSecond;
        }

        /// <summary>Shows the clip's frame for now, written only when it changed.</summary>
        public void Animate(UnitView view, float now)
        {
            int frame = FrameOf(view, now);
            if (frame < 0)
            {
                // The attack clip is over: the view stands until a new tick's move says otherwise.
                Play(view, UnitClip.Idle, now, isNew: false);
                frame = FrameOf(view, now);
            }

            if (frame == view.Frame)
            {
                return;
            }

            bool isBack = _facing.IsBack(view.Facing);
            var clip = ClipOf(view.Look!, view.Clip);
            view.Body.sprite = isBack ? clip.Back[frame] : clip.Front[frame];
            // Gear clips are as long as the body's (checked when applied), so they show the body's frame.
            var layerClips = view.LayerClips;
            for (int layer = 0; layer < layerClips.Length; layer++)
            {
                var gear = layerClips[layer];
                if (gear != null)
                {
                    var gearClip = ClipOf(gear, view.Clip);
                    view.Renderers[layer].sprite = isBack ? gearClip.Back[frame] : gearClip.Front[frame];
                }
            }

            view.Frame = frame;
        }

        /// <summary>The frame of the view's clip now; -1 once its attack clip is over.</summary>
        private int FrameOf(UnitView view, float now)
        {
            var look = view.Look!;
            var clip = ClipOf(look, view.Clip);
            float elapsed = now - view.ClipStart;
            switch (view.Clip)
            {
                case UnitClip.Attack:
                    return _player.AttackFrame(clip.Front.Length, look.AttackHitFrame, clip.FramesPerSecond, elapsed, view.SecondsToImpact);
                case UnitClip.Die:
                    return _player.OnceFrame(clip.Front.Length, clip.FramesPerSecond, elapsed);
                default:
                    return _player.LoopFrame(clip.Front.Length, clip.FramesPerSecond, elapsed);
            }
        }

        private bool IsOnce(UnitClip clip) => clip == UnitClip.Attack || clip == UnitClip.Die;

        /// <summary>The view's attack clip has reached its hit frame (the swing's impact).</summary>
        private bool IsPastImpact(UnitView view, float now) => view.Clip == UnitClip.Attack && now - view.ClipStart >= view.SecondsToImpact;

        /// <summary>A stop threshold above the start threshold would stop a unit that just started walking: an error says so.</summary>
        private void CheckThresholds()
        {
            if (_config.StopThreshold > _config.MoveThreshold)
            {
                Debug.LogError($"PresentationConfig.StopThreshold ({_config.StopThreshold}) must be at most MoveThreshold ({_config.MoveThreshold}); units flicker between walk and idle.");
            }
        }

        private void Turn(UnitView view, Facing facing, bool isNew)
        {
            if (!isNew && facing == view.Facing)
            {
                return;
            }

            if (isNew || _facing.IsMirrored(facing) != _facing.IsMirrored(view.Facing))
            {
                view.Layers.localScale = new Vector3(_facing.IsMirrored(facing) ? -1f : 1f, 1f, 1f);
            }

            // Mirroring alone shows the same sprite; only the other side's frames (and layer order) need a write.
            if (isNew || _facing.IsBack(facing) != _facing.IsBack(view.Facing))
            {
                _layers.Order(view, facing);
                view.Frame = -1;
            }

            view.Facing = facing;
        }

        private void Play(UnitView view, UnitClip clip, float now, bool isNew)
        {
            if (!isNew && clip == view.Clip)
            {
                return;
            }

            view.Clip = clip;
            view.ClipStart = now;
            if (clip == UnitClip.Idle || clip == UnitClip.Walk)
            {
                var played = ClipOf(view.Look!, clip);
                view.ClipStart -= view.Phase * played.Front.Length / played.FramesPerSecond;
            }

            view.Frame = -1;
        }

        /// <summary>A loop phase in [0, 1) spread evenly over consecutive indices (golden ratio steps).</summary>
        private float Phase(int entityIndex)
        {
            const double goldenRatioStep = 0.6180339887498949;
            double phase = entityIndex * goldenRatioStep;
            return (float)(phase - System.Math.Floor(phase));
        }

        private SpriteClip ClipOf(GearClips gear, UnitClip clip)
        {
            switch (clip)
            {
                case UnitClip.Walk:
                    return gear.Walk;
                case UnitClip.Attack:
                    return gear.Attack;
                case UnitClip.Die:
                    return gear.Die;
                default:
                    return gear.Idle;
            }
        }

        private SpriteClip ClipOf(BodyLook look, UnitClip clip)
        {
            switch (clip)
            {
                case UnitClip.Walk:
                    return look.Walk;
                case UnitClip.Attack:
                    return look.Attack;
                case UnitClip.Die:
                    return look.Die;
                default:
                    return look.Idle;
            }
        }
    }
}
