using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The animator on a view of the rig's fallback look, one screen tile per view unit.</summary>
    public sealed class UnitAnimatorTests
    {
        private const float ScreenTile = 1f;

        private PresentationRig _rig = null!;
        private UnitViewFactory _factory = null!;
        private UnitAnimator _animator = null!;
        private float _now = 10f;

        [SetUp]
        public void CreateRig()
        {
            _rig = new PresentationRig();
            _factory = _rig.CreateUnitViewFactory();
            _animator = new UnitAnimator(_rig.Config, _rig.Layers);
        }

        [TearDown]
        public void DisposeRig()
        {
            _rig?.Dispose();
            _rig = null!;
        }

        [Test]
        public void Walk_StartsAboveTheStartThreshold_StopsBelowTheStopThreshold()
        {
            var view = CreateView(0);
            float start = _rig.Config.MoveThreshold;
            float stop = _rig.Config.StopThreshold;
            Assert.That(stop, Is.LessThan(start), "precondition: a gap between the thresholds");
            float between = (start + stop) / 2f;

            Move(view, new Vector2(between, -between * 0.5f).normalized * between);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle), "a standing unit nudged below the start threshold stands");

            Move(view, new Vector2(1f, -0.5f).normalized * start * 2f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk));

            Move(view, new Vector2(1f, -0.5f).normalized * between);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "a walking unit slowing between the thresholds keeps walking");

            Move(view, new Vector2(1f, -0.5f).normalized * stop * 0.5f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        [Test]
        public void Turn_OnlyMirrors_KeepsTheWrittenFrame()
        {
            var view = CreateView(0);
            Move(view, new Vector2(0.2f, -0.1f));
            _animator.Animate(view, _now);
            var sprite = view.Body.sprite;
            int frame = view.Frame;
            Assert.That(frame, Is.GreaterThanOrEqualTo(0), "precondition: a frame is written");

            Move(view, new Vector2(-0.2f, -0.1f));

            Assert.That(view.Facing, Is.EqualTo(Facing.Left));
            Assert.That(view.Layers.localScale.x, Is.EqualTo(-1f));
            Assert.That(view.Frame, Is.EqualTo(frame), "a turn only mirrors: no new sprite");
            Assert.That(view.Body.sprite, Is.SameAs(sprite));

            // Up the screen there is no other side to draw: the same frames, still mirrored.
            Move(view, new Vector2(-0.2f, 0.1f));

            Assert.That(view.Facing, Is.EqualTo(Facing.Left));
            Assert.That(view.Layers.localScale.x, Is.EqualTo(-1f));
            Assert.That(view.Frame, Is.EqualTo(frame), "walking up the screen writes no new sprite");
            Assert.That(view.Body.sprite, Is.SameAs(sprite));
        }

        [Test]
        public void Move_BeforeTheImpact_NeitherTurnsNorSwitchesTheClip()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: new Vector2(-0.3f, 0.15f), secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            Assert.That(view.Facing, Is.EqualTo(Facing.Left), "precondition: faces the target");
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing));

            // Pushed down and to the right, well past the walk threshold.
            Move(view, new Vector2(0.4f, -0.2f));

            Assert.That(view.Facing, Is.EqualTo(Facing.Left));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing));
        }

        [Test]
        public void Move_AfterTheImpact_EndsTheAttack_WalksAndTurns()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: new Vector2(-0.3f, 0.15f), secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            Assert.That(view.Facing, Is.EqualTo(Facing.Left), "precondition: faces the target");
            _now += 0.45f;
            _animator.Animate(view, _now);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing), "precondition: the clip's tail after the impact still plays");

            // Down and to the right, past the walk threshold.
            Move(view, new Vector2(0.4f, -0.2f));

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "no gliding on the attack clip's tail");
            Assert.That(view.Facing, Is.EqualTo(Facing.Right));
        }

        [Test]
        public void Move_AfterTheImpact_BelowTheStartThreshold_KeepsTheAttack()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: new Vector2(-0.3f, 0.15f), secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            _now += 0.35f;
            float between = (_rig.Config.MoveThreshold + _rig.Config.StopThreshold) / 2f;

            Move(view, new Vector2(1f, -0.5f).normalized * between);

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing), "a nudge below the start threshold is no walk");
            Assert.That(view.Facing, Is.EqualTo(Facing.Left));
        }

        /// <summary>A swing that starts in the tick the one before it lands is the next hit of the same use.</summary>
        [Test]
        public void Swing_FromTheImpactBefore_HoldsTheHitFrame()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            _now += 0.4f;

            _animator.Swing(view, startTick: 5, impactTick: 8, toTarget: Vector2.right, secondsToImpact: 0.3f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 1);

            Assert.That(FrameAt(view, 0f), Is.EqualTo(HitFrame));
            Assert.That(FrameAt(view, 0.15f), Is.Zero, "winds up again");
            Assert.That(FrameAt(view, 0.31f), Is.EqualTo(HitFrame));
        }

        /// <summary>A push in the landing tick ends the first hit's clip, but not the use.</summary>
        [Test]
        public void Swing_FromTheImpactBefore_PushedThere_HoldsTheHitFrame()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 2, toTarget: Vector2.right, secondsToImpact: 0.1f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            _now += 0.01f;
            Move(view, new Vector2(0.4f, -0.2f));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "precondition: pushed out of the clip");

            _animator.Swing(view, startTick: 2, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.3f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 1);

            Assert.That(FrameAt(view, 0f), Is.EqualTo(HitFrame));
        }

        /// <summary>A cancelled swing never landed, so one that starts where it would have is a use of its own.</summary>
        [Test]
        public void Swing_FromACancelledImpact_WindsUpAtOnce()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            _animator.Cancel(view, _now);

            _animator.Swing(view, startTick: 5, impactTick: 8, toTarget: Vector2.right, secondsToImpact: 0.3f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);

            Assert.That(FrameAt(view, 0f), Is.Zero);
        }

        /// <summary>A new use of a skill starts a tick after the last one landed at the earliest: no next hit, nothing is held.</summary>
        [Test]
        public void Swing_ATickAfterTheImpactBefore_WindsUpAtOnce()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            _now += 0.5f;

            _animator.Swing(view, startTick: 6, impactTick: 10, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);

            Assert.That(FrameAt(view, 0f), Is.Zero);
        }

        /// <summary>Stunned right after its blow landed: that clip is held too, and its end comes after the stun.</summary>
        [Test]
        public void Freeze_AfterTheImpact_HoldsTheAttack_ThenPlaysItOut()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 2, toTarget: Vector2.right, secondsToImpact: 0.1f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            _now += 0.1f;

            _animator.Freeze(view, true, _now);
            Assert.That(FrameAt(view, 0f), Is.EqualTo(HitFrame));
            Assert.That((FrameAt(view, 3f), view.Clip), Is.EqualTo((HitFrame, UnitClip.Swing)));

            _now += 3f;
            _animator.Freeze(view, false, _now);
            Assert.That((FrameAt(view, 0f), view.Clip), Is.EqualTo((HitFrame, UnitClip.Swing)));
            FrameAt(view, 2f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle), "played out");
        }

        /// <summary>Units whose swings end together don't breathe in step: only a stunned one stands in the first frame, while the stun lasts.</summary>
        [Test]
        public void SwingEndedEarly_KeepsTheIdlesPhase_AfterAStunToo([Values] bool isStunned)
        {
            // The golden ratio's step past one half: not the first frame.
            var view = CreateView(1);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            var idle = view.Look!.Idle;
            int phased = (int)(view.Phase * idle.Frames.Length);
            Assert.That(phased, Is.GreaterThan(0), "precondition");
            float round = idle.Frames.Length / idle.FramesPerSecond;

            if (isStunned)
            {
                _animator.Break(view, _now);
                _animator.Freeze(view, true, _now);
                Assert.That((FrameAt(view, 0f), FrameAt(view, 0.4f * round)), Is.EqualTo((0, 0)), "stunned");
                _now += round;
                _animator.Freeze(view, false, _now);
            }
            else
            {
                _animator.Cancel(view, _now);
            }

            // A hair in, off the frame's edge.
            Assert.That(FrameAt(view, 0.01f), Is.EqualTo(phased));
        }

        /// <summary>The run plays the walk clip faster, and the walk after it goes on from the same frame.</summary>
        [Test]
        public void Charge_WalkClipFaster_ThenWalksOnFromThere()
        {
            var view = CreateView(0);
            float frame = 1f / view.Look!.Walk.FramesPerSecond;
            float fastFrame = frame / _rig.Config.ChargeClipSpeed;

            _animator.Charge(view, Vector2.left, _now);

            Assert.That((view.Clip, view.Facing), Is.EqualTo((UnitClip.Walk, Facing.Left)));
            Assert.That((FrameAt(view, 0.5f * fastFrame), FrameAt(view, 1.5f * fastFrame)), Is.EqualTo((0, 1)));

            // The next tick of the same run doesn't start it anew.
            _animator.Charge(view, Vector2.left, _now + fastFrame);
            Assert.That(FrameAt(view, 1.5f * fastFrame), Is.EqualTo(1));

            _now += 1.5f * fastFrame - 0.1f;
            Move(view, new Vector2(-0.4f, -0.2f));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "precondition: it walks on");
            Assert.That((FrameAt(view, 0f), FrameAt(view, 0.4f * frame), FrameAt(view, 0.6f * frame)), Is.EqualTo((1, 1, 2)), "at its own rate");
        }

        /// <summary>The run ends the tail of the blow before it, a run at a target that is gone keeps the facing.</summary>
        [Test]
        public void Charge_AfterTheImpact_EndsTheAttack_KeepsTheFacingWithoutATarget()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 2, toTarget: Vector2.left, secondsToImpact: 0.1f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 0);
            _now += 0.15f;

            _animator.Charge(view, Vector2.zero, _now);

            Assert.That((view.Clip, view.Facing), Is.EqualTo((UnitClip.Walk, Facing.Left)));
        }

        [Test]
        public void Charge_WhileFrozen_Stands()
        {
            var view = CreateView(0);
            _animator.Freeze(view, true, _now);

            _animator.Charge(view, Vector2.left, _now);

            Assert.That((view.Clip, view.Facing), Is.EqualTo((UnitClip.Idle, Facing.Right)));
        }

        [Test]
        public void Fall_WhileFrozen_PlaysTheDieClip()
        {
            var view = CreateView(0);
            _animator.Freeze(view, true, _now);

            _animator.Fall(view, _now);

            Assert.That(FrameAt(view, _animator.DieSeconds(view)), Is.EqualTo(view.Look!.Die.Frames.Length - 1));
        }

        [Test]
        public void StopThresholdAboveMoveThreshold_LogsAnError()
        {
            _rig.Config.StopThreshold = _rig.Config.MoveThreshold * 2f;
            LogAssert.Expect(LogType.Error, new Regex("StopThreshold.*MoveThreshold"));

            _ = new UnitAnimator(_rig.Config, _rig.Layers);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ThresholdsInOrder_LogNothing()
        {
            _ = new UnitAnimator(_rig.Config, _rig.Layers);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void LoopingClips_SpreadAcrossUnits()
        {
            var phases = new HashSet<float>();
            var sprites = new HashSet<Sprite>();
            for (int index = 0; index < 8; index++)
            {
                var view = CreateView(index);
                _animator.Animate(view, _now);
                Assert.That(view.Phase, Is.InRange(0f, 1f), $"index {index}");
                phases.Add(view.Phase);
                sprites.Add(view.Body.sprite);
            }

            Assert.That(phases, Has.Count.EqualTo(8), "every index its own phase");
            Assert.That(sprites, Is.EquivalentTo(_rig.Config.FallbackLook.Idle.Frames), "units that appear together show different idle frames");
        }

        [Test]
        public void Phase_ComesFromTheIndex()
        {
            var first = CreateView(5);
            var second = CreateView(5);

            Assert.That(second.Phase, Is.EqualTo(first.Phase));
            Assert.That(second.ClipStart, Is.EqualTo(first.ClipStart));
        }

        /// <summary>A shot is the strike of a body that holds a bow.</summary>
        [Test]
        public void BowShot_PlaysTheStrike_HitFrameAtImpact()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);

            Swing(view, "bow_shot", 0.6f);

            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Strike)));
            Assert.That(FrameAt(view, 0f), Is.EqualTo(0), "from its start");
            Assert.That(FrameAt(view, 0.59f), Is.EqualTo(HitFrame - 1), "the string drawn");
            Assert.That(FrameAt(view, 0.61f), Is.EqualTo(HitFrame));
            Assert.That(view.Body.sprite, Is.SameAs(Strike(look).Clip.Frames[HitFrame]));

            FrameAt(view, 0.61f + Strike(look).Clip.Frames.Length / Strike(look).Clip.FramesPerSecond);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle), "played once");
        }

        [Test]
        public void Fireball_PlaysCast()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);

            Swing(view, "fireball", 0.6f);

            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Cast)));
            Assert.That(FrameAt(view, 0.61f), Is.EqualTo(CastHitFrame));
            Assert.That(view.Body.sprite, Is.SameAs(Cast(look).Clip.Frames[CastHitFrame]));
        }

        /// <summary>However long the cast, the last frame before the hit holds until the spell flies.</summary>
        [Test]
        public void LongCast_HoldsRaisedStaff()
        {
            const float castSeconds = 2f;
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);

            Swing(view, "fireball", castSeconds);

            float raisedAt = castSeconds * (CastHitFrame - 1) / CastHitFrame;
            for (float seconds = raisedAt + 0.01f; seconds < castSeconds; seconds += 0.05f)
            {
                Assert.That(FrameAt(view, seconds), Is.EqualTo(CastHitFrame - 1), $"{seconds} s");
            }

            Assert.That(FrameAt(view, castSeconds + 0.01f), Is.EqualTo(CastHitFrame));
        }

        /// <summary>The next hit of the same use holds the blow's frame first, a cast's as a strike's.</summary>
        [Test]
        public void SecondCastOfOneUse_HoldsTheHitFrame_ThenRaisesAgain()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);
            Swing(view, "fireball", 0.4f);
            _now += 0.4f;

            _animator.Swing(view, startTick: 5, impactTick: 9, toTarget: Vector2.zero, secondsToImpact: 0.4f, elapsed: 0f, now: _now, MotionOf("fireball"), hitIndex: 1);

            Assert.That(FrameAt(view, _rig.Config.HitHoldSeconds * 0.5f), Is.EqualTo(CastHitFrame), "the cast before");
            Assert.That(FrameAt(view, _rig.Config.HitHoldSeconds + 0.01f), Is.EqualTo(0), "raised again");
            Assert.That(FrameAt(view, 0.41f), Is.EqualTo(CastHitFrame));
        }

        /// <summary>One worn piece without the clip: the whole figure strikes, no layer of another clip.</summary>
        [Test]
        public void LayerWithoutClip_WholeFigureStrikes()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);
            var armor = _rig.CreateGearFor(look);
            var helmet = _rig.CreateGearFor(look);
            helmet.Swings.RemoveAt(1);
            Wear(view, (UnitLayer.Armor, armor), (UnitLayer.Helmet, helmet));

            Swing(view, "fireball", 0.6f);

            Assert.That(FrameAt(view, 0.61f), Is.EqualTo(HitFrame), "the hit at the impact all the same");
            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Strike)));
            AssertStrikes(view, look, armor, helmet);
        }

        [Test]
        public void EveryLayerWithClip_AllCast()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);
            var armor = _rig.CreateGearFor(look);
            Wear(view, (UnitLayer.Armor, armor));

            Swing(view, "fireball", 0.6f);
            int frame = FrameAt(view, 0.61f);

            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Cast)));
            Assert.That(view.Renderers[(int)UnitLayer.Armor].sprite, Is.SameAs(armor.SwingOf(SwingMotion.Cast)!.Frames[frame]));
        }

        [Test]
        public void EnemyWithoutCast_Strikes()
        {
            var look = _rig.Looks.ForEnemy(new ContentId("bandit_archer"), 0);
            Assert.That(look.SwingOf(SwingMotion.Cast), Is.Null, "precondition");
            var view = CreateView(look);

            Swing(view, "fireball", 0.6f);

            Assert.That(FrameAt(view, 0.61f), Is.EqualTo(Strike(look).HitFrames[0]));
            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Strike)));
        }

        [Test]
        public void CancelledCast_Stands()
        {
            var view = CreateView(_rig.CreateCastingLook());
            Swing(view, "fireball", 0.6f);
            FrameAt(view, 0.3f);

            _animator.Cancel(view, _now + 0.3f);

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
            Assert.That(view.SwingStart, Is.Null, "no later swing goes on from it");
        }

        /// <summary>A stun before the impact breaks the cast into a still stand; one after it holds the cast's frame.</summary>
        [Test]
        public void StunInCast_StandsFrozen([Values] bool isAfterImpact)
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);
            Swing(view, "fireball", 0.6f);
            float stunnedAt = isAfterImpact ? 0.61f : 0.3f;
            FrameAt(view, stunnedAt);

            if (isAfterImpact)
            {
                _animator.Freeze(view, isFrozen: true, _now + stunnedAt);
            }
            else
            {
                _animator.Break(view, _now + stunnedAt);
            }

            var clip = isAfterImpact ? UnitClip.Swing : UnitClip.Idle;
            int frame = FrameAt(view, stunnedAt);
            Assert.That(view.Clip, Is.EqualTo(clip));
            Assert.That(FrameAt(view, stunnedAt + 3.3f), Is.EqualTo(frame), "still");
            Assert.That(view.Clip, Is.EqualTo(clip));
        }

        /// <summary>
        /// A piece without the clip put on in the middle of a cast: the figure goes on as a strike from the same moment, so the hit
        /// frame still shows at the impact.
        /// </summary>
        [Test]
        public void GearChangedInCast_NoLayerOfAnotherClip()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);
            var armor = _rig.CreateGearFor(look);
            Wear(view, (UnitLayer.Armor, armor));
            Swing(view, "fireball", 0.6f);
            float start = view.ClipStart;
            FrameAt(view, 0.3f);
            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Cast)), "precondition: it casts");

            var helmet = _rig.CreateGearFor(look);
            helmet.Swings.RemoveAt(1);
            Wear(view, (UnitLayer.Armor, armor), (UnitLayer.Helmet, helmet));
            FrameAt(view, 0.3f);

            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Strike)));
            Assert.That(view.ClipStart, Is.EqualTo(start), "the same moment of the swing");
            AssertStrikes(view, look, armor, helmet);
            Assert.That(FrameAt(view, 0.61f), Is.EqualTo(HitFrame));
            AssertStrikes(view, look, armor, helmet);
        }

        [Test]
        public void GearWithClipPutOnInCast_CastsOn()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);
            Swing(view, "fireball", 0.6f);
            FrameAt(view, 0.3f);

            var armor = _rig.CreateGearFor(look);
            Wear(view, (UnitLayer.Armor, armor));
            int frame = FrameAt(view, 0.3f);

            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Cast)));
            Assert.That(view.Renderers[(int)UnitLayer.Armor].sprite, Is.SameAs(armor.SwingOf(SwingMotion.Cast)!.Frames[frame]));
        }

        [Test]
        public void WalkAfterImpact_EndsCast()
        {
            var view = CreateView(_rig.CreateCastingLook());
            Swing(view, "fireball", 0.4f);
            var step = new Vector2(0.4f, -0.2f);

            Move(view, step);
            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Cast)), "shoved before the impact");

            _now += 0.35f;
            Move(view, step);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk));
        }

        /// <summary>A view taken from the pool in the middle of a cast, for a unit that has no such clip.</summary>
        [Test]
        public void PooledView_NoMotionLeft()
        {
            var view = CreateView(_rig.CreateCastingLook());
            Swing(view, "fireball", 0.6f);
            FrameAt(view, 0.3f);

            var look = _rig.Config.FallbackLook;
            _factory.Apply(view, look, look.Tint);
            _animator.Begin(view, 1, Facing.Right, _now);
            FrameAt(view, 0.3f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
            Assert.That(look.Idle.Frames, Has.Member(view.Body.sprite));

            Swing(view, "fireball", 0.6f);
            FrameAt(view, 0.3f);
            Assert.That((view.Clip, view.Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Strike)));
            Assert.That(Strike(look).Clip.Frames, Has.Member(view.Body.sprite));
        }

        [Test]
        public void Cast_AllocatesNothing()
        {
            var look = _rig.CreateCastingLook();
            var view = CreateView(look);
            var gear = new WornGear[view.Renderers.Length];
            gear[(int)UnitLayer.Armor] = new WornGear(_rig.CreateGearFor(look), Color.white);
            _rig.Layers.Apply(view, gear);
            Swing(view, "fireball", 0.6f);

            Assert.That(() => { _animator.Animate(view, _now + 0.1f); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { _animator.Animate(view, _now + 0.5f); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// A clip of two blows shows one: up to the first's frame at the impact, then its last frame. The second deals no damage, so
        /// it is never seen.
        /// </summary>
        [Test]
        public void TwoHitFrames_ToTheFirst_ThenTheLastFrame()
        {
            var look = CreateDualLook();
            var view = CreateView(look);
            Swing(view, "slash", 0.4f);
            float frame = 1f / Strike(look).Clip.FramesPerSecond;

            var seen = new List<int>();
            for (float seconds = 0.001f; ; seconds += 0.01f)
            {
                int shown = FrameAt(view, seconds);
                if (view.Clip != UnitClip.Swing)
                {
                    Assert.That(seconds, Is.EqualTo(0.4f + 2f * frame).Within(0.02f), "both frames at the clip's rate");
                    break;
                }

                if (seen.Count == 0 || seen[^1] != shown)
                {
                    seen.Add(shown);
                }

                Assert.That(shown, seconds < 0.4f ? Is.LessThan(2) : Is.GreaterThanOrEqualTo(2), $"{seconds} s");
            }

            Assert.That(seen, Is.EqualTo(new[] { 0, 1, 2, 6 }));
        }

        /// <summary>The next hit of the same use goes on from the first blow to the second, then plays out.</summary>
        [Test]
        public void TwoHitFrames_NextHit_OnToTheSecond()
        {
            var view = CreateView(CreateDualLook());
            Swing(view, "slash", 0.4f);
            _now += 0.4f;

            _animator.Swing(view, startTick: 5, impactTick: 9, toTarget: Vector2.zero, secondsToImpact: 0.4f, elapsed: 0f, now: _now, SwingMotion.Strike, hitIndex: 1);

            Assert.That((FrameAt(view, 0f), FrameAt(view, 0.21f), FrameAt(view, 0.41f), FrameAt(view, 0.41f + 1f / 8f), FrameAt(view, 0.41f + 2f / 8f)), Is.EqualTo((2, 3, 4, 5, 6)));
        }

        /// <summary>
        /// The second blow of a use: the frames from the first blow's to its own share the time between the two evenly, however fast
        /// they come, and its frame shows at its impact.
        /// </summary>
        [Test]
        public void SecondBlow_ItsFrameAtItsImpact([Values(WeaponSet.OneHanded, WeaponSet.Dual, WeaponSet.TwoHanded)] WeaponSet set, [Values(0.1f, 0.2f, 0.3f, 0.7f)] float interval)
        {
            var look = ShippedBody(set);
            var swing = look.SwingOf(SwingMotion.Double)!;
            var (first, second) = (swing.HitFrames[0], swing.HitFrames[1]);
            var view = CreateView(look);
            Swing(view, "double_strike", 0.4f);
            Assert.That(view.Motion, Is.EqualTo(SwingMotion.Double), "precondition");
            Assert.That((FrameAt(view, 0.399f), FrameAt(view, 0.401f)), Is.EqualTo((first - 1, first)), "the first");
            _now += 0.4f;

            SwingAgain(view, "double_strike", interval, hitIndex: 1);

            float share = interval / (second - first);
            for (int frame = first; frame < second; frame++)
            {
                float start = share * (frame - first);
                Assert.That((FrameAt(view, start + 0.1f * share), FrameAt(view, start + 0.9f * share)), Is.EqualTo((frame, frame)), $"frame {frame}");
            }

            Assert.That(FrameAt(view, interval + 0.001f), Is.EqualTo(second), "the second");
            Assert.That(view.Body.sprite, Is.SameAs(swing.Clip.Frames[second]));
            Assert.That(FrameAt(view, interval + 1.1f / swing.Clip.FramesPerSecond), Is.EqualTo(second + 1), "played out");
        }

        /// <summary>The basic attack of a drawn pair of weapons: the main hand's blow, then the off hand's, each at its impact.</summary>
        [Test]
        public void PairsBasicAttack_BothBlowsShown()
        {
            var look = ShippedBody(WeaponSet.Dual);
            var strike = look.SwingOf(SwingMotion.Strike)!;
            Assert.That(strike.HitFrames, Has.Length.EqualTo(2), "precondition: two blows");
            var view = CreateView(look);

            Swing(view, "slash", 0.5f);
            Assert.That(FrameAt(view, 0.501f), Is.EqualTo(strike.HitFrames[0]));
            _now += 0.5f;
            SwingAgain(view, "slash", 0.3f, hitIndex: 1);

            Assert.That((FrameAt(view, 0.299f), FrameAt(view, 0.301f)), Is.EqualTo((strike.HitFrames[1] - 1, strike.HitFrames[1])));
            Assert.That(view.Body.sprite, Is.SameAs(strike.Clip.Frames[strike.HitFrames[1]]));
        }

        /// <summary>A view that never showed the first blow, seen a third of the way to the second.</summary>
        [Test]
        public void SecondBlow_FirstSeenOnItsWay()
        {
            var look = ShippedBody(WeaponSet.TwoHanded);
            var hitFrames = look.SwingOf(SwingMotion.Double)!.HitFrames;
            var view = CreateView(look);

            _animator.Swing(view, startTick: 5, impactTick: 8, toTarget: Vector2.zero, secondsToImpact: 0.3f, elapsed: 0.1f, _now, MotionOf("double_strike"), hitIndex: 1);

            Assert.That(FrameAt(view, 0f), Is.EqualTo(hitFrames[0] + 2), "seven frames in 0.3 s");
            Assert.That(FrameAt(view, 0.201f), Is.EqualTo(hitFrames[1]));
        }

        /// <summary>An upgraded Blade storm: the clip has one blow, so each hit holds it, then winds up to it again.</summary>
        [Test]
        public void MoreHitsThanBlows_WindUpToTheLastAgain([Values(1, 2)] int hitIndex)
        {
            var look = ShippedBody(WeaponSet.OneHanded);
            int hitFrame = look.SwingOf(SwingMotion.Spin)!.HitFrames.Single();
            var view = CreateView(look);

            SwingAgain(view, "blade_storm", 0.3f, hitIndex);

            Assert.That(view.Motion, Is.EqualTo(SwingMotion.Spin), "precondition");
            Assert.That(FrameAt(view, 0.9f * _rig.Config.HitHoldSeconds), Is.EqualTo(hitFrame), "held");
            Assert.That(FrameAt(view, _rig.Config.HitHoldSeconds + 0.01f), Is.Zero, "from the start");
            Assert.That((FrameAt(view, 0.299f), FrameAt(view, 0.301f)), Is.EqualTo((hitFrame - 1, hitFrame)));
        }

        /// <summary>A third hit on a clip of two blows winds up to the second alone: the first would be a blow that deals no damage.</summary>
        [Test]
        public void ThirdHitOfTwoBlows_FirstNotShownAgain()
        {
            var look = ShippedBody(WeaponSet.OneHanded);
            var hitFrames = look.SwingOf(SwingMotion.Double)!.HitFrames;
            var view = CreateView(look);

            SwingAgain(view, "double_strike", 0.3f, hitIndex: 2);

            var seen = new List<int>();
            for (float seconds = 0.001f; seconds < 0.31f; seconds += 0.005f)
            {
                int frame = FrameAt(view, seconds);
                if (seen.Count == 0 || seen[^1] != frame)
                {
                    seen.Add(frame);
                }
            }

            Assert.That(seen, Is.EqualTo(new[] { hitFrames[1], hitFrames[0] + 1, hitFrames[0] + 2, hitFrames[1] }));
        }

        /// <summary>Another weapon taken between the two blows: the new set's second blow at the same impact, or its strike.</summary>
        [Test]
        public void SetChangedBetweenTheBlows_ItsBlowAtTheSameImpact([Values(WeaponSet.TwoHanded, WeaponSet.Bow)] WeaponSet set)
        {
            var view = CreateView(ShippedBody(WeaponSet.OneHanded));
            SwingAgain(view, "double_strike", 0.3f, hitIndex: 1);
            FrameAt(view, 0.1f);

            var after = ShippedBody(set);
            _factory.Apply(view, after, after.Tint);

            var swing = after.SwingOf(set == WeaponSet.Bow ? SwingMotion.Strike : SwingMotion.Double)!;
            int hitFrame = swing.HitFrames[^1];
            Assert.That((FrameAt(view, 0.299f), FrameAt(view, 0.301f)), Is.EqualTo((hitFrame - 1, hitFrame)));
            Assert.That(view.Motion, Is.EqualTo(swing.Motion));
            Assert.That(view.Body.sprite, Is.SameAs(swing.Clip.Frames[hitFrame]));
        }

        /// <summary>
        /// The weapon changed in the middle of a swing for one of another set, whose clips have other lengths: the body and the gear
        /// show the new set's clip of the same motion from the same moment, its strike when it has no such motion.
        /// </summary>
        [TestCase("slash", true, SwingMotion.Strike)]
        [TestCase("fireball", true, SwingMotion.Cast)]
        [TestCase("fireball", false, SwingMotion.Strike)]
        public void SetChangedInSwing_NewSetFromTheSameMoment(string skill, bool hasCast, SwingMotion motion)
        {
            var before = _rig.CreateCastingLook();
            var view = CreateView(before);
            Wear(view, (UnitLayer.Armor, _rig.CreateGearFor(before)), (UnitLayer.MainHand, _rig.CreateGearFor(before)));
            Swing(view, skill, 0.6f);
            float start = view.ClipStart;
            FrameAt(view, 0.3f);

            var after = CreateDualLook();
            if (hasCast)
            {
                after.Swings.Add(_rig.CreateSwing(SwingMotion.Cast, 9, 5));
            }

            var (armor, weapon) = (_rig.CreateGearFor(after), _rig.CreateGearFor(after));
            _factory.Apply(view, after, after.Tint);
            Wear(view, (UnitLayer.Armor, armor), (UnitLayer.MainHand, weapon));

            var swing = after.SwingOf(motion)!;
            foreach (float seconds in new[] { 0.31f, 0.59f, 0.61f })
            {
                int frame = FrameAt(view, seconds);
                Assert.That((view.Clip, view.Motion, view.ClipStart), Is.EqualTo((UnitClip.Swing, motion, start)), $"{seconds} s");
                Assert.That(frame, seconds < 0.6f ? Is.LessThan(swing.HitFrames[0]) : Is.EqualTo(swing.HitFrames[0]), $"{seconds} s");
                Assert.That(view.Body.sprite, Is.SameAs(swing.Clip.Frames[frame]), "the body");
                Assert.That(view.Renderers[(int)UnitLayer.Armor].sprite, Is.SameAs(armor.SwingOf(motion)!.Frames[frame]), "the armor");
                Assert.That(view.Renderers[(int)UnitLayer.MainHand].sprite, Is.SameAs(weapon.SwingOf(motion)!.Frames[frame]), "the weapon");
            }
        }

        /// <summary>The seconds count from the impact, whenever the swing was first seen; then it stands idle.</summary>
        [Test]
        public void AfterASwing_StandsReady_ThenIdle([Values(0f, 0.3f)] float elapsed)
        {
            var look = CreateReadyLook();
            var view = CreateView(look);
            var armor = _rig.CreateGearFor(look);
            Wear(view, (UnitLayer.Armor, armor));
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.zero, secondsToImpact: 0.4f, elapsed, _now, SwingMotion.Strike, hitIndex: 0);
            float idleAt = 0.4f - elapsed + _rig.Config.ReadySeconds;

            AssertShows(view, 1f, UnitClip.Ready, look.Ready, armor.Ready);
            AssertShows(view, idleAt - 0.01f, UnitClip.Ready, look.Ready, armor.Ready);
            AssertShows(view, idleAt + 0.01f, UnitClip.Idle, look.Idle, armor.Idle);

            _now += idleAt;
            Move(view, Vector2.zero);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle), "a new tick doesn't bring it back");
        }

        [Test]
        public void Stance_Loops()
        {
            var look = CreateReadyLook();
            var view = CreateView(look);
            Swing(view, "slash", 0.1f);

            var seen = new HashSet<int>();
            for (float seconds = 1f; seconds < 1f + look.Ready.Frames.Length / look.Ready.FramesPerSecond; seconds += 0.02f)
            {
                seen.Add(FrameAt(view, seconds));
                Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), $"{seconds} s");
            }

            Assert.That(seen, Is.EquivalentTo(new[] { 0, 1, 2 }));
        }

        /// <summary>A walk interrupts the stance and doesn't start its seconds anew.</summary>
        [Test]
        public void WalkInTheStance_ComesBackToIt_UntilTheSameMoment()
        {
            var view = CreateView(CreateReadyLook());
            float start = _now;
            Swing(view, "slash", 0.4f);
            FrameAt(view, 1f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "precondition");

            _now = start + 2f;
            Move(view, new Vector2(0.4f, -0.2f));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk));

            _now = start + 3f;
            Move(view, Vector2.zero);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "back to the stance");

            _now = start;
            FrameAt(view, 0.4f + _rig.Config.ReadySeconds - 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready));
            FrameAt(view, 0.4f + _rig.Config.ReadySeconds + 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        [Test]
        public void WalkPastTheStance_StandsIdle()
        {
            var view = CreateView(CreateReadyLook());
            Swing(view, "slash", 0.4f);
            _now += 0.5f;
            Move(view, new Vector2(0.4f, -0.2f));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "precondition");

            _now += _rig.Config.ReadySeconds;
            Move(view, Vector2.zero);

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        [Test]
        public void SecondSwing_CountsFromItsOwnImpact()
        {
            var view = CreateView(CreateReadyLook());
            Swing(view, "slash", 0.4f);
            FrameAt(view, 3f);
            _now += 3f;

            _animator.Swing(view, startTick: 31, impactTick: 35, toTarget: Vector2.zero, secondsToImpact: 0.4f, elapsed: 0f, _now, SwingMotion.Strike, hitIndex: 0);

            FrameAt(view, 0.4f + _rig.Config.ReadySeconds - 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready));
            FrameAt(view, 0.4f + _rig.Config.ReadySeconds + 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>A charge that ends without a blow interrupts the stance as a walk does.</summary>
        [Test]
        public void ChargeInTheStance_ComesBackToIt_UntilTheSameMoment()
        {
            var view = CreateView(CreateReadyLook());
            float start = _now;
            Swing(view, "slash", 0.4f);
            FrameAt(view, 1f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "precondition");

            _now = start + 2f;
            _animator.Charge(view, Vector2.left, _now);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "precondition: it runs");

            _now = start + 3f;
            Move(view, Vector2.zero);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "back to the stance");

            _now = start;
            AssertReadyUntil(view, 0.4f + _rig.Config.ReadySeconds);
        }

        /// <summary>A use of two hits: the time counts from the second's impact, or from the cancel that broke the second off.</summary>
        [Test]
        public void SecondHit_StanceCountsFromIt([Values] bool isBrokenOff)
        {
            var view = CreateView(CreateReadyLook());
            Swing(view, "slash", 0.4f);
            _now += 0.4f;
            SwingAgain(view, "slash", 1f, hitIndex: 1);
            float from = 1f;
            if (isBrokenOff)
            {
                from = 0.5f;
                _animator.Cancel(view, _now + from);
            }

            AssertReadyUntil(view, from + _rig.Config.ReadySeconds);
        }

        /// <summary>Far from its impact, so that the two moments can't be taken for each other.</summary>
        [Test]
        public void CancelledSwing_StandsReady_FromItsCancel()
        {
            var look = CreateReadyLook();
            var view = CreateView(look);
            Swing(view, "fireball", 2f);
            FrameAt(view, 0.5f);

            _animator.Cancel(view, _now + 0.5f);

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready));
            FrameAt(view, 0.5f + _rig.Config.ReadySeconds - 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready));
            FrameAt(view, 0.5f + _rig.Config.ReadySeconds + 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>The stance's first frame is held whatever the view's phase; free again, it breathes on in it until its seconds are over.</summary>
        [Test]
        public void BrokenSwing_FreezesTheStancesFirstFrame()
        {
            var look = CreateReadyLook();
            // The golden ratio's step past one half: not the first frame.
            var view = CreateView(look, 1);
            int phased = (int)(view.Phase * look.Ready.Frames.Length);
            Assert.That(phased, Is.GreaterThan(0), "precondition");
            float round = look.Ready.Frames.Length / look.Ready.FramesPerSecond;
            Assert.That(round, Is.LessThan(_rig.Config.ReadySeconds), "precondition: free within the stance");
            Swing(view, "slash", 0.4f);
            FrameAt(view, 0.2f);
            _now += 0.2f;

            _animator.Break(view, _now);
            _animator.Freeze(view, true, _now);

            Assert.That((FrameAt(view, 0f), view.Clip), Is.EqualTo((0, UnitClip.Ready)));
            Assert.That(view.Body.sprite, Is.SameAs(look.Ready.Frames[0]));
            Assert.That((FrameAt(view, 0.4f * round), view.Clip), Is.EqualTo((0, UnitClip.Ready)), "still");

            _now += round;
            _animator.Freeze(view, false, _now);
            Assert.That((FrameAt(view, 0.01f), view.Clip), Is.EqualTo((phased, UnitClip.Ready)), "free");
            FrameAt(view, _rig.Config.ReadySeconds - round + 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle), "from the moment it was broken off");
        }

        /// <summary>Stunned while it stands ready: the frame stays for the whole stun, past the stance's end too.</summary>
        [Test]
        public void FrozenInTheStance_HoldsItsFrame_ThenIdle()
        {
            var view = CreateView(CreateReadyLook());
            Swing(view, "slash", 0.1f);
            _now += 3f;
            int held = FrameAt(view, 0f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "precondition");

            _animator.Freeze(view, true, _now);
            Assert.That((FrameAt(view, 5f), view.Clip), Is.EqualTo((held, UnitClip.Ready)));

            _now += 5f;
            _animator.Freeze(view, false, _now);
            FrameAt(view, 0f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>Never a mix: the body or one worn piece without the stance, and the whole figure stands idle.</summary>
        [Test]
        public void StanceMissing_WholeFigureStandsIdle([Values] bool isBodysMissing)
        {
            var look = CreateReadyLook();
            var armor = _rig.CreateGearFor(look);
            var helmet = _rig.CreateGearFor(look);
            if (isBodysMissing)
            {
                look.Ready = new SpriteClip();
            }
            else
            {
                helmet.Ready = new SpriteClip();
            }

            var view = CreateView(look);
            Wear(view, (UnitLayer.Armor, armor), (UnitLayer.Helmet, helmet));
            Swing(view, "slash", 0.4f);

            AssertShows(view, 1f, UnitClip.Idle, look.Idle, armor.Idle);
            _now += 1f;
            Move(view, Vector2.zero);
            AssertShows(view, 0f, UnitClip.Idle, look.Idle, armor.Idle);
            Assert.That(helmet.Idle.Frames, Has.Member(view.Renderers[(int)UnitLayer.Helmet].sprite));
        }

        /// <summary>Another weapon taken while it stands ready: the new set's stance from the same moment, up to the same end.</summary>
        [Test]
        public void SetChangedInTheStance_NewSetsStance()
        {
            var before = CreateReadyLook();
            var view = CreateView(before);
            Wear(view, (UnitLayer.MainHand, _rig.CreateGearFor(before)));
            Swing(view, "slash", 0.4f);
            FrameAt(view, 1f);
            float start = view.ClipStart;

            var after = CreateDualLook();
            after.Ready = _rig.CreateClip(5);
            var weapon = _rig.CreateGearFor(after);
            _factory.Apply(view, after, after.Tint);
            Wear(view, (UnitLayer.MainHand, weapon));

            AssertShows(view, 1f, UnitClip.Ready, after.Ready, weapon.Ready, UnitLayer.MainHand);
            Assert.That(view.ClipStart, Is.EqualTo(start), "the same moment");
            FrameAt(view, 0.4f + _rig.Config.ReadySeconds - 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready));
            FrameAt(view, 0.4f + _rig.Config.ReadySeconds + 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>A piece without the stance put on in it, by a stunned one too: the whole figure stands idle at once.</summary>
        [Test]
        public void GearWithoutStancePutOnInIt_WholeFigureStandsIdle([Values] bool isStunned)
        {
            var look = CreateReadyLook();
            var view = CreateView(look);
            Swing(view, "slash", 0.4f);
            if (isStunned)
            {
                _animator.Break(view, _now);
            }

            FrameAt(view, 1f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "precondition");

            var armor = _rig.CreateGearFor(look);
            armor.Ready = new SpriteClip();
            Wear(view, (UnitLayer.Armor, armor));

            AssertShows(view, 1f, UnitClip.Idle, look.Idle, armor.Idle);
            if (isStunned)
            {
                Assert.That((FrameAt(view, 1f), FrameAt(view, 3f)), Is.EqualTo((0, 0)), "held");
            }
        }

        /// <summary>A view released in the stance and taken again, as for a character that got up, doesn't go on with it.</summary>
        [Test]
        public void ViewTakenAgain_StandsIdle()
        {
            var view = CreateView(CreateReadyLook());
            Swing(view, "slash", 0.4f);
            _now += 1f;
            FrameAt(view, 0f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "precondition");

            _animator.Begin(view, 0, Facing.Right, _now);

            FrameAt(view, 0f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
            Move(view, Vector2.zero);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        [Test]
        public void Stance_AllocatesNothing()
        {
            var look = CreateReadyLook();
            var view = CreateView(look);
            Wear(view, (UnitLayer.Armor, _rig.CreateGearFor(look)));
            Swing(view, "slash", 0.4f);

            Assert.That(() => { _animator.Animate(view, _now + 1f); }, Is.Not.AllocatingGCMemory());
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready), "precondition");
            Assert.That(() => { _animator.Move(view, Vector2.zero, ScreenTile, _now + 1.1f); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { _animator.Animate(view, _now + 5f); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>From its first frame whatever the view's phase, each frame on the body and the gear, then back to what it stood in.</summary>
        [Test]
        public void Block_PlaysOnce_ThenStandsAsBefore([Values] bool isReady)
        {
            var look = CreateBlockLook();
            var view = CreateView(look, index: 1);
            var shield = _rig.CreateGearFor(look);
            Wear(view, (UnitLayer.OffHand, shield));
            if (isReady)
            {
                Swing(view, "slash", 0.1f);
                _now += 2f;
            }

            FrameAt(view, 0f);
            var standing = isReady ? UnitClip.Ready : UnitClip.Idle;
            Assert.That(view.Clip, Is.EqualTo(standing), "precondition");

            _animator.Block(view, _now);

            Assert.That((view.Clip, view.Body.sprite), Is.EqualTo((UnitClip.Block, look.Block.Frames[0])), "shown at once");
            float frame = 1f / look.Block.FramesPerSecond;
            for (int i = 0; i < look.Block.Frames.Length; i++)
            {
                AssertShows(view, (i + 0.5f) * frame, UnitClip.Block, look.Block, shield.Block, UnitLayer.OffHand);
                Assert.That(view.Frame, Is.EqualTo(i));
            }

            AssertShows(view, (look.Block.Frames.Length + 0.1f) * frame, standing, isReady ? look.Ready : look.Idle, isReady ? shield.Ready : shield.Idle, UnitLayer.OffHand);
        }

        [Test]
        public void BlockAgain_StartsAnew()
        {
            var look = CreateBlockLook();
            var view = CreateView(look);
            _animator.Block(view, _now);
            float late = (look.Block.Frames.Length - 0.5f) / look.Block.FramesPerSecond;
            Assert.That(FrameAt(view, late), Is.EqualTo(look.Block.Frames.Length - 1), "precondition");

            _animator.Block(view, _now + late);

            Assert.That((view.Clip, view.Frame), Is.EqualTo((UnitClip.Block, 0)));
        }

        /// <summary>A swing and its tail, a walk and a fall go on.</summary>
        [Test]
        public void Block_OnlyWhileItStands([Values(UnitClip.Swing, UnitClip.Walk, UnitClip.Die)] UnitClip clip, [Values(0.1f, 0.45f)] float seconds)
        {
            var view = CreateView(CreateBlockLook());
            switch (clip)
            {
                case UnitClip.Swing:
                    Swing(view, "slash", 0.4f);
                    break;
                case UnitClip.Walk:
                    Move(view, new Vector2(0.2f, -0.1f));
                    break;
                default:
                    _animator.Fall(view, _now);
                    break;
            }

            int frame = FrameAt(view, seconds);
            Assert.That(view.Clip, Is.EqualTo(clip), "precondition");

            _animator.Block(view, _now + seconds);

            Assert.That((view.Clip, FrameAt(view, seconds)), Is.EqualTo((clip, frame)));
        }

        /// <summary>At once, not as a swing that holds up to its impact.</summary>
        [Test]
        public void Move_PastTheThreshold_CutsTheBlockOff()
        {
            var view = CreateView(CreateBlockLook());
            _animator.Block(view, _now);

            Move(view, new Vector2(-0.2f, -0.1f));

            Assert.That((view.Clip, view.Facing), Is.EqualTo((UnitClip.Walk, Facing.Left)));
        }

        [Test]
        public void SwingOrFall_CutsTheBlockOff([Values] bool isSwing)
        {
            var view = CreateView(CreateBlockLook());
            _animator.Block(view, _now);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Block), "precondition");

            if (isSwing)
            {
                Swing(view, "slash", 0.4f);
            }
            else
            {
                _animator.Fall(view, _now);
            }

            Assert.That((view.Clip, FrameAt(view, 0f)), Is.EqualTo((isSwing ? UnitClip.Swing : UnitClip.Die, 0)));
        }

        /// <summary>A jostle below the threshold, or none at all.</summary>
        [Test]
        public void Move_BelowTheThreshold_KeepsTheBlock([Values(0f, -0.9f)] float share)
        {
            var view = CreateView(CreateBlockLook());
            _animator.Block(view, _now);

            Move(view, new Vector2(share * _rig.Config.MoveThreshold, 0f));

            Assert.That((view.Clip, view.Facing, FrameAt(view, 0f)), Is.EqualTo((UnitClip.Block, Facing.Right, 1)), "a tick on, at 12 frames a second");
        }

        [Test]
        public void Freeze_HoldsTheBlock_ThenItPlaysOn()
        {
            var look = CreateBlockLook();
            var view = CreateView(look);
            _animator.Block(view, _now);
            float frame = 1f / look.Block.FramesPerSecond;

            _animator.Freeze(view, true, _now + 1.5f * frame);
            Assert.That((FrameAt(view, 1.5f * frame), FrameAt(view, 9f)), Is.EqualTo((1, 1)), "held");
            _animator.Freeze(view, false, _now + 10f);

            Assert.That((FrameAt(view, 10f), FrameAt(view, 10f + frame)), Is.EqualTo((1, 2)));
            FrameAt(view, 10f + (2f * frame));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>The tick that stuns it may bring a blocked hit too: it stands still.</summary>
        [Test]
        public void Block_WhileFrozen_Stands()
        {
            var view = CreateView(CreateBlockLook());
            int frame = FrameAt(view, 0f);
            _animator.Freeze(view, true, _now);

            _animator.Block(view, _now);

            Assert.That((view.Clip, FrameAt(view, 0.1f)), Is.EqualTo((UnitClip.Idle, frame)));
        }

        /// <summary>The body, or any one piece it shows, without the clip: the whole figure stands on.</summary>
        [Test]
        public void BlockMissing_WholeFigureStands([Values] bool isBodysMissing)
        {
            var look = CreateBlockLook();
            var armor = _rig.CreateGearFor(look);
            var helmet = _rig.CreateGearFor(look);
            if (isBodysMissing)
            {
                look.Block = new SpriteClip();
            }
            else
            {
                helmet.Block = new SpriteClip();
            }

            var view = CreateView(look);
            Wear(view, (UnitLayer.Armor, armor), (UnitLayer.Helmet, helmet));

            _animator.Block(view, _now);

            AssertShows(view, 0.1f, UnitClip.Idle, look.Idle, armor.Idle);
            Assert.That(helmet.Idle.Frames, Has.Member(view.Renderers[(int)UnitLayer.Helmet].sprite));
        }

        /// <summary>A piece without the clip put on in the middle of the move ends it.</summary>
        [Test]
        public void GearWithoutBlockPutOnInIt_WholeFigureStands()
        {
            var look = CreateBlockLook();
            var view = CreateView(look);
            _animator.Block(view, _now);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Block), "precondition");
            var armor = _rig.CreateGearFor(look);
            armor.Block = new SpriteClip();

            Wear(view, (UnitLayer.Armor, armor));

            AssertShows(view, 0.1f, UnitClip.Idle, look.Idle, armor.Idle);
        }

        /// <summary>Several blocked hits in one tick start one move: what the first one drew is not written again.</summary>
        [Test]
        public void BlockTwiceAtOnce_DrawnOnce()
        {
            var view = CreateView(CreateBlockLook());
            _animator.Block(view, _now);
            Assert.That((view.Clip, view.Frame), Is.EqualTo((UnitClip.Block, 0)), "precondition");
            view.Body.sprite = null;

            _animator.Block(view, _now);

            Assert.That(view.Body.sprite == null, Is.True);
        }

        [Test]
        public void Block_AllocatesNothing()
        {
            var look = CreateBlockLook();
            var view = CreateView(look);
            Wear(view, (UnitLayer.Armor, _rig.CreateGearFor(look)));

            Assert.That(() => { _animator.Block(view, _now); }, Is.Not.AllocatingGCMemory());
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Block), "precondition");
            Assert.That(() => { _animator.Move(view, Vector2.zero, ScreenTile, _now + 0.1f); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { _animator.Animate(view, _now + 5f); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>A unit at a fifth of the speed: both thresholds are a fifth, and so is the walk's rate; it stands at the clip's own.</summary>
        [Test]
        public void SlowPace_ThresholdsAndWalkScale()
        {
            const float pace = 0.2f;
            var view = CreateView(0);
            float start = _rig.Config.MoveThreshold * pace;
            float stop = _rig.Config.StopThreshold * pace;

            MoveAt(-start * 0.9f);
            Assert.That((view.Clip, view.Facing), Is.EqualTo((UnitClip.Idle, Facing.Right)));
            MoveAt(-start * 1.1f);
            Assert.That((view.Clip, view.Facing, view.ClipSpeed), Is.EqualTo((UnitClip.Walk, Facing.Left, pace)));
            MoveAt(-stop * 1.1f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk));
            MoveAt(-stop * 0.9f);
            Assert.That((view.Clip, view.ClipSpeed), Is.EqualTo((UnitClip.Idle, 1f)));

            void MoveAt(float right)
            {
                _now += 0.1f;
                _animator.Move(view, new Vector2(right, 0f), ScreenTile, _now, pace);
            }
        }

        /// <summary>A view styled for the fallback look and begun for an entity index at the current time.</summary>
        private UnitView CreateView(int index)
        {
            var view = _factory.Create();
            _factory.Apply(view, _rig.Config.FallbackLook, _rig.Config.FallbackLook.Tint);
            _animator.Begin(view, index, Facing.Right, _now);
            return view;
        }

        private UnitView CreateView(BodyLook look, int index = 0)
        {
            var view = _factory.Create();
            _factory.Apply(view, look, look.Tint);
            _animator.Begin(view, index, Facing.Right, _now);
            return view;
        }

        /// <summary>A body with a fight stance of its own.</summary>
        private BodyLook CreateReadyLook()
        {
            var look = _rig.CreateCastingLook();
            look.Ready = _rig.CreateClip(3);
            return look;
        }

        /// <summary>A body that holds a shield: a fight stance and the shield's move, at the shipped rate.</summary>
        private BodyLook CreateBlockLook()
        {
            var look = CreateReadyLook();
            look.Block = _rig.CreateClip(3, 12f);
            return look;
        }

        /// <summary>A body whose strike is two blows, one with each hand.</summary>
        private BodyLook CreateDualLook()
        {
            return new BodyLook
            {
                Idle = _rig.CreateClip(3),
                Walk = _rig.CreateClip(5),
                Die = _rig.CreateClip(4),
                Swings = { _rig.CreateSwing(SwingMotion.Strike, 7, 2, 4) },
            };
        }

        /// <summary>A swing of a shipped skill that starts now, in the motion its asset names.</summary>
        private void Swing(UnitView view, string skill, float secondsToImpact)
        {
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.zero, secondsToImpact, elapsed: 0f, _now, MotionOf(skill), hitIndex: 0);
        }

        /// <summary>A later hit of the use that <see cref="Swing"/> began, from the tick the hit before it landed in.</summary>
        private void SwingAgain(UnitView view, string skill, float secondsToImpact, int hitIndex)
        {
            _animator.Swing(view, startTick: 5, impactTick: 9, toTarget: Vector2.zero, secondsToImpact, elapsed: 0f, _now, MotionOf(skill), hitIndex);
        }

        /// <summary>It stands ready until so many seconds from now, then idle.</summary>
        private void AssertReadyUntil(UnitView view, float seconds)
        {
            FrameAt(view, seconds - 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Ready));
            FrameAt(view, seconds + 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        private BodyLook ShippedBody(WeaponSet set) => _rig.Assets.Appearance!.MaleBody.Of(set)!;

        private SwingMotion MotionOf(string skill) => _rig.Assets.Motion(new ContentId(skill));

        /// <summary>Shows these pieces on a view and nothing else.</summary>
        private void Wear(UnitView view, params (UnitLayer Layer, GearClips Clips)[] pieces)
        {
            var gear = new WornGear[view.Renderers.Length];
            foreach (var (layer, clips) in pieces)
            {
                gear[(int)layer] = new WornGear(clips, Color.white);
            }

            _rig.Layers.Apply(view, gear);
        }

        /// <summary>The body, the armor and the helmet show the same frame of their strikes.</summary>
        private void AssertStrikes(UnitView view, BodyLook look, GearClips armor, GearClips helmet)
        {
            Assert.That(view.Body.sprite, Is.SameAs(Strike(look).Clip.Frames[view.Frame]), "the body");
            Assert.That(view.Renderers[(int)UnitLayer.Armor].sprite, Is.SameAs(armor.SwingOf(SwingMotion.Strike)!.Frames[view.Frame]), "the armor");
            Assert.That(view.Renderers[(int)UnitLayer.Helmet].sprite, Is.SameAs(helmet.SwingOf(SwingMotion.Strike)!.Frames[view.Frame]), "the helmet");
        }

        /// <summary>So many seconds from now the view plays the clip, the body and a layer the same frame of theirs.</summary>
        private void AssertShows(UnitView view, float seconds, UnitClip clip, SpriteClip body, SpriteClip gear, UnitLayer layer = UnitLayer.Armor)
        {
            int frame = FrameAt(view, seconds);
            Assert.That(view.Clip, Is.EqualTo(clip), $"{seconds} s");
            Assert.That(view.Body.sprite, Is.SameAs(body.Frames[frame]), $"the body, {seconds} s");
            Assert.That(view.Renderers[(int)layer].sprite, Is.SameAs(gear.Frames[frame]), $"{layer}, {seconds} s");
        }

        private int HitFrame => Strike(_rig.Config.FallbackLook).HitFrames[0];

        private int CastHitFrame => Cast(_rig.CreateCastingLook()).HitFrames[0];

        private SwingClip Strike(BodyLook look) => look.SwingOf(SwingMotion.Strike)!;

        private SwingClip Cast(BodyLook look) => look.SwingOf(SwingMotion.Cast)!;

        /// <summary>The frame the view shows so many seconds from now.</summary>
        private int FrameAt(UnitView view, float seconds)
        {
            _animator.Animate(view, _now + seconds);
            return view.Frame;
        }

        /// <summary>One new tick that moved the view by <paramref name="step"/>.</summary>
        private void Move(UnitView view, Vector2 step)
        {
            _now += 0.1f;
            _animator.Move(view, step, ScreenTile, _now);
        }
    }
}
