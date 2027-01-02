using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The one who is hit flashes, an enemy recoils: the hero and a rat to its right on the screen, both standing still in
    /// the watched field.
    /// </summary>
    public sealed class HitReactionsTests
    {
        // One pixel of a unit sheet.
        private const float Pixel = 1f / 64f;
        private const float Step = 0.01f;

        private readonly float2 _heroPlace = new float2(6.5f, 6.5f);
        private readonly float2 _ratPlace = new float2(8.5f, 6.5f);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private FlashMaterials _materials = null!;
        private HitReactions _reactions = null!;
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
            _reactions = new HitReactions(_frame.Events, _frame.Units, new HitWays(_frame.Units, _frame.Projection), _rig.CreateUnitViewFactory(_frame.Projection), _materials, _rig.Scene, _rig.Config);
            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _sim.Teleport(_hero, _heroPlace);
            _rat = _sim.SpawnEnemy("rat", "field", _ratPlace);
            _sim.Tick();
            Draw(1f);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _materials?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _materials = null!;
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void Enemy_FlashesWhite_ThenOwnMaterial()
        {
            var view = ViewOf(_rat);
            var own = view.Body.sharedMaterial;

            Hit(_rat, _hero);
            AssertFlash(view, FlashKind.Enemy, 0);
            Draw(_rig.Config.FlashStepSeconds);
            AssertFlash(view, FlashKind.Enemy, 1);
            Draw(_rig.Config.FlashStepSeconds);
            AssertFlash(view, FlashKind.Enemy, 2);
            Draw(_rig.Config.FlashStepSeconds);

            AssertMaterial(view, own);
        }

        [Test]
        public void Character_FlashesRed_NoRecoil()
        {
            var view = ViewOf(_hero);

            Hit(_hero, _rat);

            AssertFlash(view, FlashKind.Character, 0);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Enemy_RecoilsAwayFromAttacker_AndReturns()
        {
            var view = ViewOf(_rat);

            Hit(_rat, _hero);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero), "starts from its place");
            Draw(_rig.Config.RecoilSeconds * 0.25f);
            float quarter = OffsetOf(view).magnitude;
            Draw(_rig.Config.RecoilSeconds * 0.25f);
            var farthest = OffsetOf(view);
            Draw(_rig.Config.RecoilSeconds * 0.25f);
            float back = OffsetOf(view).magnitude;

            Assert.That(farthest.magnitude, Is.EqualTo(_rig.Config.RecoilDistance).Within(Pixel));
            AssertAway(view, _hero, farthest);
            Assert.That(quarter, Is.GreaterThan(0f).And.LessThan(farthest.magnitude));
            Assert.That(back, Is.GreaterThan(0f).And.LessThan(farthest.magnitude));
            AssertWholePixels(farthest);

            Draw(_rig.Config.RecoilSeconds * 0.25f + Step);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
            Assert.That(_reactions.ActiveCount, Is.Zero, "nothing left to animate");
        }

        /// <summary>The screen tile is the grid's: a farther grid recoils farther.</summary>
        [Test]
        public void Recoil_InScreenTiles()
        {
            _rig.Scene.Grid.cellSize = new Vector3(2f, 1f, 1f);
            Draw(1f);

            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            Assert.That(OffsetOf(ViewOf(_rat)).magnitude, Is.EqualTo(_rig.Config.RecoilDistance * 2f).Within(Pixel));
        }

        [Test]
        public void Recoil_RootBarShadowAndPickStay()
        {
            var view = ViewOf(_rat);
            var root = view.Root.transform.position;
            var bar = view.HealthBar.position;
            var shadow = view.Shadow.transform.position;
            var pick = PickBoundsOf(_rat);

            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            Assert.That(OffsetOf(view), Is.Not.EqualTo(Vector2.zero), "precondition: it recoils");
            Assert.That(view.Root.transform.position, Is.EqualTo(root));
            Assert.That(view.HealthBar.position, Is.EqualTo(bar));
            Assert.That(view.Shadow.transform.position, Is.EqualTo(shadow));
            Assert.That(PickBoundsOf(_rat), Is.EqualTo(pick));
        }

        /// <summary>What the unit is drawn in front of depends on where its sorting group stands.</summary>
        [Test]
        public void Recoil_SortPointStays()
        {
            var view = ViewOf(_rat);
            var group = view.Body.GetComponentInParent<SortingGroup>();
            var sorted = group.transform.position;

            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            Assert.That(OffsetOf(view), Is.Not.EqualTo(Vector2.zero), "precondition: it recoils");
            Assert.That(group.transform.position, Is.EqualTo(sorted));
            Assert.That(sorted, Is.EqualTo(view.Root.transform.position), "at the feet");
        }

        [Test]
        public void Crit_RecoilsFarther()
        {
            Hit(_rat, _hero, isCritical: true);
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            var offset = OffsetOf(ViewOf(_rat));
            Assert.That(offset.magnitude, Is.EqualTo(_rig.Config.RecoilDistance * _rig.Config.CritRecoilScale).Within(Pixel));
            AssertWholePixels(offset);
        }

        [Test]
        public void MirroredEnemy_RecoilsAwayToo()
        {
            for (int i = 0; i < 2; i++)
            {
                _sim.Teleport(_rat, _sim.LocalPosition(_rat) + new float2(-0.25f, 0f));
                _sim.Tick();
                Draw(1f);
            }

            var view = ViewOf(_rat);
            Assert.That(view.Layers.localScale.x, Is.EqualTo(-1f), "precondition: mirrored");
            // A tick later the drawn step is over.
            Draw(1f);
            var body = view.Body.transform.position;

            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            AssertAway(view, _hero, view.Body.transform.position - body);
        }

        [Test]
        public void KilledEnemy_FlashesNoRecoil()
        {
            var view = ViewOf(_rat);
            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view), Is.Not.EqualTo(Vector2.zero), "precondition: it recoils from the blow before");

            Hit(_rat, _hero, 1000);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: it fell");
            AssertFlash(view, FlashKind.Enemy, 0);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void KilledCharacter_BodyFlashesRed()
        {
            Hit(_hero, _rat, 100000);

            Assert.That(_frame.Bodies.TryGetView(_sim.Bodies().Single(), out var body), Is.True, "precondition: it fell");
            AssertFlash(body!, FlashKind.Character, 0);
        }

        [Test]
        public void AttackerFellOnTheSameTick_StillRecoilsAwayFromIt()
        {
            var other = _sim.SpawnEnemy("rat", "field", _heroPlace - new float2(2f, 0f));
            _sim.Tick();
            Draw(1f);

            _sim.RequestDamage(other, 1000);
            Hit(_rat, other);
            Assert.That(_frame.Units.TryGetView(other, out _), Is.False, "precondition: the attacker fell");
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            AssertAway(ViewOf(_rat), _hero, OffsetOf(ViewOf(_rat)));
        }

        [Test]
        public void OverTime_NoReaction()
        {
            var rat = ViewOf(_rat);
            var hero = ViewOf(_hero);
            var own = rat.Body.sharedMaterial;

            _sim.RequestDamage(_hero, 1, source: _rat, effectId: new ContentId("poison"));
            _sim.RequestDamage(_rat, 1, source: _hero, effectId: new ContentId("poison"));
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(2), "precondition: both were hurt");
            AssertMaterial(rat, own);
            AssertMaterial(hero, own);
            Assert.That(_reactions.ActiveCount, Is.Zero);
        }

        [Test]
        public void NoSource_FlashOnly()
        {
            var view = ViewOf(_rat);

            Hit(_rat, Entity.Null);

            AssertFlash(view, FlashKind.Enemy, 0);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
        }

        /// <summary>Its body stands still, and a hit shows on it all the same.</summary>
        [Test]
        public void StunnedEnemy_FlashesAndRecoils_BodyHeld()
        {
            _sim.LandEffect(_rat, StunContent.Stunned);
            Draw(Step);
            var view = ViewOf(_rat);
            var held = view.Body.sprite;

            Hit(_rat, _hero);

            AssertFlash(view, FlashKind.Enemy, 0);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view).magnitude, Is.EqualTo(_rig.Config.RecoilDistance).Within(Pixel));
            Assert.That(view.Body.sprite, Is.SameAs(held));
            Draw(1f);
            Assert.That(view.Body.sprite, Is.SameAs(held), "still stunned");
        }

        /// <summary>An arrow pushes the way it flew, not away from where its shooter is by now: at another side, or gone.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Shot_RecoilsTheWayItFlew(bool isShooterGone)
        {
            var view = ViewOf(_rat);
            var way = new float2(0f, 1f);

            _sim.RequestDamage(_rat, 1, source: isShooterGone ? Entity.Null : _hero, shotWay: way);
            _sim.Tick();
            Draw(Step);

            AssertFlash(view, FlashKind.Enemy, 0);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            var offset = OffsetOf(view);
            Assert.That(offset.magnitude, Is.EqualTo(_rig.Config.RecoilDistance).Within(Pixel));
            Vector2 flown = _frame.Projection.ToView(_ratPlace + way) - _frame.Projection.ToView(_ratPlace);
            Assert.That(Vector2.Dot(offset.normalized, flown.normalized), Is.GreaterThan(0.99f), $"{offset} is along {flown}");
        }

        /// <summary>A unit hurt by itself stands where its attacker does: there is no way away.</summary>
        [Test]
        public void AttackerAtTheSameSpot_FlashOnly()
        {
            var view = ViewOf(_rat);

            Hit(_rat, _rat);

            AssertFlash(view, FlashKind.Enemy, 0);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void HitAgain_StartsAgain()
        {
            var view = ViewOf(_rat);
            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            var before = OffsetOf(view);
            Assert.That(before, Is.Not.EqualTo(Vector2.zero), "precondition: it recoils");
            Assert.That(view.Body.sharedMaterial, Is.Not.SameAs(_materials.Of(FlashKind.Enemy, 0)), "precondition: the first flash is past");

            Hit(_rat, _hero);

            AssertFlash(view, FlashKind.Enemy, 0);
            Assert.That(OffsetOf(view), Is.EqualTo(before), "goes on from where it is");
            Draw(_rig.Config.RecoilSeconds * 0.25f);
            Assert.That(OffsetOf(view).magnitude, Is.GreaterThan(before.magnitude), "farther out");
            Draw(_rig.Config.RecoilSeconds * 0.25f);
            Assert.That(OffsetOf(view).magnitude, Is.EqualTo(_rig.Config.RecoilDistance * _rig.Config.CritRecoilScale).Within(Pixel), "as far as a crit");
            AssertAway(view, _hero, OffsetOf(view));
            AssertWholePixels(OffsetOf(view));
            Assert.That(_reactions.ActiveCount, Is.EqualTo(1), "one view, animated once");
            Draw(_rig.Config.RecoilSeconds * 0.5f + Step);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero), "over as soon after the last hit as a single one's");
            Assert.That(_reactions.ActiveCount, Is.Zero);
        }

        /// <summary>
        /// Blows faster than a recoil, crits among them, at every point of it, from one side or from two by turns: each starts
        /// where the enemy is drawn and none carries it beyond a crit's distance.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ManyHits_NoJump_NeverBeyondACrit(bool isFromBothSides)
        {
            // Mirrors the hero's place across the rat.
            var other = _sim.SpawnEnemy("rat", "field", _ratPlace * 2f - _heroPlace);
            _sim.Tick();
            Draw(1f);
            var view = ViewOf(_rat);
            float farthest = _rig.Config.RecoilDistance * _rig.Config.CritRecoilScale;
            for (int i = 0; i < 24; i++)
            {
                Wound(_rat);
                var before = OffsetOf(view);

                Hit(_rat, isFromBothSides && i % 2 == 1 ? other : _hero, isCritical: i % 3 == 2);

                Assert.That(OffsetOf(view), Is.EqualTo(before), $"hit {i} starts where the enemy is");
                // From a third of the way out to well on the way back.
                for (int frame = 0; frame <= 3 + i % 8; frame++)
                {
                    Draw(0.02f);
                    // Rounded to whole pixels each way.
                    Assert.That(OffsetOf(view).magnitude, Is.LessThanOrEqualTo(farthest + Pixel * 0.75f), $"hit {i}, frame {frame}");
                }
            }

            Draw(_rig.Config.RecoilSeconds);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
            Assert.That(_reactions.ActiveCount, Is.Zero);
        }

        /// <summary>A push from the other side, early on the way out, carries the enemy past its feet toward the first attacker.</summary>
        [Test]
        public void HitFromTheOtherSide_PushedBackPastItsFeet()
        {
            // Mirrors the hero's place across the rat.
            var other = _sim.SpawnEnemy("rat", "field", _ratPlace * 2f - _heroPlace);
            _sim.Tick();
            Draw(1f);
            var view = ViewOf(_rat);
            Hit(_rat, _hero);
            // Half as far out as it goes.
            Draw(_rig.Config.RecoilSeconds / 6f);
            AssertAway(view, _hero, OffsetOf(view));

            Hit(_rat, other);
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            Assert.That(OffsetOf(view).magnitude, Is.EqualTo(_rig.Config.RecoilDistance * 0.5f).Within(Pixel));
            AssertAway(view, other, OffsetOf(view));
            Draw(_rig.Config.RecoilSeconds * 0.5f + Step);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
        }

        /// <summary>A view given back in the middle of a recoil: the next unit's starts at its feet and goes as far as any single one.</summary>
        [Test]
        public void ViewRetakenDuringRecoil_NextRecoilsFromItsFeet()
        {
            var view = ViewOf(_rat);
            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            // Died in a tick no frame saw: no corpse.
            _sim.RequestDamage(_rat, 1000);
            _sim.Tick(2);
            Draw(Step);
            var next = _sim.SpawnEnemy("rat", "field", _ratPlace);
            _sim.Tick();
            Draw(1f);
            Assert.That(ViewOf(next), Is.SameAs(view), "precondition: the same view");

            Hit(next, _hero);

            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view).magnitude, Is.EqualTo(_rig.Config.RecoilDistance).Within(Pixel));
        }

        /// <summary>A view given back in the middle of a flash and a recoil: its unit gone unseen, or its location no longer watched.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void PooledView_CleanMaterialAndOffset(bool isLocationLeft)
        {
            var view = ViewOf(_rat);
            var own = view.Body.sharedMaterial;
            ReactLong();
            Hit(_rat, _hero);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            Assert.That(OffsetOf(view), Is.Not.EqualTo(Vector2.zero), "precondition: it recoils");
            AssertFlash(view, FlashKind.Enemy, 0);

            if (isLocationLeft)
            {
                _sim.Observe(Entity.Null);
                _sim.Tick();
            }
            else
            {
                // Died in a tick no frame saw: no corpse.
                _sim.RequestDamage(_rat, 1000);
                _sim.Tick(2);
            }

            Draw(Step);

            Assert.That(view.Root.activeSelf, Is.False, "precondition: in the pool");
            AssertMaterial(view, own);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
            Assert.That(_reactions.ActiveCount, Is.Zero);
        }

        /// <summary>A corpse and a body that go in the middle of their flash.</summary>
        [Test]
        public void PooledFallenViews_CleanMaterial()
        {
            var own = ViewOf(_rat).Body.sharedMaterial;
            ReactLong();
            var corpse = ViewOf(_rat);
            _sim.RequestDamage(_hero, 100000, source: _rat);
            Hit(_rat, _hero, 1000);
            Assert.That(_frame.Bodies.TryGetView(_sim.Bodies().Single(), out var body), Is.True, "precondition: the hero fell");
            AssertFlash(corpse, FlashKind.Enemy, 0);
            AssertFlash(body!, FlashKind.Character, 0);

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(Step);

            Assert.That((corpse.Root.activeSelf, body!.Root.activeSelf), Is.EqualTo((false, false)), "precondition: in their pools");
            AssertMaterial(corpse, own);
            AssertMaterial(body, own);
        }

        /// <summary>Another location's unit takes a flashing view in the frame that releases it.</summary>
        [Test]
        public void ViewRetakenSameFrame_NoReaction()
        {
            var own = ViewOf(_rat).Body.sharedMaterial;
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            _sim.Tick();
            Draw(1f);
            ReactLong();
            foreach (var unit in _frame.Units.Visible.Select(unit => unit.Entity).ToList())
            {
                _sim.RequestDamage(unit, 1, source: unit == _hero ? _rat : _hero);
            }

            _sim.Tick();
            Draw(Step);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            var flashing = _frame.Units.Visible.Select(unit => ViewOf(unit.Entity)).ToList();

            _sim.Observe(otherGroup);
            _sim.Tick();
            Draw(Step);

            var taken = ViewOf(other);
            Assert.That(flashing, Has.Member(taken), "precondition: a view that flashed");
            AssertMaterial(taken, own);
            Assert.That(OffsetOf(taken), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Heal_FlashesGreen_RegenerationNot()
        {
            var view = ViewOf(_hero);
            var own = view.Body.sharedMaterial;
            var regeneration = _sim.EntityManager.CreateEntity();
            _sim.Tick();
            _sim.EntityManager.AddComponentData(regeneration, new HealEvent { Target = _hero, Amount = 1, IsRegeneration = true, LocationIndex = _frame.Watched.Index });
            Draw(Step);
            Assert.That(_frame.Events.Heals, Has.Count.EqualTo(1), "precondition: it regenerated");
            AssertMaterial(view, own);
            _sim.EntityManager.DestroyEntity(regeneration);

            Wound(_hero);
            _sim.RequestHeal(_hero, 5);
            _sim.Tick();
            Draw(Step);

            AssertFlash(view, FlashKind.Heal, 0);
        }

        [Test]
        public void HealOverTime_NoFlash()
        {
            var view = ViewOf(_hero);
            var own = view.Body.sharedMaterial;
            Wound(_hero);

            _sim.RequestHeal(_hero, 5, new ContentId("renewal_fx"));
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Heals.Single().IsOverTime, Is.True, "precondition: it was healed");
            AssertMaterial(view, own);
        }

        [Test]
        public void HealDuringRecoil_RecoilGoesOn()
        {
            var view = ViewOf(_rat);
            Hit(_rat, _hero, 2);
            Draw(_rig.Config.RecoilSeconds * 0.5f - Step);

            _sim.RequestHeal(_rat, 1);
            _sim.Tick();
            Draw(Step);

            AssertFlash(view, FlashKind.Heal, 0);
            Assert.That(OffsetOf(view).magnitude, Is.EqualTo(_rig.Config.RecoilDistance).Within(Pixel));
        }

        [Test]
        public void HitAndHealInOneTick_HitWins()
        {
            Wound(_hero);
            _sim.RequestHeal(_hero, 5);
            Hit(_hero, _rat);

            Assert.That((_frame.Events.Hits.Count, _frame.Events.Heals.Count), Is.EqualTo((1, 1)), "precondition: both");
            AssertFlash(ViewOf(_hero), FlashKind.Character, 0);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CritAndPlainHitInOneTick_CritWins(bool isCritFirst)
        {
            // The events themselves, in both orders: which one the simulation writes first is its own business.
            _sim.Tick();
            foreach (bool isCritical in new[] { isCritFirst, !isCritFirst })
            {
                _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new HitEvent { Target = _rat, Source = _hero, Amount = 1, IsCritical = isCritical, TargetTeam = TeamKind.Enemies, LocationIndex = _frame.Watched.Index });
            }

            Draw(Step);
            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(2), "precondition: both");
            Draw(_rig.Config.RecoilSeconds * 0.5f);

            Assert.That(OffsetOf(ViewOf(_rat)).magnitude, Is.EqualTo(_rig.Config.RecoilDistance * _rig.Config.CritRecoilScale).Within(Pixel));
        }

        /// <summary>The sparks are in the white flash's place; an enemy that blocks is still driven back, and nothing is left after.</summary>
        [Test]
        public void BlockedHitOnEnemy_NoFlash_RecoilStays([Values] bool isCritical)
        {
            var view = ViewOf(_rat);
            var own = view.Body.sharedMaterial;

            Block(_rat, _hero, isCritical);
            AssertMaterial(view, own);
            Draw(_rig.Config.RecoilSeconds * 0.5f);
            AssertAway(view, _hero, OffsetOf(view));
            Assert.That(OffsetOf(view).magnitude, Is.EqualTo(_rig.Config.RecoilDistance * (isCritical ? _rig.Config.CritRecoilScale : 1f)).Within(Pixel));
            AssertMaterial(view, own);

            Draw(_rig.Config.RecoilSeconds);
            Assert.That(OffsetOf(view), Is.EqualTo(Vector2.zero));
            Assert.That((_reactions.ActiveCount, view.IsReacting), Is.EqualTo((0, false)));
        }

        /// <summary>A character in trouble is seen at a glance, its shield up or not.</summary>
        [Test]
        public void BlockedHitOnCharacter_FlashesRed([Values] bool isCritical)
        {
            Block(_hero, _rat, isCritical);

            AssertFlash(ViewOf(_hero), FlashKind.Character, 0);
        }

        /// <summary>A plain hit on an enemy in the same tick as a blocked one flashes as ever, and a blocked crit doesn't put it out.</summary>
        [Test]
        public void BlockedCritBesideAPlainHit_Flashes()
        {
            _sim.RequestDamage(_rat, 1, source: _hero);

            Block(_rat, _hero, isCritical: true);

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(2), "precondition: both");
            AssertFlash(ViewOf(_rat), FlashKind.Enemy, 0);
        }

        /// <summary>It never touched the body: neither flash nor recoil, of a character or an enemy.</summary>
        [Test]
        public void ParriedHit_NoReaction([Values] bool isOnCharacter)
        {
            var (target, attacker) = isOnCharacter ? (_hero, _rat) : (_rat, _hero);
            _sim.RequestDamage(target, 0, source: attacker, isParried: true);
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(1), "precondition");
            Assert.That((_reactions.ActiveCount, ViewOf(target).IsReacting), Is.EqualTo((0, false)));
        }

        /// <summary>A helmet that appears in the middle of a flash is drawn in it too.</summary>
        [Test]
        public void GearSwappedDuringFlash_AllLayersFlash()
        {
            _frame.Settings.ShowHelmets = false;
            var geared = _sim.Hire("geared", "warrior");
            _sim.Equip(geared, "iron_helmet", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet));
            _sim.SendGroup(_sim.CreateGroup(geared), "field");
            _sim.Tick();
            Draw(1f);
            var view = ViewOf(geared);
            var helmet = view.Renderers[(int)UnitLayer.Helmet];
            Assert.That(helmet.enabled, Is.False, "precondition: no helmet drawn");
            ReactLong();
            Hit(geared, _rat);

            _frame.Settings.ShowHelmets = true;
            Draw(Step);

            Assert.That(helmet.enabled, Is.True, "precondition: the helmet came");
            AssertFlash(view, FlashKind.Character, 0);
        }

        /// <summary>The fade is the renderers' own color, which the flash's shader multiplies in; the flash writes none.</summary>
        [Test]
        public void CorpseFading_AlphaKept()
        {
            ReactLong();
            _rig.Config.CorpseSeconds = 0f;
            var view = ViewOf(_rat);
            var tint = view.BodyTint;
            Hit(_rat, _hero, 1000);
            var die = view.Look!.Die;

            Draw(die.Frames.Length / die.FramesPerSecond + _rig.Config.CorpseFadeSeconds * 0.5f);

            AssertFlash(view, FlashKind.Enemy, 0);
            var color = view.Body.color;
            Assert.That(color.a, Is.EqualTo(tint.a * 0.5f).Within(0.05f), "half faded");
            Assert.That((color.r, color.g, color.b), Is.EqualTo((tint.r, tint.g, tint.b)));
        }

        [Test]
        public void Paused_StandsStill()
        {
            var view = ViewOf(_rat);
            Hit(_rat, _hero);
            Draw(_rig.Config.FlashStepSeconds);
            var offset = OffsetOf(view);

            Draw(0f);
            Draw(0f);

            Assert.That(offset, Is.Not.EqualTo(Vector2.zero), "precondition: it recoils");
            Assert.That(OffsetOf(view), Is.EqualTo(offset));
            AssertFlash(view, FlashKind.Enemy, 1);
        }

        [Test]
        public void SteadyFrame_NoAllocation()
        {
            Hit(_rat, _hero, isCritical: true);
            Wound(_hero);
            _sim.RequestHeal(_hero, 5);
            Hit(_rat, _hero);

            // The tick's events stay until the next read, so this sync starts the reactions again.
            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(1), "precondition: a hit");
            Assert.That(_frame.Events.Heals, Has.Count.EqualTo(1), "precondition: a heal");
            Assert.That(() => _reactions.Sync(_now), Is.Not.AllocatingGCMemory(), "a hit and a heal");
            _now += _rig.Config.FlashStepSeconds;
            _frame.Observe(_now);
            Assert.That(() => _reactions.Sync(_now), Is.Not.AllocatingGCMemory(), "a step of the flash and the recoil");
            _now += 10f;
            Assert.That(() => _reactions.Sync(_now), Is.Not.AllocatingGCMemory(), "the end");
            Assert.That(() => _reactions.Sync(_now), Is.Not.AllocatingGCMemory(), "nobody was hit");
        }

        [Test]
        public void Materials_ColorAndShareOfEachStep_DestroyedOnDispose()
        {
            var config = _rig.Config;
            var flashes = new[]
            {
                (Kind: FlashKind.Enemy, Color: config.EnemyFlashColor, Steps: config.EnemyFlashSteps),
                (Kind: FlashKind.Character, Color: config.CharacterFlashColor, Steps: config.CharacterFlashSteps),
                (Kind: FlashKind.Heal, Color: config.HealFlashColor, Steps: config.HealFlashSteps),
            };
            var made = new List<Material>();
            foreach (var (kind, color, steps) in flashes)
            {
                Assert.That(_materials.StepCountOf(kind), Is.EqualTo(steps.Length), $"{kind}");
                for (int step = 0; step < steps.Length; step++)
                {
                    var material = _materials.Of(kind, step);
                    Assert.That(material.shader, Is.SameAs(config.FlashShader));
                    Assert.That(material.GetColor("_FlashColor"), Is.EqualTo(color), $"{kind}");
                    Assert.That(material.GetFloat("_FlashShare"), Is.EqualTo(steps[step]), $"{kind}, step {step}");
                    made.Add(material);
                }
            }

            Assert.That(made, Is.Unique, "one per color and step");
            _materials.Dispose();
            Assert.That(made.All(material => material == null), Is.True);
        }

        /// <summary>One blow in a new tick, drawn as the tick comes.</summary>
        private void Hit(Entity target, Entity source, int amount = 1, bool isCritical = false)
        {
            _sim.RequestDamage(target, amount, isCritical, source);
            _sim.Tick();
            Draw(Step);
        }

        /// <summary>As <see cref="Hit"/>, a blow that a shield took a part of.</summary>
        private void Block(Entity target, Entity source, bool isCritical = false)
        {
            _sim.RequestDamage(target, 1, isCritical, source, isBlocked: true);
            _sim.Tick();
            Draw(Step);
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        private void Draw(float seconds)
        {
            _now += seconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
            _reactions.Sync(_now);
        }

        /// <summary>A flash and a recoil that last through the test's frames.</summary>
        private void ReactLong()
        {
            _rig.Config.FlashStepSeconds = 10f;
            _rig.Config.RecoilSeconds = 2f;
        }

        private void Wound(Entity unit)
        {
            _sim.EntityManager.SetHealth(unit, 20);
        }

        private UnitView ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, $"{unit} has a view");
            return view!;
        }

        private Rect PickBoundsOf(Entity unit)
        {
            return _frame.Units.Visible.Single(visible => visible.Entity == unit).PickBounds;
        }

        /// <summary>How far the drawn layers stand from the unit's feet.</summary>
        private Vector2 OffsetOf(UnitView view)
        {
            return view.Layers.position - view.Root.transform.position;
        }

        /// <summary>The screen direction from the attacker's feet to the unit's.</summary>
        private void AssertAway(UnitView view, Entity attacker, Vector2 offset)
        {
            Vector2 away = view.Root.transform.position - ViewOf(attacker).Root.transform.position;
            Assert.That(offset.magnitude, Is.GreaterThan(0.05f));
            Assert.That(Vector2.Dot(offset.normalized, away.normalized), Is.GreaterThan(0.99f), $"{offset} is away along {away}");
        }

        private void AssertWholePixels(Vector2 offset)
        {
            foreach (float pixels in new[] { offset.x / Pixel, offset.y / Pixel })
            {
                Assert.That(pixels, Is.EqualTo(Mathf.Round(pixels)).Within(1e-2f), "whole pixels of the sheet");
            }
        }

        private void AssertFlash(UnitView view, FlashKind kind, int step)
        {
            var material = _materials.Of(kind, step);
            Assert.That(material != null, Is.True, "a flash material");
            AssertMaterial(view, material!);
        }

        /// <summary>Every layer, a hidden one too: gear put on now is drawn like the rest.</summary>
        private void AssertMaterial(UnitView view, Material material)
        {
            foreach (var renderer in view.Renderers)
            {
                Assert.That(renderer.sharedMaterial, Is.SameAs(material), renderer.name);
            }
        }
    }
}
