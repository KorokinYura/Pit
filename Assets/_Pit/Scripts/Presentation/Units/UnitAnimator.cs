using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// What a unit view shows of its look: the facing and clip from its drawn movement and its swings, and the clip's
    /// frame over time, on the body and on every shown gear layer (the same clip and frame; <see cref="UnitLayers"/>).
    /// Writes the sprites only when the frame, the look or the gear changed (a turn only mirrors). Looping clips
    /// (idle, ready, walk) run at a phase taken from the entity index, so units that start together don't animate in step;
    /// clips played once (a swing's, die) start at their first frame and a new tick's move neither turns them nor switches
    /// them to walk or a standing clip: a swing's plays out facing its target (then the view stands) unless the swing is
    /// cancelled or, after its impact, the unit walks on; die holds its last frame, and is played backward by a body that
    /// gets up. The shield's move at a blocked hit (<see cref="Block"/>) is played once too, but only a standing unit makes it, and
    /// its first step or swing ends it at once.
    /// A motion is played only while the body and every shown layer have its clip; otherwise the whole figure strikes.
    /// For <see cref="PresentationConfig.ReadySeconds"/> after its last swing's impact or cancel a standing unit stands
    /// ready, by the same rule; otherwise it stands idle.
    /// A charging unit runs with its walk clip sped up (<see cref="Charge"/>); a stunned or pushed one's clip stands still
    /// (<see cref="Freeze"/>).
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

        /// <summary>A view just taken for a unit (its look applied): facing <paramref name="facing"/>, idle, at the index's phase.</summary>
        public void Begin(UnitView view, int entityIndex, Facing facing, float now)
        {
            view.Phase = Phase(entityIndex);
            view.SwingStart = null;
            view.ReadyUntil = 0f;
            view.FrozenAt = null;
            Turn(view, facing, isNew: true);
            Play(view, UnitClip.Idle, now, isNew: true);
        }

        /// <summary>
        /// A new tick moved the view by <paramref name="step"/> per tick (view units; <paramref name="screenTile"/> view
        /// units per screen tile): it walks and faces along a long enough move, else stands and keeps its facing. Long
        /// enough is <see cref="PresentationConfig.MoveThreshold"/> to start walking and the lower
        /// <see cref="PresentationConfig.StopThreshold"/> to keep walking. Ignored while it is frozen, while die plays and while a swing's clip
        /// plays up to its impact; after the impact a long enough move ends it, and the shield's move at any time.
        /// </summary>
        /// <param name="pace">
        /// Of a unit that walks slower than the ordinary speed by itself, its share of that speed, above 0: both thresholds and
        /// the walk clip's rate are so much lower, or it would glide standing. 1 for any other, so a shove doesn't make a slow one walk.
        /// </param>
        public void Move(UnitView view, Vector2 step, float screenTile, float now, float pace = 1f)
        {
            // Whatever moves a frozen unit, it doesn't walk.
            if (view.FrozenAt.HasValue)
            {
                return;
            }

            float threshold = (view.Clip == UnitClip.Walk ? _config.StopThreshold : _config.MoveThreshold) * screenTile * pace;
            bool isMoving = step.sqrMagnitude >= threshold * threshold;
            // A swing keeps facing its target until its impact and a fall keeps its pose, even when other bodies shove it;
            // after the impact a walk ends the clip's tail, so the unit doesn't glide on it.
            // The shield's move is a standing unit's: any step ends it, and no shove below one does.
            bool isKept = view.Clip switch
            {
                UnitClip.Swing => !(isMoving && IsPastImpact(view, now)),
                UnitClip.Die => true,
                UnitClip.Block => !isMoving,
                _ => false,
            };
            if (isKept)
            {
                return;
            }

            Turn(view, _facing.From(step, view.Facing, threshold, _config.FacingDeadZone), isNew: false);
            if (isMoving)
            {
                Play(view, UnitClip.Walk, now, isNew: false, pace);
            }
            else
            {
                Play(view, StandingClip(view, now), now, isNew: false);
            }
        }

        /// <summary>
        /// Instead of <see cref="Move"/> on a new tick in which the unit charges: it faces its target
        /// (<paramref name="toTarget"/>, the screen move to it; none keeps the facing), wherever the run carries it, and runs: the
        /// walk clip at <see cref="PresentationConfig.ChargeClipSpeed"/>. <see cref="Move"/> goes on from the same moment of the
        /// clip. Ignored while it is frozen.
        /// </summary>
        public void Charge(UnitView view, Vector2 toTarget, float now)
        {
            if (view.FrozenAt.HasValue)
            {
                return;
            }

            Turn(view, _facing.From(toTarget, view.Facing, 0f, _config.FacingDeadZone), isNew: false);
            Play(view, UnitClip.Walk, now, isNew: false, _config.ChargeClipSpeed);
        }

        /// <summary>
        /// A swing first seen on a new tick (<paramref name="startTick"/> differs from the last one played): the view
        /// turns toward its target (<paramref name="toTarget"/>, the screen move from the unit to the target; none keeps
        /// the facing) and plays the clip of the swing's <paramref name="motion"/> (the strike when the body or a shown
        /// layer lacks it: <see cref="Animate"/>) from its start, <paramref name="elapsed"/> seconds ago, so that the hit
        /// frame shows <paramref name="secondsToImpact"/> after it. <paramref name="hitIndex"/> is which hit of its use it
        /// lands, from 0: the clip plays on from the blow before to the one of that number. Once the clip has no more blows,
        /// it holds the last one's hit frame (<see cref="PresentationConfig.HitHoldSeconds"/>), then winds up to it again.
        /// </summary>
        public void Swing(UnitView view, uint startTick, uint impactTick, Vector2 toTarget, float secondsToImpact, float elapsed, float now, SwingMotion motion, int hitIndex)
        {
            view.HitIndex = hitIndex;
            view.SwingStart = startTick;
            view.SwingImpact = impactTick;
            view.SecondsToImpact = secondsToImpact;
            view.ReadyUntil = now - elapsed + secondsToImpact + _config.ReadySeconds;
            Turn(view, _facing.From(toTarget, view.Facing, 0f, _config.FacingDeadZone), isNew: false);
            view.Motion = motion;
            Play(view, UnitClip.Swing, now - elapsed, isNew: true);
        }

        /// <summary>
        /// The unit's shield took a part of a hit, or its two swords turned one aside: they move once, from the first frame also when they still move, and the unit
        /// stands again. Only one that stands free does, with the clip on its body and every shown layer. Shown at once, so
        /// call it after this frame's <see cref="Animate"/>.
        /// </summary>
        public void Block(UnitView view, float now)
        {
            // Another block of the same moment: the move has just begun and is drawn.
            if (view.Clip == UnitClip.Block && view.ClipStart == now && view.Frame >= 0)
            {
                return;
            }

            if (view.FrozenAt.HasValue || view.Clip is not (UnitClip.Idle or UnitClip.Ready or UnitClip.Block) || !Has(view, UnitClip.Block))
            {
                return;
            }

            Play(view, UnitClip.Block, now, isNew: true);
            Animate(view, now);
        }

        /// <summary>
        /// The swing whose clip plays was cancelled before its impact: the view stands, and no later swing goes on
        /// from it.
        /// </summary>
        public void Cancel(UnitView view, float now)
        {
            view.SwingStart = null;
            if (view.Clip == UnitClip.Swing)
            {
                view.ReadyUntil = now + _config.ReadySeconds;
                Play(view, StandingClip(view, now), now, isNew: false);
            }
        }

        /// <summary>
        /// A stun or a push cancelled the swing (<see cref="Cancel"/>): the view stands frozen in the first frame of its standing clip,
        /// ready or idle; once it is free the clip goes on at the view's own phase. Before <see cref="Freeze"/>, which then keeps this moment.
        /// </summary>
        public void Break(UnitView view, float now)
        {
            Cancel(view, now);
            view.FrozenAt = view.ClipStart;
        }

        /// <summary>
        /// A new tick says whether a stun or a push holds the unit: its clip stands at the moment that came, and plays on from there
        /// when it is over. Before <see cref="Move"/>.
        /// </summary>
        public void Freeze(UnitView view, bool isFrozen, float now)
        {
            if (isFrozen)
            {
                view.FrozenAt ??= now;
            }
            else if (view.FrozenAt is { } frozenAt)
            {
                // At the clip's start: frozen by Break, whose clip keeps its own phase.
                if (frozenAt != view.ClipStart)
                {
                    view.ClipStart += now - frozenAt;
                }

                view.FrozenAt = null;
            }
        }

        /// <summary>The unit fell, a frozen one too: the die clip plays once from its first frame and holds the last.</summary>
        public void Fall(UnitView view, float now)
        {
            view.FrozenAt = null;
            Play(view, UnitClip.Die, now, isNew: true);
        }

        /// <summary>
        /// A view just taken for a fallen character's body (its look applied), facing <paramref name="facing"/>: the die
        /// clip from its first frame when it is <paramref name="isFalling"/>, else held on its last frame at once.
        /// </summary>
        public void Lie(UnitView view, Facing facing, bool isFalling, float now)
        {
            view.SwingStart = null;
            view.StandsAt = null;
            Turn(view, facing, isNew: true);
            Play(view, UnitClip.Die, isFalling ? now : now - DieSeconds(view), isNew: true);
        }

        /// <summary>
        /// The character of a lying body stands at <paramref name="standsAt"/>: the die clip plays backward and ends there,
        /// after the body has fallen whole if it still falls.
        /// </summary>
        public void Rise(UnitView view, float standsAt)
        {
            view.StandsAt = standsAt;
        }

        /// <summary>How long the view's die clip plays before it holds its last frame.</summary>
        public float DieSeconds(UnitView view)
        {
            var die = view.Look!.Die;
            return die.Frames.Length / die.FramesPerSecond;
        }

        /// <summary>Shows the clip's frame for now, or for the moment it froze at, written only when it changed.</summary>
        public void Animate(UnitView view, float now)
        {
            now = view.FrozenAt ?? now;
            // The body or a shown layer may lack the clip, from its start or since gear or a weapon of another set was taken in the
            // middle of it: the whole figure strikes, or stands idle, from the same moment.
            if (view.Frame < 0)
            {
                if (view.Clip == UnitClip.Swing)
                {
                    view.Motion = HasMotion(view, view.Motion) ? view.Motion : SwingMotion.Strike;
                    view.SwingClip = view.Look!.SwingOf(view.Motion);
                }
                else if (view.Clip == UnitClip.Ready && !Has(view, UnitClip.Ready))
                {
                    view.Clip = UnitClip.Idle;
                }
                else if (view.Clip == UnitClip.Block && !Has(view, UnitClip.Block))
                {
                    Play(view, StandingClip(view, now), now, isNew: false);
                }
            }

            if (view.Clip == UnitClip.Ready && now >= view.ReadyUntil)
            {
                Play(view, UnitClip.Idle, now, isNew: false);
            }

            int frame = FrameOf(view, now);
            if (frame < 0)
            {
                // The swing's clip or the shield's move is over: the view stands until a new tick's move says otherwise.
                Play(view, StandingClip(view, now), now, isNew: false);
                frame = FrameOf(view, now);
            }

            if (frame == view.Frame)
            {
                return;
            }

            view.Body.sprite = ClipOf(view.Look!, view, view.Clip).Frames[frame];
            // Gear clips are as long as the body's (checked when applied), so they show the body's frame.
            var layerClips = view.LayerClips;
            for (int layer = 0; layer < layerClips.Length; layer++)
            {
                var gear = layerClips[layer];
                if (gear != null)
                {
                    view.Renderers[layer].sprite = ClipOf(gear, view, view.Clip).Frames[frame];
                }
            }

            view.Frame = frame;
        }

        /// <summary>The frame of the view's clip now; -1 once a swing's clip or the shield's move is over.</summary>
        private int FrameOf(UnitView view, float now)
        {
            var look = view.Look!;
            var clip = ClipOf(look, view, view.Clip);
            float elapsed = now - view.ClipStart;
            switch (view.Clip)
            {
                case UnitClip.Swing:
                    return SwingFrame(view, clip, view.SwingClip!.HitFrames, elapsed);
                case UnitClip.Die:
                    int fallen = _player.OnceFrame(clip.Frames.Length, clip.FramesPerSecond, elapsed);
                    if (view.StandsAt is not { } standsAt)
                    {
                        return fallen;
                    }

                    // The way up holds the last frame until its start, so a fall not over yet plays on first.
                    float risen = now - (standsAt - DieSeconds(view));
                    return Mathf.Min(fallen, _player.BackwardFrame(clip.Frames.Length, clip.FramesPerSecond, risen));
                case UnitClip.Block:
                    return _player.PassingFrame(clip.Frames.Length, clip.FramesPerSecond, elapsed);
                default:
                    return _player.LoopFrame(clip.Frames.Length, clip.FramesPerSecond * view.ClipSpeed, elapsed);
            }
        }

        /// <summary>
        /// The frame of a swing's clip now; -1 once it is over. Each hit of a use is the clip's next blow, played from the one
        /// before it; hits past the last blow wind up to it again from the frame after the blow before it. A blow with others
        /// behind it is followed by the clip's last frame, so a blow the use has no hit for is never shown; the next hit is
        /// struck also when the one before killed the target, into the air.
        /// </summary>
        private int SwingFrame(UnitView view, SpriteClip clip, int[] hitFrames, float elapsed)
        {
            int last = hitFrames.Length - 1;
            int blow = Mathf.Min(view.HitIndex, last);
            int hitFrame = hitFrames[blow];
            int before = blow > 0 ? hitFrames[blow - 1] : -1;
            bool isCut = blow < last;
            int frameCount = isCut ? hitFrame + 2 : clip.Frames.Length;
            int frame = view.HitIndex > last
                ? _player.NextHitFrame(frameCount, hitFrame, clip.FramesPerSecond, elapsed, view.SecondsToImpact, _config.HitHoldSeconds, before + 1)
                : _player.AttackFrame(frameCount, hitFrame, clip.FramesPerSecond, elapsed, view.SecondsToImpact, Mathf.Max(before, 0));
            return isCut && frame > hitFrame ? clip.Frames.Length - 1 : frame;
        }

        private bool IsOnce(UnitClip clip) => clip is UnitClip.Swing or UnitClip.Die or UnitClip.Block;

        /// <summary>The body and every shown layer have the motion's clip; its length and frames were checked with the look and the gear.</summary>
        private bool HasMotion(UnitView view, SwingMotion motion)
        {
            if (view.Look!.SwingOf(motion) == null)
            {
                return false;
            }

            var layerClips = view.LayerClips;
            for (int layer = 0; layer < layerClips.Length; layer++)
            {
                var gear = layerClips[layer];
                if (gear != null && gear.SwingOf(motion) == null)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>What the view stands in now. The time is asked first, so a unit that doesn't fight costs one comparison.</summary>
        private UnitClip StandingClip(UnitView view, float now) => now < view.ReadyUntil && Has(view, UnitClip.Ready) ? UnitClip.Ready : UnitClip.Idle;

        /// <summary>The body and every shown layer have a clip that not every look has; its length was checked with the gear.</summary>
        private bool Has(UnitView view, UnitClip clip)
        {
            if (ClipOf(view.Look!, view, clip).Frames.Length == 0)
            {
                return false;
            }

            var layerClips = view.LayerClips;
            for (int layer = 0; layer < layerClips.Length; layer++)
            {
                var gear = layerClips[layer];
                if (gear != null && ClipOf(gear, view, clip).Frames.Length == 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The view's swing's clip has reached its hit frame (the swing's impact).</summary>
        private bool IsPastImpact(UnitView view, float now) => view.Clip == UnitClip.Swing && now - view.ClipStart >= view.SecondsToImpact;

        /// <summary>A stop threshold above the start threshold would stop a unit that just started walking: an error says so.</summary>
        private void CheckThresholds()
        {
            if (_config.StopThreshold > _config.MoveThreshold)
            {
                Debug.LogError($"PresentationConfig.StopThreshold ({_config.StopThreshold}) must be at most MoveThreshold ({_config.MoveThreshold}); units flicker between walk and idle.");
            }
        }

        /// <summary>
        /// Mirrors the view for a facing; a turn shows the same sprites, so it writes none. A view just taken
        /// (<paramref name="isNew"/>) also gets its layers sorted.
        /// </summary>
        private void Turn(UnitView view, Facing facing, bool isNew)
        {
            if (!isNew && facing == view.Facing)
            {
                return;
            }

            view.Layers.localScale = new Vector3(_facing.IsMirrored(facing) ? -1f : 1f, 1f, 1f);
            if (isNew)
            {
                _layers.Order(view);
            }

            view.Facing = facing;
        }

        /// <param name="speed">Times the clip's own rate, for a looping clip; a clip that already plays goes on from where it is.</param>
        private void Play(UnitView view, UnitClip clip, float now, bool isNew, float speed = 1f)
        {
            if (!isNew && clip == view.Clip)
            {
                if (speed != view.ClipSpeed)
                {
                    view.ClipStart = now - (now - view.ClipStart) * view.ClipSpeed / speed;
                    view.ClipSpeed = speed;
                }

                return;
            }

            view.Clip = clip;
            view.ClipStart = now;
            view.ClipSpeed = speed;
            if (!IsOnce(clip))
            {
                var played = ClipOf(view.Look!, view, clip);
                view.ClipStart -= view.Phase * played.Frames.Length / (played.FramesPerSecond * speed);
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

        /// <summary>The gear's clip; of a swing, the one of the view's motion.</summary>
        private SpriteClip ClipOf(GearClips gear, UnitView view, UnitClip clip)
        {
            switch (clip)
            {
                case UnitClip.Ready:
                    return gear.Ready;
                case UnitClip.Block:
                    return gear.Block;
                case UnitClip.Walk:
                    return gear.Walk;
                case UnitClip.Swing:
                    return gear.SwingOf(view.Motion)!;
                case UnitClip.Die:
                    return gear.Die;
                default:
                    return gear.Idle;
            }
        }

        /// <summary>The look's clip; of a swing, the one the view plays.</summary>
        private SpriteClip ClipOf(BodyLook look, UnitView view, UnitClip clip)
        {
            switch (clip)
            {
                case UnitClip.Ready:
                    return look.Ready;
                case UnitClip.Block:
                    return look.Block;
                case UnitClip.Walk:
                    return look.Walk;
                case UnitClip.Swing:
                    return view.SwingClip!.Clip;
                case UnitClip.Die:
                    return look.Die;
                default:
                    return look.Idle;
            }
        }
    }
}
