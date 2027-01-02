using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Hits;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The shield's move at a blocked hit and the two swords' at a parried one, beside all else a hit shows: a hero with a sword
    /// and a shield in the watched field, drawn with the shipped looks, and a rat to its right on the screen.
    /// </summary>
    public sealed class BlockMovesTests
    {
        private const float Step = 0.01f;
        private const float TickSeconds = 0.1f;

        private readonly float2 _heroPlace = new float2(6.5f, 6.5f);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private FlashMaterials _materials = null!;
        private BlockMoves _moves = null!;
        private HitReactions _reactions = null!;
        private HitEffects _effects = null!;
        private HitNumbers _numbers = null!;
        private Entity _hero;
        private Entity _group;
        private Entity _rat;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            _sim = new SimTestWorld(new StunContent().Add(new TestContent().Create()), decisions: false);
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _materials = new FlashMaterials(_rig.Config, _rig.Destroyer);
            var ways = new HitWays(_frame.Units, _frame.Projection);
            _moves = new BlockMoves(_frame.Events, _frame.Units, _rig.Animator);
            _reactions = new HitReactions(_frame.Events, _frame.Units, ways, _rig.CreateUnitViewFactory(_frame.Projection), _materials, _rig.Scene, _rig.Config);
            _effects = new HitEffects(_frame.Events, _frame.Watched, _frame.Units, ways, _rig.Looks, _rig.Assets, _frame.Projection, _rig.Waters, _rig.Scene, _rig.Config, _rig.SortedSpriteMaterial, _rig.Destroyer);
            _numbers = new HitNumbers(_frame.Events, _frame.Watched, _frame.Units, _frame.Projection, _rig.Scene, _rig.Config, TestSettings.Make(), new PixelTextFactory(_rig.Config), _rig.Destroyer);
            _hero = _sim.Hire("hero", "warrior");
            _sim.Equip(_hero, "iron_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "wooden_shield", default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _sim.Teleport(_hero, _heroPlace);
            _rat = _sim.SpawnEnemy("rat", "field", _heroPlace + new float2(2f, 0f));
            _sim.Tick();
            Draw(1f);
            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).Facing), Is.EqualTo((UnitClip.Idle, Facing.Right)), "precondition");
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _numbers?.Dispose();
            _effects?.Dispose();
            _materials?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _numbers = null!;
            _effects = null!;
            _materials = null!;
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void StoppedHit_MovesOnce_ThenItStands([Values] bool isParried)
        {
            HoldTwoSwordsIf(isParried);
            var block = _rig.ShippedBodyOf(_sim, _hero, isParried ? WeaponSet.Dual : WeaponSet.OneHanded).Block;
            Assert.That(block.Frames, Is.Not.Empty, "precondition: the set has the clip");

            TakeHit(_hero, isBlocked: !isParried, isParried: isParried);
            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).Body.sprite), Is.EqualTo((UnitClip.Block, block.Frames[0])));
            AssertStopped(isParried);

            Draw(block.Frames.Length / block.FramesPerSecond + Step);
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Idle));
        }

        [Test]
        public void PlainHit_NoMove()
        {
            TakeHit(_hero, isBlocked: false);

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(1), "precondition");
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>It is hit in the middle of its swing: the swing plays on, the word and the sparks alone tell.</summary>
        [Test]
        public void StoppedWhileSwinging_WordAndSparksOnly([Values] bool isParried)
        {
            HoldTwoSwordsIf(isParried);
            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(_hero, new Swing { SkillId = new ContentId("slash"), Target = _rat, StartTick = tick, ImpactTick = tick + 6 });
            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, true);
            Draw(TickSeconds);
            float start = ViewOf(_hero).ClipStart;
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Swing), "precondition");

            TakeHit(_hero, isBlocked: !isParried, isParried: isParried);

            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).ClipStart), Is.EqualTo((UnitClip.Swing, start)));
            AssertStopped(isParried);
        }

        [Test]
        public void StoppedWhileWalking_WordAndSparksOnly([Values] bool isParried)
        {
            HoldTwoSwordsIf(isParried);
            _sim.OrderMove(_hero, _heroPlace + new float2(0f, -4f));
            _sim.Tick(3);
            Draw(TickSeconds);
            _sim.Tick();
            Draw(TickSeconds);
            float start = ViewOf(_hero).ClipStart;
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Walk), "precondition");

            TakeHit(_hero, isBlocked: !isParried, isParried: isParried);

            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).ClipStart), Is.EqualTo((UnitClip.Walk, start)));
            AssertStopped(isParried);
        }

        [Test]
        public void StepsOff_BlockCutOffAtOnce()
        {
            TakeHit(_hero, isBlocked: true);
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Block), "precondition");

            _sim.OrderMove(_hero, _heroPlace + new float2(0f, -4f));
            _sim.Tick();
            Draw(TickSeconds);

            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Walk));
        }

        /// <summary>A beast has no shield to lift.</summary>
        [Test]
        public void LookWithoutTheClip_DoesNotMove()
        {
            TakeHit(_rat, isBlocked: true);

            Assert.That(ViewOf(_rat).Clip, Is.EqualTo(UnitClip.Idle));
            AssertStopped(isParried: false);
        }

        [Test]
        public void KilledByABlockedHit_Falls()
        {
            TakeHit(_hero, isBlocked: true, amount: 100000);

            Assert.That(_frame.Units.TryGetDrawn(_hero, out var body), Is.True, "precondition: its body is drawn");
            Assert.That(body!.Clip, Is.EqualTo(UnitClip.Die));
            AssertStopped(isParried: false, amount: 100000);
        }

        /// <summary>A stun that comes after the block holds the shield where it is.</summary>
        [Test]
        public void StunnedInTheBlock_HeldThere()
        {
            TakeHit(_hero, isBlocked: true);
            var held = ViewOf(_hero).Body.sprite;

            _sim.LandEffect(_hero, StunContent.Stunned);
            Draw(Step);
            Draw(1f);

            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).Body.sprite), Is.EqualTo((UnitClip.Block, held)));
        }

        /// <summary>A view that goes back to the pool in the middle of the move starts its next unit standing.</summary>
        [Test]
        public void GivenBackInTheBlock_StartsCleanAgain()
        {
            TakeHit(_hero, isBlocked: true);
            var view = ViewOf(_hero);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Block), "precondition");
            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(Step);
            Assert.That(_frame.Units.TryGetView(_hero, out _), Is.False, "precondition: given back");

            _sim.Observe(_group);
            _sim.Tick();
            Draw(Step);

            var views = new[] { ViewOf(_hero), ViewOf(_rat) };
            Assert.That(views, Has.Member(view), "precondition: taken again");
            Assert.That(views.Select(taken => taken.Clip), Has.All.EqualTo(UnitClip.Idle));
            Assert.That(_rig.ShippedBodyOf(_sim, _hero).Idle.Frames, Has.Member(ViewOf(_hero).Body.sprite));
        }

        /// <summary>
        /// At a fifth of the speed the thresholds are low only while it has somewhere to go: one that a neighbor shoves, under an
        /// ordinary unit's threshold, neither walks on the spot nor turns, and its shield goes on.
        /// </summary>
        [Test]
        public void SlowUnitShoved_StandsAndBlocksOn()
        {
            _sim.AddModifier(_hero, StatType.MoveSpeed, 20 - SpeedOf(_hero));
            _sim.Tick();
            Draw(TickSeconds);
            Assert.That(SpeedOf(_hero), Is.EqualTo(20), "precondition");
            Assert.That(_sim.EntityManager.IsComponentEnabled<MoveIntent>(_hero), Is.False, "precondition: nowhere to go");
            // To the left on the screen, so many tiles a tick.
            var shove = math.mul(math.inverse(new float2x2(_frame.Projection.Axes().AlongX, _frame.Projection.Axes().AlongY)), new float2(-0.03f, 0f));

            Shove();
            Shove();
            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).Facing), Is.EqualTo((UnitClip.Idle, Facing.Right)));

            TakeHit(_hero, isBlocked: true);
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Block), "precondition");
            Shove();
            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).Facing), Is.EqualTo((UnitClip.Block, Facing.Right)));

            void Shove()
            {
                var before = ViewOf(_hero).Position;
                _sim.Teleport(_hero, _sim.LocalPosition(_hero) + shove);
                _sim.Tick();
                Draw(TickSeconds);
                Draw(TickSeconds);
                Assert.That(ViewOf(_hero).Position.x - before.x, Is.EqualTo(-0.03f).Within(1e-3f), "precondition: it was moved");
            }
        }

        [Test]
        public void Sync_NoAllocation()
        {
            _sim.RequestDamage(_hero, 1, source: _rat, isBlocked: true);
            _sim.Tick();
            _now += Step;
            _frame.Observe(_now);
            _frame.Sync(_now);

            Assert.That(() => _moves.Sync(_now), Is.Not.AllocatingGCMemory());
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Block), "precondition: it moved");
        }

        /// <summary>For a parry a second sword in place of the shield, drawn.</summary>
        private void HoldTwoSwordsIf(bool isParried)
        {
            if (!isParried)
            {
                return;
            }

            _sim.Tick();
            _sim.Equip(_hero, "iron_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
            _sim.Tick();
            Draw(1f);
            Assert.That(ViewOf(_hero).Clip, Is.EqualTo(UnitClip.Idle), "precondition");
        }

        /// <summary>A hit in a new tick, drawn as the tick comes.</summary>
        private void TakeHit(Entity target, bool isBlocked, bool isParried = false, int amount = 7)
        {
            _sim.RequestDamage(target, isParried ? 0 : amount, source: target == _hero ? _rat : _hero, isBlocked: isBlocked, isParried: isParried);
            _sim.Tick();
            Draw(Step);
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        private void Draw(float seconds)
        {
            _now += seconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
            _moves.Sync(_now);
            _reactions.Sync(_now);
            _effects.Sync(_now);
            _numbers.Sync(_now);
        }

        /// <summary>The blocked hit's word with its number or the parried one's alone, its sparks, no star and no white flash.</summary>
        private void AssertStopped(bool isParried, int amount = 7)
        {
            var texts = _rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>().Select(text => text.text);
            Assert.That(texts, Is.EqualTo(new[] { isParried ? "Parry" : $"Block {amount}" }));
            var drawn = _rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().Select(renderer => renderer.sprite).ToList();
            var clips = _rig.Config.HitEffects;
            Assert.That((drawn.Count(clips.BlockSparks.Frames.Contains), drawn.Count(clips.ParrySparks.Frames.Contains)), Is.EqualTo(isParried ? (0, 1) : (1, 0)), "its own sparks");
            Assert.That(drawn.Count(_rig.Config.HitEffects.Impact.Frames.Contains), Is.Zero, "no star");
            Assert.That(_frame.Units.Visible.Select(unit => ViewOf(unit.Entity).Flash), Has.None.EqualTo(FlashKind.Enemy));
        }

        private int SpeedOf(Entity unit) => _sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MoveSpeed;

        private UnitView ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, $"{unit} has a view");
            return view!;
        }
    }
}
