using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation.Units;
using Pit.Tests.Support;
using UnityEngine;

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
            _factory = new UnitViewFactory(_rig.Scene, _rig.Config);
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
        public void MirrorOnlyFlip_KeepsTheWrittenFrame()
        {
            var view = CreateView(0);
            Move(view, new Vector2(0.2f, -0.1f));
            _animator.Animate(view, _now);
            var sprite = view.Body.sprite;
            int frame = view.Frame;
            Assert.That(frame, Is.GreaterThanOrEqualTo(0), "precondition: a frame is written");

            Move(view, new Vector2(-0.2f, -0.1f));

            Assert.That(view.Facing, Is.EqualTo(Facing.FrontLeft));
            Assert.That(view.Layers.localScale.x, Is.EqualTo(-1f));
            Assert.That(view.Frame, Is.EqualTo(frame), "a mirror-only turn needs no new sprite");
            Assert.That(view.Body.sprite, Is.SameAs(sprite));

            Move(view, new Vector2(-0.2f, 0.1f));

            Assert.That(view.Facing, Is.EqualTo(Facing.BackLeft));
            Assert.That(view.Frame, Is.EqualTo(-1), "a turn to the back writes the back frame");
            _animator.Animate(view, _now);
            Assert.That(_rig.Config.FallbackLook.Walk.Back, Has.Member(view.Body.sprite));
        }

        [Test]
        public void Move_WhileAttacking_NeitherTurnsNorSwitchesTheClip()
        {
            var view = CreateView(0);
            _animator.Swing(view, startTick: 1, impactTick: 5, toTarget: new Vector2(-0.3f, 0.15f), secondsToImpact: 0.4f, elapsed: 0f, now: _now);
            Assert.That(view.Facing, Is.EqualTo(Facing.BackLeft), "precondition: faces the target");
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Attack));

            // Pushed down and to the right, well past the walk threshold.
            Move(view, new Vector2(0.4f, -0.2f));

            Assert.That(view.Facing, Is.EqualTo(Facing.BackLeft));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Attack));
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
            Assert.That(sprites, Is.EquivalentTo(_rig.Config.FallbackLook.Idle.Front), "units that appear together show different idle frames");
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
            _factory.Apply(view, _rig.Config.FallbackLook);
            _animator.Begin(view, index, _now);
            return view;
        }

        /// <summary>One new tick that moved the view by <paramref name="step"/>.</summary>
        private void Move(UnitView view, Vector2 step)
        {
            _now += 0.1f;
            _animator.Move(view, step, ScreenTile, _now);
        }
    }
}
