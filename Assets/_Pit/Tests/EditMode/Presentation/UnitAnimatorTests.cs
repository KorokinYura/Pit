using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools;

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
            _factory = new UnitViewFactory(_rig.Scene, _rig.Config, new IsoProjection(_rig.Scene), _rig.SortedSpriteMaterial);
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
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: new Vector2(-0.3f, 0.15f), secondsToImpact: 0.4f, elapsed: 0f, now: _now);
            Assert.That(view.Facing, Is.EqualTo(Facing.Left), "precondition: faces the target");
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Attack));

            // Pushed down and to the right, well past the walk threshold.
            Move(view, new Vector2(0.4f, -0.2f));

            Assert.That(view.Facing, Is.EqualTo(Facing.Left));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Attack));
        }

        [Test]
        public void Move_AfterTheImpact_EndsTheAttack_WalksAndTurns()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: new Vector2(-0.3f, 0.15f), secondsToImpact: 0.4f, elapsed: 0f, now: _now);
            Assert.That(view.Facing, Is.EqualTo(Facing.Left), "precondition: faces the target");
            _now += 0.45f;
            _animator.Animate(view, _now);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Attack), "precondition: the clip's tail after the impact still plays");

            // Down and to the right, past the walk threshold.
            Move(view, new Vector2(0.4f, -0.2f));

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "no gliding on the attack clip's tail");
            Assert.That(view.Facing, Is.EqualTo(Facing.Right));
        }

        [Test]
        public void Move_AfterTheImpact_BelowTheStartThreshold_KeepsTheAttack()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: new Vector2(-0.3f, 0.15f), secondsToImpact: 0.4f, elapsed: 0f, now: _now);
            _now += 0.35f;
            float between = (_rig.Config.MoveThreshold + _rig.Config.StopThreshold) / 2f;

            Move(view, new Vector2(1f, -0.5f).normalized * between);

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Attack), "a nudge below the start threshold is no walk");
            Assert.That(view.Facing, Is.EqualTo(Facing.Left));
        }

        /// <summary>A swing that starts in the tick the one before it lands is the next hit of the same use.</summary>
        [Test]
        public void Swing_FromTheImpactBefore_HoldsTheHitFrame()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now);
            _now += 0.4f;

            _animator.Swing(view, startTick: 5, impactTick: 8, toTarget: Vector2.right, secondsToImpact: 0.3f, elapsed: 0f, now: _now);

            Assert.That(FrameAt(view, 0f), Is.EqualTo(HitFrame));
            Assert.That(FrameAt(view, 0.15f), Is.Zero, "winds up again");
            Assert.That(FrameAt(view, 0.31f), Is.EqualTo(HitFrame));
        }

        /// <summary>A push in the landing tick ends the first hit's clip, but not the use.</summary>
        [Test]
        public void Swing_FromTheImpactBefore_PushedThere_HoldsTheHitFrame()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 2, toTarget: Vector2.right, secondsToImpact: 0.1f, elapsed: 0f, now: _now);
            _now += 0.01f;
            Move(view, new Vector2(0.4f, -0.2f));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "precondition: pushed out of the clip");

            _animator.Swing(view, startTick: 2, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.3f, elapsed: 0f, now: _now);

            Assert.That(FrameAt(view, 0f), Is.EqualTo(HitFrame));
        }

        /// <summary>A cancelled swing never landed, so one that starts where it would have is a use of its own.</summary>
        [Test]
        public void Swing_FromACancelledImpact_WindsUpAtOnce()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now);
            _animator.Cancel(view, _now);

            _animator.Swing(view, startTick: 5, impactTick: 8, toTarget: Vector2.right, secondsToImpact: 0.3f, elapsed: 0f, now: _now);

            Assert.That(FrameAt(view, 0f), Is.Zero);
        }

        /// <summary>A new use of a skill starts a tick after the last one landed at the earliest: no next hit, nothing is held.</summary>
        [Test]
        public void Swing_ATickAfterTheImpactBefore_WindsUpAtOnce()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now);
            _now += 0.5f;

            _animator.Swing(view, startTick: 6, impactTick: 10, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now);

            Assert.That(FrameAt(view, 0f), Is.Zero);
        }

        /// <summary>Stunned right after its blow landed: that clip is held too, and its end comes after the stun.</summary>
        [Test]
        public void Freeze_AfterTheImpact_HoldsTheAttack_ThenPlaysItOut()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 2, toTarget: Vector2.right, secondsToImpact: 0.1f, elapsed: 0f, now: _now);
            _now += 0.1f;

            _animator.Freeze(view, true, _now);
            Assert.That(FrameAt(view, 0f), Is.EqualTo(HitFrame));
            Assert.That((FrameAt(view, 3f), view.Clip), Is.EqualTo((HitFrame, UnitClip.Attack)));

            _now += 3f;
            _animator.Freeze(view, false, _now);
            Assert.That((FrameAt(view, 0f), view.Clip), Is.EqualTo((HitFrame, UnitClip.Attack)));
            FrameAt(view, 2f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle), "played out");
        }

        /// <summary>Units whose swings end together don't breathe in step: only a stunned one stands in the first frame, while the stun lasts.</summary>
        [Test]
        public void SwingEndedEarly_KeepsTheIdlesPhase_AfterAStunToo([Values] bool isStunned)
        {
            // The golden ratio's step past one half: not the first frame.
            var view = CreateView(1);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: Vector2.right, secondsToImpact: 0.4f, elapsed: 0f, now: _now);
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
            _animator.Swing(view, startTick: 1, impactTick: 2, toTarget: Vector2.left, secondsToImpact: 0.1f, elapsed: 0f, now: _now);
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

        /// <summary>A view styled for the fallback look and begun for an entity index at the current time.</summary>
        private UnitView CreateView(int index)
        {
            var view = _factory.Create();
            _factory.Apply(view, _rig.Config.FallbackLook, _rig.Config.FallbackLook.Tint);
            _animator.Begin(view, index, Facing.Right, _now);
            return view;
        }

        private int HitFrame => _rig.Config.FallbackLook.AttackHitFrame;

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
