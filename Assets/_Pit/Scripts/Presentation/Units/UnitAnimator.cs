using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// What a unit view shows of its look: the facing and clip from its drawn movement, and the clip's frame over time.
    /// Writes a body sprite only when the frame, the front/back side or the look changed. Looping clips (idle, walk) run
    /// at a phase taken from the entity index, so units that start together don't animate in step; clips played once
    /// (attack, die) start at their first frame.
    /// </summary>
    public sealed class UnitAnimator
    {
        private readonly PresentationConfig _config;
        private readonly FacingRules _facing = default;
        private readonly ClipPlayer _player = default;

        public UnitAnimator(PresentationConfig config)
        {
            _config = config;
        }

        /// <summary>A view just taken for a unit (its look applied): facing front right, idle, at the index's phase.</summary>
        public void Begin(UnitView view, int entityIndex, float now)
        {
            view.Phase = Phase(entityIndex);
            Turn(view, Facing.FrontRight, isNew: true);
            Play(view, UnitClip.Idle, now, isNew: true);
        }

        /// <summary>
        /// A new tick moved the view by <paramref name="step"/> per tick (view units; <paramref name="screenTile"/> view
        /// units per screen tile): it walks and faces along a long enough move, else stands and keeps its facing. Long
        /// enough is <see cref="PresentationConfig.MoveThreshold"/> to start walking and the lower
        /// <see cref="PresentationConfig.StopThreshold"/> to keep walking.
        /// </summary>
        public void Move(UnitView view, Vector2 step, float screenTile, float now)
        {
            float threshold = (view.Clip == UnitClip.Walk ? _config.StopThreshold : _config.MoveThreshold) * screenTile;
            bool isMoving = step.sqrMagnitude >= threshold * threshold;
            Turn(view, _facing.From(step, view.Facing, threshold, _config.FacingDeadZone), isNew: false);
            Play(view, isMoving ? UnitClip.Walk : UnitClip.Idle, now, isNew: false);
        }

        /// <summary>Shows the clip's frame for now, written only when it changed.</summary>
        public void Animate(UnitView view, float now)
        {
            var clip = ClipOf(view.Look!, view.Clip);
            float elapsed = now - view.ClipStart;
            int frame = view.Clip == UnitClip.Die
                ? _player.OnceFrame(clip.Front.Length, clip.FramesPerSecond, elapsed)
                : _player.LoopFrame(clip.Front.Length, clip.FramesPerSecond, elapsed);
            if (frame == view.Frame)
            {
                return;
            }

            view.Body.sprite = _facing.IsBack(view.Facing) ? clip.Back[frame] : clip.Front[frame];
            view.Frame = frame;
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

            // Mirroring alone shows the same sprite; only the other side's frames need a write.
            if (isNew || _facing.IsBack(facing) != _facing.IsBack(view.Facing))
            {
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
