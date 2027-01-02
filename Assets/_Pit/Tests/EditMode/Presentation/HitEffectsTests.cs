using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The trails, stars, blood, dust and lights drawn over the field: a hero with a one-handed sword and a rat to its right
    /// on the screen, both standing still in the watched field. An effect is found by the clip its sprite is of. The areas'
    /// clips are the shipped skills', the landings' the shipped effects'.
    /// </summary>
    public sealed class HitEffectsTests
    {
        /// <summary>The three ways an effect's object is drawn.</summary>
        public enum EffectKind
        {
            OverUnits,
            AmongUnits,
            OnGround,
        }

        private const float Step = 0.01f;
        private const float Near = 1e-4f;

        private readonly float2 _heroPlace = new float2(6.5f, 6.5f);
        private readonly float2 _ratPlace = new float2(8.5f, 6.5f);
        private readonly ContentId _poison = new ContentId("poison");
        private readonly ContentId _bladeStorm = new ContentId("blade_storm");
        private readonly ContentId _cleave = new ContentId("cleave");
        private readonly ContentId _powerShot = new ContentId("power_shot");
        private readonly ContentId _taunt = new ContentId("taunt");
        private readonly ContentId _slash = new ContentId("slash");
        private readonly ContentId _forceWave = new ContentId("force_wave");
        private readonly ContentId _fireball = new ContentId("fireball");
        private readonly ContentId _spark = new ContentId("spark");
        private readonly ContentId _smash = new ContentId("smash");
        private readonly ContentId _warBlessing = new ContentId(HealerContent.WarBlessingEffect);

        private readonly List<Object> _created = new List<Object>();

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private HitEffects _effects = null!;
        private HitEffectClips _clips = null!;
        private Entity _hero;
        private Entity _rat;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            var content = new TestContent().Create();
            // Drawn with the shipped bandit's look, which has a blade.
            content.Enemies.Add(new EnemyDefinition
            {
                Key = "bandit",
                BodyRadius = 0.3f,
                Stats = new StatBlock { MaxHp = 30, Attack = 6, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                BasicAttackSkill = "bite",
                LootTable = "bandit_loot",
                AggroRange = 5f,
                LeashRange = TestContent.WholeMapLeash,
            });
            content.LootTables.Add(new LootTableDefinition { Key = "bandit_loot", Entries = new List<LootEntryDefinition> { new LootEntryDefinition { Item = "rat_tail", ChancePermille = 1000, Min = 1, Max = 1 } } });
            // Of the shipped effects with a light where they land; the rules' fields are of no matter here.
            foreach (string landing in new[] { HealerContent.WarBlessingEffect, HealerContent.GuardBlessingEffect, "renewal_fx" })
            {
                content.Effects.Add(new EffectDefinition { Key = landing, DurationTicks = 1000 });
            }

            _sim = new SimTestWorld(content, decisions: false);
            _rig = new PresentationRig();
            _clips = _rig.Config.HitEffects;
            _frame = new PresentationFrame(_sim, _rig);
            _effects = CreateEffects();
            _hero = _sim.Hire("hero", "warrior");
            Equip(_hero, "iron_sword", EquipmentSlotKind.MainHand);
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.Teleport(_hero, _heroPlace);
            _rat = _sim.SpawnEnemy("rat", "field", _ratPlace);
            _sim.Tick();
            Draw(1f);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _effects?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _effects = null!;
            _frame = null!;
            _rig = null!;
            _sim = null!;
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public void Hit_StarAndBloodAtTarget_DustAtFeet()
        {
            Hit(_rat, _hero);

            var feet = FeetOf(_rat);
            var struck = feet + new Vector2(0f, HitHeightOf(ViewOf(_rat).Look!));
            AssertAt(Single(_clips.Impact), struck);
            AssertAt(SingleBlood(), struck);
            AssertAt(Single(_clips.Dust), feet);
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "and the trail");
        }

        /// <summary>Water doesn't dust, by where the one who is hit is drawn; all the rest of the hit is as ashore.</summary>
        [Test]
        public void HitInTheShallows_BloodWithoutDust([Values] bool isCritical)
        {
            using var maps = new TestMaps();
            PutTheRatInTheShallows(maps);

            Hit(_rat, _hero, isCritical: isCritical);
            Assert.That(Shown(_clips.Dust), Is.Empty);
            Assert.That(_effects.ActiveCount, Is.EqualTo(3), "the trail, the star and the blood");

            Hit(_hero, _rat);
            AssertAt(Single(_clips.Dust), FeetOf(_hero));
        }

        [Test]
        public void Crit_GoldAndBigger()
        {
            Hit(_rat, _hero, isCritical: true);

            var struck = FeetOf(_rat) + new Vector2(0f, HitHeightOf(ViewOf(_rat).Look!));
            AssertAt(Single(_clips.ImpactCrit), struck);
            AssertAt(Single(_clips.BloodCrit), struck);
            Single(_clips.TrailCrit);
            Single(_clips.Dust);
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "none of the plain ones");
        }

        /// <summary>In place of the star and the blood, a crit's too, in the middle of the drawn shield, on whichever side it is held.</summary>
        [Test]
        public void BlockedHit_SparksAtTheShield([Values] bool isCritical, [Values] bool isFacingLeft)
        {
            GiveOffHand("wooden_shield", isFacingLeft);

            Block(_hero, _rat, isCritical);

            var shield = ViewOf(_hero).Renderers[(int)UnitLayer.OffHand];
            Assert.That(shield.enabled, Is.True, "precondition: the shield is drawn");
            var sparks = Single(_clips.BlockSparks);
            AssertAt(sparks, _rig.Scene.ViewRoot.InverseTransformPoint(shield.bounds.center));
            Assert.That(sparks.sortingOrder, Is.EqualTo(_rig.Config.HitEffectOrder + 2), "as the star");
            Assert.That(sparks.flipX, Is.True, "the blow comes from the right");
            AssertAt(Single(_clips.Dust), FeetOf(_hero));
            Assert.That(_effects.ActiveCount, Is.EqualTo(2), "neither star nor blood");
        }

        /// <summary>A body whose shield is no layer of its own has them where a star would be.</summary>
        [Test]
        public void BlockedHit_NoShieldDrawn_SparksWhereAHitLands()
        {
            Block(_rat, _hero);

            AssertAt(Single(_clips.BlockSparks), FeetOf(_rat) + new Vector2(0f, HitHeightOf(ViewOf(_rat).Look!)));
            Single(_clips.Trail);
            Single(_clips.Dust);
            Assert.That(_effects.ActiveCount, Is.EqualTo(3), "the attacker's trail stays, and the dust");
        }

        [Test]
        public void BlockedShot_ItsOwnHitStays()
        {
            GiveOffHand("wooden_shield", isFacingLeft: false);
            _sim.Tick();

            AddHit(new HitEvent { Target = _hero, Source = _rat, Amount = 1, IsShot = true, IsBlocked = true, SkillId = _spark, ShotWay = new float2(-1f, 0f), TargetTeam = TeamKind.Players });
            Draw(Step);

            Single(_clips.BlockSparks);
            AssertAt(Single(_rig.Assets.HitClip(_spark)!), FeetOf(_hero) + new Vector2(0f, HitHeightOf(ViewOf(_hero).Look!)));
            Assert.That(Shown(_clips.Impact), Is.Empty);
        }

        [Test]
        public void BlockedAndPlainHitInOneTick_EachItsOwn()
        {
            GiveOffHand("wooden_shield", isFacingLeft: false);
            _sim.RequestDamage(_hero, 1, source: _rat);

            Block(_hero, _rat);

            Single(_clips.BlockSparks);
            Single(_clips.Impact);
            SingleBlood();
        }

        [Test]
        public void BlockedHit_NoAllocation()
        {
            GiveOffHand("wooden_shield", isFacingLeft: false);
            // The same once before: its views are in the pool.
            Block(_hero, _rat);
            Draw(10f);

            _sim.RequestDamage(_hero, 1, source: _rat, isBlocked: true);
            _sim.Tick();
            _now += Step;
            _frame.Observe(_now);
            _frame.Sync(_now);

            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory());
            Single(_clips.BlockSparks);
        }

        /// <summary>Nothing but the sparks, midway between the two drawn swords, on whichever side they are held.</summary>
        [Test]
        public void ParriedHit_SparksBetweenTheSwords([Values] bool isFacingLeft)
        {
            GiveOffHand("iron_sword", isFacingLeft);

            Parry(_hero, _rat);

            var (right, left) = (ViewOf(_hero).Renderers[(int)UnitLayer.MainHand], ViewOf(_hero).Renderers[(int)UnitLayer.OffHand]);
            Assert.That((right.enabled, left.enabled), Is.EqualTo((true, true)), "precondition: both swords are drawn");
            var sparks = Single(_clips.ParrySparks);
            AssertAt(sparks, _rig.Scene.ViewRoot.InverseTransformPoint((right.bounds.center + left.bounds.center) / 2f));
            Assert.That(sparks.sortingOrder, Is.EqualTo(_rig.Config.HitEffectOrder + 2), "as the star");
            Assert.That(sparks.flipX, Is.True, "the blow comes from the right");
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "no star, blood or dust");
        }

        /// <summary>Who isn't drawn with two swords has them where a star would be; the parried blow was swung all the same.</summary>
        [Test]
        public void ParriedHit_NoTwoSwordsDrawn_SparksWhereAHitLands([Values] bool isBeast)
        {
            var (target, attacker) = isBeast ? (_rat, _hero) : (_hero, _rat);

            Parry(target, attacker);

            AssertAt(Single(_clips.ParrySparks), FeetOf(target) + new Vector2(0f, HitHeightOf(ViewOf(target).Look!)));
            Assert.That(Shown(_clips.Trail), Has.Count.EqualTo(isBeast ? 1 : 0), "the hero's sword leaves its trail");
            Assert.That(_effects.ActiveCount, Is.EqualTo(isBeast ? 2 : 1));
        }

        [Test]
        public void ParriedHit_NoClipOfItsSkill()
        {
            GiveSmashItsClips();

            _sim.RequestDamage(_hero, 0, source: _rat, skillId: _smash, isParried: true);
            _sim.Tick();
            Draw(Step);

            Single(_clips.ParrySparks);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void ParriedHit_NoAllocation()
        {
            GiveOffHand("iron_sword", isFacingLeft: false);
            // The same once before: its views are in the pool.
            Parry(_hero, _rat);
            Draw(10f);

            _sim.RequestDamage(_hero, 0, source: _rat, isParried: true);
            _sim.Tick();
            _now += Step;
            _frame.Observe(_now);
            _frame.Sync(_now);

            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory());
            Single(_clips.ParrySparks);
        }

        [Test]
        public void Trail_OfMainHandWeapon()
        {
            Hit(_rat, _hero);

            AssertAt(Single(_clips.Trail), FeetOf(_hero));
        }

        [Test]
        public void TwoHanded_WideTrail()
        {
            // Worn after the view was styled: the trail follows the weapon.
            Equip(_hero, "great_axe", EquipmentSlotKind.MainHand);
            _sim.Tick();
            Draw(Step);

            Hit(_rat, _hero);
            AssertAt(Single(_clips.TrailWide), FeetOf(_hero));
            Assert.That(Shown(_clips.Trail), Is.Empty);

            Hit(_rat, _hero, isCritical: true);
            Single(_clips.TrailWideCrit);
        }

        /// <summary>A hit that no projectile brings, by a hero drawn as it casts, leaves no trail of its weapon; the next strike does.</summary>
        [Test]
        public void Cast_NoTrail()
        {
            StartSwing(_forceWave);
            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Cast)), "precondition: it casts");
            Hit(_rat, _hero);

            Assert.That(Shown(_clips.Trail), Is.Empty);
            Single(_clips.Impact);
            SingleBlood();

            StartSwing(_slash);
            Hit(_rat, _hero);
            Single(_clips.Trail);
        }

        /// <summary>A cry strikes nothing with the weapon it raises.</summary>
        [Test]
        public void Shout_NoTrail()
        {
            StartSwing(_taunt);
            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Shout)), "precondition: it shouts");

            Hit(_rat, _hero);

            Assert.That(Shown(_clips.Trail), Is.Empty);
            Single(_clips.Impact);
        }

        /// <summary>A figure without the motion strikes in its place, and that is a blow of its weapon.</summary>
        [Test]
        public void StrikeInPlaceOfACastOrAShout_Trail([Values] bool isCast)
        {
            var bandit = Spawn("bandit", _heroPlace - new float2(2f, 0f));
            StartSwing(isCast ? _forceWave : _taunt, bandit, _hero);
            Assert.That((ViewOf(bandit).Clip, ViewOf(bandit).Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Strike)), "precondition: it strikes");

            Hit(_hero, bandit);

            AssertAt(Single(_clips.Trail), FeetOf(bandit));
        }

        [Test]
        public void BareHands_NoTrail()
        {
            Unequip(_hero, EquipmentSlotKind.MainHand);
            // A shield is no weapon.
            Equip(_hero, "wooden_shield", EquipmentSlotKind.OffHand);
            _sim.Tick();
            Draw(Step);

            Hit(_rat, _hero);

            Single(_clips.Impact);
            Assert.That(_effects.ActiveCount, Is.EqualTo(3), "star, blood and dust");
        }

        [Test]
        public void Beast_ImpactOnly()
        {
            Hit(_hero, _rat);

            AssertAt(Single(_clips.Impact), FeetOf(_hero) + new Vector2(0f, HitHeightOf(ViewOf(_hero).Look!)));
            SingleBlood();
            Single(_clips.Dust);
            Assert.That(_effects.ActiveCount, Is.EqualTo(3), "no trail");
        }

        [Test]
        public void Bandit_ItsBladesTrail()
        {
            var bandit = Spawn("bandit", _heroPlace - new float2(2f, 0f));

            Hit(_hero, bandit);

            AssertAt(Single(_clips.Trail), FeetOf(bandit));
        }

        /// <summary>A unit has its own trail, whichever one the view it takes had before.</summary>
        [Test]
        public void PooledView_NoTrailOfTheUnitBefore()
        {
            var bandit = Spawn("bandit", _heroPlace - new float2(2f, 0f));
            var view = ViewOf(bandit);
            Assert.That(view.Trail, Is.EqualTo(SwingTrail.Blade), "precondition");
            // Dead in a tick no frame saw: no corpse, the view goes to the pool.
            _sim.RequestDamage(bandit, 100000);
            _sim.Tick(2);
            Draw(1f);

            var beast = Spawn("rat_king", _heroPlace - new float2(2f, 0f));

            Assert.That(ViewOf(beast), Is.SameAs(view), "precondition: the same view");
            Assert.That(view.Trail, Is.EqualTo(SwingTrail.None));
        }

        [Test]
        public void TwoTargetsOneSwing_OneTrail()
        {
            var other = SpawnOtherRat();

            _sim.RequestDamage(other, 1, source: _hero);
            Hit(_rat, _hero);

            Single(_clips.Trail);
            Assert.That(Shown(_clips.Impact), Has.Count.EqualTo(2), "a star on each");
            Assert.That(Shown(_clips.Dust), Has.Count.EqualTo(2));
        }

        /// <summary>Two hits in a row don't bleed alike.</summary>
        [Test]
        public void TwoHits_BloodTakesTurns()
        {
            var other = SpawnOtherRat();

            _sim.RequestDamage(other, 1, source: _hero);
            Hit(_rat, _hero);

            foreach (var blood in _clips.Blood)
            {
                Single(blood);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OneOfTwoCrits_GoldTrail(bool isCritFirst)
        {
            // The events themselves, in both orders: which one the simulation writes first is its own business.
            _sim.Tick();
            foreach (bool isCritical in new[] { isCritFirst, !isCritFirst })
            {
                AddHit(new HitEvent { Target = _rat, Source = _hero, Amount = 1, IsCritical = isCritical, TargetTeam = TeamKind.Enemies });
            }

            Draw(Step);

            Single(_clips.TrailCrit);
            Assert.That(Shown(_clips.Trail), Is.Empty);
            Single(_clips.Impact);
            Single(_clips.ImpactCrit);
        }

        [Test]
        public void OffHandWeaponOnly_ItsTrail()
        {
            Unequip(_hero, EquipmentSlotKind.MainHand);
            Equip(_hero, "iron_sword", EquipmentSlotKind.OffHand);
            _sim.Tick();
            Draw(Step);

            Hit(_rat, _hero);

            Single(_clips.Trail);
        }

        [Test]
        public void TwoWeapons_TheMainHandsTrail()
        {
            Equip(_hero, "great_axe", EquipmentSlotKind.MainHand);
            Equip(_hero, "iron_sword", EquipmentSlotKind.OffHand);
            _sim.Tick();
            Draw(Step);

            Hit(_rat, _hero);

            Single(_clips.TrailWide);
            Assert.That(Shown(_clips.Trail), Is.Empty);
        }

        [Test]
        public void AttackerRight_FacesRight()
        {
            Hit(_rat, _hero);

            AssertMirrored(false);
        }

        /// <summary>The hero walks up to the rat from its right: it faces left and its blow throws the blood left.</summary>
        [Test]
        public void AttackerLeft_Mirrored()
        {
            _sim.Teleport(_hero, _ratPlace + new float2(3f, 0f));
            _sim.Tick();
            Draw(1f);
            for (int i = 0; i < 2; i++)
            {
                _sim.Teleport(_hero, _sim.LocalPosition(_hero) - new float2(0.25f, 0f));
                _sim.Tick();
                Draw(1f);
            }

            Assert.That(ViewOf(_hero).Facing, Is.EqualTo(Facing.Left), "precondition: faces the rat");

            Hit(_rat, _hero);

            Assert.That(_effects.ActiveCount, Is.EqualTo(4));
            AssertMirrored(true);
        }

        /// <summary>A whirl hits one behind the back: the trail as the attacker faces, the blood away from it.</summary>
        [Test]
        public void TargetBehind_TrailAsTheAttackerFaces_BloodAway()
        {
            var behind = Spawn("rat", _heroPlace - new float2(2f, 0f));
            Assert.That(ViewOf(_hero).Facing, Is.EqualTo(Facing.Right), "precondition");

            Hit(behind, _hero);

            Assert.That(Single(_clips.Trail).flipX, Is.False);
            foreach (var renderer in new[] { Single(_clips.Impact), SingleBlood(), Single(_clips.Dust) })
            {
                Assert.That(renderer.flipX, Is.True, renderer.sprite.name);
            }
        }

        [Test]
        public void NoSource_FacesRight()
        {
            Hit(_rat, Entity.Null);

            Assert.That(_effects.ActiveCount, Is.EqualTo(3), "no trail");
            AssertMirrored(false);
        }

        /// <summary>Straight below the attacker on the screen: neither side.</summary>
        [Test]
        public void TargetStraightBelow_FacesRight()
        {
            var below = Spawn("rat", _heroPlace - new float2(1.3f, 1.3f));
            Assert.That(FeetOf(below).x, Is.EqualTo(FeetOf(_hero).x).Within(Near), "precondition");

            Hit(below, _hero);

            Assert.That(SingleBlood().flipX, Is.False);
        }

        /// <summary>
        /// An arrow's hit: the star, blood and dust fly the way it flew, not away from where its shooter is by now, or was; and
        /// no trail, though the shooter holds a sword by the time it lands.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Shot_BloodTheWayItFlew_NoTrail(bool isShooterGone)
        {
            Assert.That(ViewOf(_hero).Trail, Is.EqualTo(SwingTrail.Blade), "precondition: a sword in its hand");
            // To the left on the screen, though the hero stands to the left of the rat.
            _sim.RequestDamage(_rat, 1, source: isShooterGone ? Entity.Null : _hero, shotWay: new float2(-1f, 0f));
            _sim.Tick();
            Draw(Step);

            Assert.That(_effects.ActiveCount, Is.EqualTo(3), "star, blood and dust, no trail");
            foreach (var renderer in new[] { Single(_clips.Impact), SingleBlood(), Single(_clips.Dust) })
            {
                Assert.That(renderer.flipX, Is.True, renderer.sprite.name);
            }
        }

        /// <summary>The bolt breaks up on the body it hits, beside what every hit shows; another skill's shot has none.</summary>
        [Test]
        public void ShotWithAClipOfItsOwn_AtTheStruckPoint()
        {
            var clip = _rig.Assets.HitClip(_spark)!;
            _sim.RequestDamage(_rat, 1, source: _hero, shotWay: new float2(1f, 0f), skillId: _spark);
            _sim.Tick();
            Draw(Step);

            AssertAt(Single(clip), FeetOf(_rat) + new Vector2(0f, HitHeightOf(ViewOf(_rat).Look!)));
            Assert.That(Single(clip).sortingOrder, Is.EqualTo(_rig.Config.HitEffectOrder + 1), "under the star");
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "star, blood and dust too");

            Draw(10f);
            _sim.RequestDamage(_rat, 1, source: _hero, shotWay: new float2(1f, 0f), skillId: _powerShot);
            _sim.Tick();
            Draw(Step);
            Single(_clips.Impact);
            Assert.That(Shown(clip), Is.Empty);
        }

        /// <summary>
        /// The wound on the struck body and the cracks at its feet, both the way the blow drives, beside all that any hit shows;
        /// the cracks are no area of the swing, which keeps its trail. A shot has both too, the way it flew, and no trail.
        /// </summary>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Hit_BothClipsOfItsSkill(bool isFromTheRight, bool isShot)
        {
            var smash = GiveSmashItsClips();
            var (target, attacker) = isFromTheRight && !isShot ? (_hero, _rat) : (_rat, _hero);

            Smash(target, attacker, shotWay: isShot ? new float2(-1f, 0f) : null);

            AssertClipsOfSmash(smash, FeetOf(target), HitHeightOf(ViewOf(target).Look!), isFromTheRight);
            Assert.That(Single(smash.HitClip).sortingOrder, Is.EqualTo(_rig.Config.HitEffectOrder + 1), "under the star");
            Single(_clips.Impact);
            SingleBlood();
            Single(_clips.Dust);
            Assert.That(Shown(_clips.Trail), Has.Count.EqualTo(isFromTheRight ? 0 : 1));
            Assert.That(_effects.ActiveCount, Is.EqualTo(isFromTheRight ? 5 : 6));
        }

        [Test]
        public void BlockedBlow_BothClipsStay()
        {
            var smash = GiveSmashItsClips();

            Smash(_rat, _hero, isBlocked: true);

            Single(_clips.BlockSparks);
            AssertClipsOfSmash(smash, FeetOf(_rat), HitHeightOf(ViewOf(_rat).Look!), false);
        }

        /// <summary>No cracks and no dust where the ground is under water; one ashore has them.</summary>
        [Test]
        public void BlowInTheShallows_WoundWithoutStruckGround()
        {
            var smash = GiveSmashItsClips();
            using var maps = new TestMaps();
            PutTheRatInTheShallows(maps);

            Smash(_rat, _hero);
            Single(smash.HitClip);
            Assert.That(Effects().Select(effect => effect.sortingLayerName), Is.All.EqualTo(_rig.Config.OverlayLayer), "nothing on the ground or standing in the water");
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "the trail, the star, the blood and the wound");

            Draw(10f);
            Smash(_hero, _rat);
            AssertArea(smash.StruckClip, FeetOf(_hero), true);
        }

        [Test]
        public void KilledByTheBlow_BothClipsAtItsPlace()
        {
            var smash = GiveSmashItsClips();
            var feet = FeetOf(_rat);
            float height = HitHeightOf(ViewOf(_rat).Look!);

            Smash(_rat, _hero, 100000);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: it fell");
            AssertClipsOfSmash(smash, feet, height, false);
        }

        /// <summary>What the skill's effect takes later is no blow of it.</summary>
        [Test]
        public void OverTime_NeitherClipOfItsSkill()
        {
            GiveSmashItsClips();

            _sim.RequestDamage(_rat, 1, source: _hero, effectId: _poison, skillId: _smash);
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(1), "precondition: it was hurt");
            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        /// <summary>The cracks stay in the ground where the blow landed, and the wound where it was, when the one it struck walks on.</summary>
        [Test]
        public void StruckUnitMoves_BothClipsStay()
        {
            var smash = GiveSmashItsClips();
            var feet = FeetOf(_rat);
            Smash(_rat, _hero);

            _sim.Teleport(_rat, _ratPlace + new float2(0.5f, 0f));
            _sim.Tick();
            Draw(Step);
            Draw(0.1f);

            Assert.That(FeetOf(_rat), Is.Not.EqualTo(feet), "precondition: it is drawn elsewhere");
            AssertClipsOfSmash(smash, feet, HitHeightOf(ViewOf(_rat).Look!), false);
        }

        /// <summary>In a crowded tick the seldom cracks are drawn before the trails and the stars.</summary>
        [Test]
        public void Limits_StruckClipBeforeTrailsAndStars()
        {
            _rig.Config.HitEffectMax = 1;
            var smash = GiveSmashItsClips();

            Smash(_rat, _hero);

            AssertArea(smash.StruckClip, FeetOf(_rat), false);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "nothing past the most");
        }

        [Test]
        public void BlowWithBothClips_NoAllocation()
        {
            var smash = GiveSmashItsClips();
            // The same once before: its views are in the pool and its clips looked through.
            Smash(_rat, _hero);
            Draw(10f);

            _sim.RequestDamage(_rat, 1, source: _hero, skillId: _smash);
            _sim.Tick();
            _now += Step;
            _frame.Observe(_now);
            _frame.Sync(_now);

            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory());
            Single(smash.HitClip);
        }

        /// <summary>An arrow that landed where it left has no way, and still no trail.</summary>
        [Test]
        public void ShotWithoutAWay_NoTrail()
        {
            Assert.That(ViewOf(_hero).Trail, Is.EqualTo(SwingTrail.Blade), "precondition: a sword in its hand");

            _sim.RequestDamage(_rat, 1, source: _hero, shotWay: float2.zero);
            _sim.Tick();
            Draw(Step);

            Assert.That(_effects.ActiveCount, Is.EqualTo(3), "star, blood and dust, no trail");
        }

        /// <summary>Every part stands where the event says and its strip has it, whoever stands there; the whole counts as one effect.</summary>
        [Test]
        public void Area_EachPartAtItsPlace([Values("blade_storm", "fireball")] string skill)
        {
            var place = new float2(7.5f, 9.5f);
            _sim.Tick();
            AddArea(new ContentId(skill), place);
            Draw(Step);

            AssertArea(_rig.Assets.AreaClip(new ContentId(skill))!, _frame.Projection.ToView(place), false);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));
        }

        /// <summary>A unit behind the burst is drawn before all of it, one in front after it, one in its middle between its strips.</summary>
        [Test]
        public void Area_UnitsBehindInAndBeforeIt()
        {
            var middle = _heroPlace;
            var up = OnTheGround(0f) * 2f;
            var behind = Spawn("rat", middle + up);
            var front = Spawn("rat", middle - up);
            _sim.Tick();
            AddArea(_fireball, middle);
            Draw(Step);

            var burst = _rig.Assets.AreaClip(_fireball)!;
            var parts = PartsOf(burst);
            AssertOnGround(parts[0]);
            var strips = parts.Skip(1).ToList();
            Assert.That(strips.Select(strip => IsBehind(strip, behind)), Has.None.True, "all over the one behind");
            Assert.That(strips.Select(strip => IsBehind(strip, front)), Has.All.True, "all under the one in front");
            Assert.That(strips.Select(strip => IsBehind(strip, _hero)), Is.EqualTo(burst.Strips.Select(strip => strip.Place > 0f)), "the far ones under the one in the middle, the near ones over it");
            Assert.That(strips.Select(strip => IsBehind(strip, _hero)).Distinct().Count(), Is.EqualTo(2), "precondition: some of each");
        }

        [Test]
        public void Area_PartsPlayInStep_ThenGoTogether()
        {
            var burst = _rig.Assets.AreaClip(_fireball)!;
            _sim.Tick();
            AddArea(_fireball, _heroPlace);
            Draw(Step);
            var parts = PartsOf(burst);

            Draw(2.5f / burst.FramesPerSecond);

            Assert.That(parts[0].sprite, Is.SameAs(burst.Ground[2]));
            Assert.That(parts.Skip(1).Select(part => part.sprite), Is.EqualTo(burst.Strips.Select(strip => strip.Frames[2])));

            Draw(10f);
            Assert.That(parts.Any(part => part.gameObject.activeSelf), Is.False);
            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        /// <summary>The taunt's wave runs over the floor: under loot, shadows, units and bodies.</summary>
        [Test]
        public void AreaOnGround_UnderLootAndUnits()
        {
            _sim.Tick();
            AddArea(_taunt, _heroPlace);
            Draw(Step);

            AssertArea(_rig.Assets.AreaClip(_taunt)!, FeetOf(_hero), false);
            Assert.That(Effects(), Has.Count.EqualTo(1), "nothing of it stands");
            AssertOnGround(Effects()[0]);
        }

        /// <summary>The same objects draw a wave on the ground, strips among the units and a blow over them, each its own way, whichever came first.</summary>
        [Test]
        public void PooledPart_ItsOwnLayerPlaceAndMaterialEachTime([Values] EffectKind first, [Values] EffectKind second)
        {
            var before = ShowAndAssert(first);
            Draw(10f);
            Assert.That(_effects.ActiveCount, Is.Zero, "precondition: over");

            var after = ShowAndAssert(second);

            Assert.That(after.Intersect(before), Is.Not.Empty, "precondition: an object of the first");
        }

        /// <summary>A shot that bursts where its lost target last was, its shooter gone too: the burst is seen all the same.</summary>
        [Test]
        public void Area_NobodyHit_StillShown()
        {
            _sim.Tick();
            AddArea(_powerShot, _ratPlace, Entity.Null);
            Draw(Step);

            Assert.That(_frame.Events.Hits, Is.Empty, "precondition");
            PartsOf(_rig.Assets.AreaClip(_powerShot)!);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));

            Draw(Step);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "once, on the frame that first sees the tick");
        }

        /// <summary>The ring is the trail; what the blow does to the one it hits stays.</summary>
        [Test]
        public void AreaAttacker_NoTrail()
        {
            _sim.RequestDamage(_rat, 1, source: _hero);
            _sim.Tick();
            var area = AddArea(_bladeStorm, _heroPlace);
            Draw(Step);

            Assert.That(Shown(_clips.Trail), Is.Empty);
            PartsOf(_rig.Assets.AreaClip(_bladeStorm)!);
            Single(_clips.Impact);
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "ring, star, blood and dust");

            _sim.EntityManager.DestroyEntity(area);
            Draw(10f);
            Hit(_rat, _hero);
            Single(_clips.Trail);
        }

        /// <summary>A shot that bursts far off, while its shooter already swings a sword, takes nothing from that blow.</summary>
        [Test]
        public void BurstShooter_ItsBlowKeepsTheTrail()
        {
            _sim.RequestDamage(_rat, 1, source: _hero);
            _sim.Tick();
            AddArea(_powerShot, new float2(12.5f, 6.5f));
            Draw(Step);

            PartsOf(_rig.Assets.AreaClip(_powerShot)!);
            Single(_clips.Trail);
        }

        [TestCase("whirlwind")]
        [TestCase("no_such_skill")]
        public void Area_NoClip_TrailStays(string skill)
        {
            _sim.RequestDamage(_rat, 1, source: _hero);
            _sim.Tick();
            AddArea(new ContentId(skill), _heroPlace);
            Draw(Step);

            Single(_clips.Trail);
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "the blow's own effects alone");
        }

        [Test]
        public void Area_OtherLocation_NotShown()
        {
            _sim.Tick();
            AddArea(_bladeStorm, _heroPlace, _hero, locationIndex: _frame.Watched.Index + 1);
            Draw(Step);

            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        /// <summary>Every way on the screen, clockwise from straight up, exactly and near the next one: the left side mirrors the right.</summary>
        [TestCase(0f)]
        [TestCase(-10f)]
        [TestCase(10f)]
        public void Cone_SixteenWays_RightClipAndMirror(float offDegrees)
        {
            const int ways = 16;
            for (int way = 0; way < ways; way++)
            {
                _sim.Tick();
                var cone = AddArea(_cleave, _heroPlace, _hero, OnTheGround(way * 360f / ways + offDegrees));
                Draw(Step);

                int drawn = way <= ways / 2 ? way : ways - way;
                AssertArea(_rig.Assets.ConeClip(_cleave, drawn)!, FeetOf(_hero), way > ways / 2);
                Assert.That(_effects.ActiveCount, Is.EqualTo(1), $"way {way}");

                _sim.EntityManager.DestroyEntity(cone);
                Draw(10f);
            }
        }

        [Test]
        public void Limits_AreaBeforeTheRest()
        {
            _rig.Config.HitEffectMax = 1;
            Wound(_hero);
            _sim.RequestHeal(_hero, 5);
            _sim.RequestDamage(_rat, 1, source: _hero);
            _sim.Tick();
            AddArea(_bladeStorm, _heroPlace);
            Draw(Step);

            Assert.That(_frame.Events.Heals, Has.Count.EqualTo(1), "precondition: a heal too");
            PartsOf(_rig.Assets.AreaClip(_bladeStorm)!);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "nothing past the most");
        }

        [Test]
        public void KilledTarget_EffectsAtItsPlace()
        {
            var feet = FeetOf(_rat);
            float height = HitHeightOf(ViewOf(_rat).Look!);

            Hit(_rat, _hero, 100000);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: it fell");
            AssertAt(Single(_clips.Impact), feet + new Vector2(0f, height));
            SingleBlood();
            AssertAt(Single(_clips.Dust), feet);
            Single(_clips.Trail);
        }

        /// <summary>A unit gone from the field in the tick it was hit in (recalled): the event says where, the fallback look how high.</summary>
        [Test]
        public void TargetWithoutView_AtTheEventsPosition()
        {
            var place = new float2(9.5f, 7.5f);
            _sim.Tick();
            var gone = _sim.EntityManager.CreateEntity();
            AddHit(new HitEvent { Target = gone, Source = _hero, Amount = 1, TargetTeam = TeamKind.Players, Position = place + _frame.Watched.Origin });
            Draw(Step);

            Vector2 feet = _frame.Projection.ToView(place);
            AssertAt(Single(_clips.Dust), feet);
            AssertAt(Single(_clips.Impact), feet + new Vector2(0f, HitHeightOf(_rig.Config.FallbackLook)));
        }

        /// <summary>An attacker that falls in the tick of its own blow is still drawn: its swing keeps its trail.</summary>
        [Test]
        public void AttackerFellOnTheSameTick_TrailStays()
        {
            _sim.RequestDamage(_hero, 100000);

            Hit(_rat, _hero);

            Assert.That(_frame.Units.TryGetView(_hero, out _), Is.False, "precondition: the hero fell");
            Single(_clips.Trail);
        }

        [Test]
        public void SmallTarget_LowerImpact()
        {
            Hit(_rat, _hero);
            float onRat = Single(_clips.Impact).transform.localPosition.y - FeetOf(_rat).y;
            Draw(10f);
            Hit(_hero, _rat);
            float onHero = Single(_clips.Impact).transform.localPosition.y - FeetOf(_hero).y;

            Assert.That(onRat, Is.GreaterThan(0f).And.LessThan(onHero * 0.8f));
        }

        [Test]
        public void PoisonTick_CloudAtFeet_NoStarNoBlood()
        {
            var clip = _rig.Assets.TickClip(_poison);
            Assert.That(clip, Is.Not.Null, "precondition: poison ships with a cloud");

            // From its right, where a blow would throw the blood left.
            _sim.RequestDamage(_hero, 1, source: _rat, effectId: _poison);
            _sim.Tick();
            Draw(Step);

            var cloud = Single(clip!);
            AssertAt(cloud, FeetOf(_hero));
            Assert.That(cloud.flipX, Is.False);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "no star, no blood, no dust");
        }

        [TestCase("rage_fx")]
        [TestCase("no_such_effect")]
        public void EffectWithoutTickClip_NumberOnly(string effect)
        {
            _sim.RequestDamage(_rat, 1, source: _hero, effectId: new ContentId(effect));
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(1), "precondition: it was hurt");
            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        [Test]
        public void Heal_Shown_RegenerationNot()
        {
            _sim.Tick();
            var regeneration = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(regeneration, new HealEvent { Target = _hero, Amount = 1, IsRegeneration = true, LocationIndex = _frame.Watched.Index });
            Draw(Step);
            Assert.That(_frame.Events.Heals, Has.Count.EqualTo(1), "precondition: it regenerated");
            Assert.That(_effects.ActiveCount, Is.Zero);
            _sim.EntityManager.DestroyEntity(regeneration);

            Wound(_hero);
            _sim.RequestHeal(_hero, 5);
            _sim.Tick();
            Draw(Step);

            AssertLight(_clips.Heal, _hero);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));
        }

        /// <summary>Mana from a skill or a potion lights up whom it reaches; what regenerated has its number alone.</summary>
        [Test]
        public void Mana_Shown_RegenerationNot()
        {
            _sim.Tick();
            var regeneration = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(regeneration, new ManaEvent { Target = _hero, Amount = 1, IsRegeneration = true, LocationIndex = _frame.Watched.Index });
            Draw(Step);
            Assert.That(_frame.Events.Restores, Has.Count.EqualTo(1), "precondition: it regenerated");
            Assert.That(_effects.ActiveCount, Is.Zero);
            _sim.EntityManager.DestroyEntity(regeneration);

            _sim.SetMana(_hero, 0);
            _sim.RequestMana(_hero, 5);
            _sim.Tick();
            Draw(Step);

            AssertLight(_clips.Mana, _hero);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));
        }

        /// <summary>Several who heal one unit, or give it mana, in one tick light it up once; each unit has a light of its own.</summary>
        [Test]
        public void HelpedByThreeInOneTick_OneLightOfAKindEach()
        {
            Wound(_hero);
            _sim.EntityManager.SetHealth(_rat, 1);
            _sim.SetMana(_hero, 0);
            for (int i = 0; i < 3; i++)
            {
                _sim.RequestHeal(_hero, 2);
                _sim.RequestHeal(_rat, 2);
                _sim.RequestMana(_hero, 2);
            }

            _sim.Tick();
            Draw(Step);

            Assert.That((_frame.Events.Heals.Count, _frame.Events.Restores.Count), Is.EqualTo((6, 3)), "precondition: an event, and so a number, for each");
            Assert.That((CountLights(_clips.Heal), CountLights(_clips.Mana)), Is.EqualTo((2, 1)));
            Assert.That(_effects.ActiveCount, Is.EqualTo(3));

            _sim.RequestHeal(_hero, 2);
            _sim.Tick();
            Draw(Step);

            Assert.That(CountLights(_clips.Heal), Is.EqualTo(3), "the next tick's heal lights up the one who was given mana");
        }

        /// <summary>An effect lights up each unit it lands on, a character or an enemy, once.</summary>
        [Test]
        public void Landing_LightOnWhomItLandsOn_Once([Values(HealerContent.WarBlessingEffect, HealerContent.GuardBlessingEffect, "renewal_fx")] string effect, [Values] bool isCharacter)
        {
            var target = isCharacter ? _hero : _rat;
            var clip = _rig.Assets.LandingClip(new ContentId(effect));
            Assert.That(clip, Is.Not.Null, "precondition: it ships with a light");

            Land(target, effect);
            _sim.Tick();
            Draw(Step);

            AssertLight(clip!, target);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));

            Draw(Step);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "not again on the tick's next frame");
            _sim.Tick();
            Draw(Step);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "nor as it runs on");
        }

        [Test]
        public void Landing_StartsAnew_LightAgain()
        {
            Land(_hero, HealerContent.WarBlessingEffect);
            _sim.Tick(5);
            Draw(10f);
            Assert.That(_effects.ActiveCount, Is.Zero, "precondition: nothing of the first, whose tick no frame saw");

            Land(_hero, HealerContent.WarBlessingEffect);
            _sim.Tick();
            Draw(Step);

            AssertLight(_rig.Assets.LandingClip(_warBlessing)!, _hero);
        }

        /// <summary>A stronger one runs: the weaker is refused, and nothing shows.</summary>
        [Test]
        public void Landing_Refused_NoLight()
        {
            Land(_hero, HealerContent.WarBlessingEffect, level: 2);
            _sim.Tick();
            Draw(10f);
            Draw(10f);
            Assert.That(_effects.ActiveCount, Is.Zero, "precondition: the first light is over");

            Land(_hero, HealerContent.WarBlessingEffect, level: 1);
            _sim.Tick();
            Draw(Step);

            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        [Test]
        public void Landing_EffectWithoutALight_Nothing()
        {
            Land(_hero, "rage_fx");
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Units.Landings.Select(landing => landing.EffectId), Is.EqualTo(new[] { new ContentId("rage_fx") }), "precondition: it landed");
            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        [Test]
        public void Landing_OtherLocation_NotShown()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "cellar");
            _sim.Tick();
            Draw(Step);

            Land(other, HealerContent.WarBlessingEffect);
            _sim.Tick();
            Draw(Step);

            Assert.That(_sim.EntityManager.GetBuffer<ActiveEffect>(other, true).Length, Is.EqualTo(1), "precondition: it landed");
            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        /// <summary>The circle is under every unit, also one behind it; the body it is on stands between what climbs behind and before it.</summary>
        [Test]
        public void Light_CircleUnderTheUnit_BodyBetweenTheStrips()
        {
            var clip = _rig.Assets.LandingClip(_warBlessing)!;
            Land(_hero, HealerContent.WarBlessingEffect);
            _sim.Tick();
            Draw(Step);

            var parts = PartsOf(clip);
            AssertOnGround(parts[0]);
            var group = ViewOf(_hero).Root.GetComponentInChildren<SortingGroup>();
            Assert.That(SortingLayer.GetLayerValueFromID(parts[0].sortingLayerID), Is.LessThan(SortingLayer.GetLayerValueFromID(group.sortingLayerID)), "the circle's whole layer is under the units'");
            Assert.That(parts.Skip(1).Select(strip => IsBehind(strip, _hero)), Is.EqualTo(new[] { true, false }));
        }

        /// <summary>A hit of healing over time shows its effect's own clip at the feet, without the light of a cast heal; one without a clip the number alone.</summary>
        [Test]
        public void HealOverTime_ItsOwnClip_NoLight([Values] bool hasClip)
        {
            // Poison's cloud stands for any effect's clip: the event alone says that it healed.
            var effect = hasClip ? _poison : new ContentId("rage_fx");
            Wound(_hero);

            _sim.RequestHeal(_hero, 5, effect);
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Heals, Has.Count.EqualTo(1), "precondition: it was healed");
            Assert.That(_effects.ActiveCount, Is.EqualTo(hasClip ? 1 : 0));
            if (hasClip)
            {
                AssertAt(Single(_rig.Assets.TickClip(_poison)!), FeetOf(_hero));
            }
        }

        /// <summary>One healed and killed in the same tick just falls, as its flash does: no light from the corpse or the body.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void HealedAndFellInOneTick_NoLight(bool isCharacter)
        {
            var fallen = isCharacter ? _hero : _rat;
            _sim.EntityManager.SetHealth(fallen, 1);
            _sim.RequestHeal(fallen, 5);
            _sim.RequestDamage(fallen, 100000);
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Heals, Has.Count.EqualTo(1), "precondition: it was healed");
            Assert.That(_frame.Units.TryGetDrawn(fallen, out _), Is.True, "precondition: it lies there");
            Assert.That(_frame.Units.TryGetView(fallen, out _), Is.False, "precondition: it fell");
            Assert.That(CountLights(_clips.Heal), Is.Zero);
            Single(_clips.Dust);
        }

        /// <summary>Nor the light of mana or of an effect that came to it in that tick.</summary>
        [Test]
        public void HelpedAndFellInOneTick_NoLight()
        {
            _sim.SetMana(_hero, 0);
            _sim.RequestMana(_hero, 5);
            Land(_hero, HealerContent.WarBlessingEffect);
            Land(_rat, HealerContent.WarBlessingEffect);
            _sim.RequestDamage(_hero, 100000);
            _sim.RequestDamage(_rat, 100000);
            _sim.Tick();
            Draw(Step);

            Assert.That(_frame.Events.Restores, Has.Count.EqualTo(1), "precondition: it got the mana");
            Assert.That((_frame.Units.TryGetView(_hero, out _), _frame.Units.TryGetView(_rat, out _)), Is.EqualTo((false, false)), "precondition: they fell");
            Assert.That(Effects().Select(effect => effect.sortingLayerName), Has.All.EqualTo(_rig.Config.OverlayLayer), "the blows' alone");
        }

        /// <summary>The light over a dead member's body, once, on the frame that first sees it start to get up.</summary>
        [Test]
        public void RiseClip_AtBody()
        {
            var member = _sim.Hire("member", "warrior");
            var group = _sim.CreateGroup(_sim.Hire("other", "warrior"), member);
            _sim.SendGroup(group, "field");
            _sim.Teleport(member, _ratPlace + new float2(0f, 3f));
            _sim.Tick();
            _sim.RequestDamage(member, 100000);
            _sim.Tick();
            Draw(10f);
            Draw(10f);
            Assert.That(_effects.ActiveCount, Is.Zero, "precondition: nothing of its death");

            _sim.Queue(new ReviveRequest { Character = member, Percent = 30 });
            _sim.Tick();
            Draw(Step);

            var light = Single(_clips.Rise);
            var body = _sim.EntityManager.GetComponentData<Fallen>(member).Body;
            Assert.That(_frame.Bodies.TryGetView(body, out var view), Is.True, "precondition: its body is drawn");
            AssertAt(light, view!.Position);
            Assert.That(light.flipX, Is.False);
            Assert.That(light.sprite, Is.SameAs(_clips.Rise.Frames[0]));
            Assert.That(light.sortingLayerName, Is.EqualTo(_rig.Config.OverlayLayer), "over the body");
            AssertOrders();

            _sim.Tick();
            Draw(Step);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "once");
        }

        /// <summary>Each frame of the clip in its turn, then hidden, and the next hit takes the same objects.</summary>
        [Test]
        public void ClipOver_BackToPool()
        {
            Hit(_rat, _hero);
            var star = Single(_clips.Impact);
            float frameSeconds = 1f / _clips.Impact.FramesPerSecond;
            Assert.That(star.sprite, Is.SameAs(_clips.Impact.Frames[0]));

            Draw(frameSeconds + Step);
            Assert.That(star.sprite, Is.SameAs(_clips.Impact.Frames[1]));
            Draw(frameSeconds);
            Assert.That(star.sprite, Is.SameAs(_clips.Impact.Frames[2]));
            Draw(frameSeconds);

            Assert.That(star.gameObject.activeSelf, Is.False, "hidden after its last frame");
            SingleBlood();
            Draw(10f);
            Assert.That(_effects.ActiveCount, Is.Zero);
            int objects = _rig.Scene.ViewRoot.childCount;

            Hit(_rat, _hero);

            Assert.That(_effects.ActiveCount, Is.EqualTo(4));
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(objects), "taken from the pool");
        }

        /// <summary>Views that drew a mirrored bite and its blood draw a heal and a blow to the right as new ones do.</summary>
        [Test]
        public void ViewsTakenAgain_NothingLeftOfTheEffectBefore()
        {
            Hit(_hero, _rat);
            Assert.That(SingleBlood().flipX, Is.True, "precondition: mirrored");
            Draw(10f);
            Wound(_hero);
            _sim.RequestHeal(_hero, 5);

            Hit(_rat, _hero);

            Assert.That(_effects.ActiveCount, Is.EqualTo(5));
            AssertMirrored(false);
            foreach (var part in PartsOf(_clips.Heal))
            {
                Assert.That(part.sprite, Is.SameAs(_clips.Heal.Ground[0]).Or.SameAs(_clips.Heal.Strips[0].Frames[0]).Or.SameAs(_clips.Heal.Strips[1].Frames[0]));
            }

            foreach (var clip in new[] { _clips.Trail, _clips.Impact, _clips.Dust })
            {
                Assert.That(Single(clip).sprite, Is.SameAs(clip.Frames[0]));
            }

            AssertOrders();
        }

        [Test]
        public void Orders_OverUnits_BelowHealthBars()
        {
            Hit(_rat, _hero);

            Assert.That(Effects(), Has.Count.EqualTo(4), "precondition");
            foreach (var renderer in Effects())
            {
                Assert.That(renderer.sortingLayerName, Is.EqualTo(_rig.Config.OverlayLayer));
                Assert.That(renderer.sortingOrder, Is.LessThan(0), "below the health bars");
            }

            AssertOrders();
        }

        /// <summary>An effect plays where it started; the one it is on walks on.</summary>
        [Test]
        public void UnitsMoved_EffectsStay()
        {
            Hit(_rat, _hero);
            var places = Effects().ToDictionary(renderer => renderer, renderer => renderer.transform.position);
            Assert.That(places, Has.Count.EqualTo(4), "precondition");

            _sim.Teleport(_rat, _ratPlace + new float2(0.5f, 0f));
            _sim.Teleport(_hero, _heroPlace + new float2(0.5f, 0f));
            _sim.Tick();
            Draw(Step);

            Assert.That(Effects(), Is.EquivalentTo(places.Keys));
            foreach (var (renderer, place) in places)
            {
                Assert.That(renderer.transform.position, Is.EqualTo(place));
            }
        }

        [Test]
        public void Paused_Stands()
        {
            Hit(_rat, _hero);
            Draw(1.5f / _clips.Impact.FramesPerSecond);
            var sprites = Effects().Select(renderer => renderer.sprite).ToList();

            Draw(0f);
            Draw(0f);

            Assert.That(Single(_clips.Impact).sprite, Is.SameAs(_clips.Impact.Frames[1]), "precondition: it plays");
            Assert.That(Effects().Select(renderer => renderer.sprite), Is.EqualTo(sprites));
        }

        [Test]
        public void Limits_BloodAndDustStopFirst()
        {
            _rig.Config.HitDebrisMax = 4;
            _rig.Config.HitEffectMax = 6;
            Hit(_rat, _hero);
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "precondition: trail, star, blood, dust");

            Hit(_rat, _hero);
            Assert.That(Shown(_clips.Trail), Has.Count.EqualTo(2));
            Assert.That(Shown(_clips.Impact), Has.Count.EqualTo(2));
            Assert.That(Shown(_clips.Dust), Has.Count.EqualTo(1), "no more dust");
            Assert.That(_clips.Blood.Sum(blood => Shown(blood).Count), Is.EqualTo(1), "no more blood");

            _sim.RequestDamage(_hero, 1, source: _rat, effectId: _poison);
            Hit(_rat, _hero);
            Assert.That(_effects.ActiveCount, Is.EqualTo(6), "nothing past the most");
        }

        /// <summary>In one crowded tick the trails and stars are drawn, not the first hits' blood.</summary>
        [Test]
        public void Limits_TrailsAndStarsBeforeBloodInOneTick()
        {
            _rig.Config.HitDebrisMax = 4;
            _rig.Config.HitEffectMax = 4;
            var other = SpawnOtherRat();
            _sim.RequestDamage(other, 1, source: _hero);
            _sim.RequestDamage(_hero, 1, source: _rat);

            Hit(_rat, _hero);

            Single(_clips.Trail);
            Assert.That(Shown(_clips.Impact), Has.Count.EqualTo(3));
            Assert.That(_effects.ActiveCount, Is.EqualTo(4));
        }

        /// <summary>At the most the lights on whom it helps are drawn, not the same tick's trails and stars.</summary>
        [Test]
        public void Limits_LightsBeforeTrailsAndStars()
        {
            _rig.Config.HitEffectMax = 4;
            Wound(_hero);
            _sim.SetMana(_hero, 0);
            _sim.RequestHeal(_hero, 5);
            _sim.RequestMana(_hero, 5);
            Land(_hero, HealerContent.WarBlessingEffect);
            _sim.RequestDamage(_rat, 1, source: _hero);
            _sim.Tick();
            AddRise();
            Draw(Step);

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(1), "precondition: a blow too");
            Single(_clips.Rise);
            Assert.That((CountLights(_clips.Heal), CountLights(_clips.Mana), CountLights(_rig.Assets.LandingClip(_warBlessing)!)), Is.EqualTo((1, 1, 1)));
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "nothing past the most");
        }

        /// <summary>Ten blessed at once, each struck by a mage's burst among them in the same tick: under the shipped limits all of it shows.</summary>
        [Test]
        public void Limits_BlessedGroupUnderABurst_NothingLost()
        {
            var shipped = new ShippedPresentation().LoadConfig();
            _rig.Config.HitEffectMax = shipped.HitEffectMax;
            _rig.Config.HitDebrisMax = shipped.HitDebrisMax;
            var blessed = Enumerable.Range(0, 10).Select(i => _sim.SpawnEnemy("rat", "field", new float2(4.5f + i, 10.5f))).ToList();
            _sim.Tick();
            Draw(1f);
            foreach (var unit in blessed)
            {
                Land(unit, HealerContent.WarBlessingEffect);
                _sim.RequestDamage(unit, 1, source: _hero, shotWay: new float2(1f, 0f), skillId: _fireball);
            }

            _sim.Tick();
            AddArea(_fireball, new float2(9f, 10.5f));
            Draw(Step);

            Assert.That(CountLights(_rig.Assets.LandingClip(_warBlessing)!), Is.EqualTo(10));
            Assert.That(CountLights(_rig.Assets.AreaClip(_fireball)!), Is.EqualTo(1));
            Assert.That(Shown(_clips.Impact), Has.Count.EqualTo(10));
            Assert.That(Shown(_clips.Dust), Has.Count.EqualTo(10));
            Assert.That(_effects.ActiveCount, Is.EqualTo(41), "a light, a star, blood and dust for each, and the burst");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WatchedChanged_Released(bool toHub)
        {
            var otherGroup = _sim.CreateGroup(_sim.Hire("other", "warrior"));
            _sim.SendGroup(otherGroup, "cellar");
            _sim.Tick();
            Draw(1f);
            Hit(_rat, _hero);
            Assert.That(_effects.ActiveCount, Is.EqualTo(4), "precondition");

            _sim.Observe(toHub ? Entity.Null : otherGroup);
            _sim.Tick();
            Draw(Step);

            Assert.That(_effects.ActiveCount, Is.Zero);
            Assert.That(Effects(), Is.Empty);
        }

        /// <summary>A config without blood, or with an effect not filled in: the hit has the rest.</summary>
        [Test]
        public void NoBloodAndUnfinishedClips_TheRestShown()
        {
            _clips.Blood = new SpriteClip[0];
            _clips.Dust = new SpriteClip();
            _clips.Impact = new SpriteClip { Frames = new Sprite[] { null! } };
            RebuildEffects();

            Hit(_rat, _hero);

            Single(_clips.Trail);
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void Disposed_ObjectsGone()
        {
            Hit(_rat, _hero);
            Draw((_clips.Impact.Frames.Length + 0.5f) / _clips.Impact.FramesPerSecond);
            Assert.That(_effects.ActiveCount, Is.InRange(1, 3), "precondition: shown and pooled ones");
            var effects = _rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer => renderer.transform.parent == _rig.Scene.ViewRoot).ToList();
            Assert.That(effects, Has.Count.EqualTo(4), "precondition");

            _effects.Dispose();

            Assert.That(effects.All(renderer => renderer == null), Is.True);
        }

        [Test]
        public void Prewarmed_AsManyEffectsAtOnce_MakeNoObject()
        {
            // What this hit shows: the trails, the stars and the debris.
            const int count = 7;
            _rig.Config.HitEffectPrewarm = count;
            int before = _rig.Scene.ViewRoot.childCount;

            _effects.Prewarm();

            int objects = _rig.Scene.ViewRoot.childCount;
            Assert.That(objects, Is.EqualTo(before + count), "made at the start");
            Assert.That((_effects.ActiveCount, Effects().Count), Is.EqualTo((0, 0)), "none is shown before the first hit");
            _sim.RequestDamage(_hero, 1, source: _rat);
            Hit(_rat, _hero);
            Assert.That(_effects.ActiveCount, Is.EqualTo(count), "precondition: as many as the prewarm made");
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(objects), "taken from the pool");
        }

        [Test]
        public void SteadyFrame_NoAllocation()
        {
            // The same tick once before: its views are in the pool, more of them than the wave takes, so it changes their layer.
            QueueFullTick();
            _sim.Tick();
            AddAreaAndRise(_bladeStorm);
            Draw(Step);
            Draw(10f);

            QueueFullTick();
            _sim.Tick();
            AddAreaAndRise(_taunt);
            _now += Step;
            _frame.Observe(_now);
            _frame.Sync(_now);
            Assert.That((_frame.Events.Hits.Count, _frame.Events.Heals.Count), Is.EqualTo((3, 1)), "precondition: a bite, a blow, a poison tick and a heal");
            Assert.That((_frame.Events.Areas.Count, _frame.Events.Rises.Count), Is.EqualTo((1, 1)), "precondition: a wave and a rise");
            Assert.That((_frame.Events.Restores.Count, _frame.Units.Landings.Count), Is.EqualTo((1, 1)), "precondition: mana and a blessing");
            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory(), "every kind shown");
            Assert.That(_effects.ActiveCount, Is.EqualTo(13), "precondition: they were");
            Assert.That((CountLights(_rig.Assets.AreaClip(_taunt)!), CountLights(_clips.Heal), CountLights(_clips.Mana), CountLights(_rig.Assets.LandingClip(_warBlessing)!)), Is.EqualTo((1, 1, 1, 1)), "precondition: all on the ground");
            _now += 1f / _clips.Impact.FramesPerSecond;
            _frame.Observe(_now);
            _frame.Sync(_now);
            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory(), "the next frames of the clips");
            _now += 10f;
            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory(), "the end");
            Assert.That(_effects.ActiveCount, Is.Zero, "precondition: over");
            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory(), "nobody was hit");
        }

        [Test]
        public void Areas_NoAllocation()
        {
            // The same tick once before: its views are in the pool.
            QueueAreas();
            Draw(Step);
            Draw(10f);

            QueueAreas();
            _now += Step;
            _frame.Observe(_now);
            _frame.Sync(_now);
            Assert.That(() => _effects.Sync(_now), Is.Not.AllocatingGCMemory());
            Assert.That(_effects.ActiveCount, Is.EqualTo(6), "precondition: the ring, the cone, the burst and a hit's three");
        }

        /// <summary>Shows an effect of a kind in a new tick, sees it drawn as its kind is, and returns its objects.</summary>
        private List<SpriteRenderer> ShowAndAssert(EffectKind kind)
        {
            if (kind == EffectKind.OverUnits)
            {
                Hit(_hero, _rat);
                AssertOrders();
                Assert.That(Effects().Select(effect => effect.sortingLayerName), Has.All.EqualTo(_rig.Config.OverlayLayer));
                Assert.That(Effects().Select(effect => effect.sharedMaterial), Has.All.SameAs(MaterialOf(false)));
                AssertMirrored(true);
                return Effects();
            }

            var skill = kind == EffectKind.OnGround ? _taunt : _bladeStorm;
            _sim.Tick();
            var area = AddArea(skill, _heroPlace);
            Draw(Step);
            AssertArea(_rig.Assets.AreaClip(skill)!, FeetOf(_hero), false);
            _sim.EntityManager.DestroyEntity(area);
            return Effects();
        }

        /// <summary>
        /// The one object of each part drawn now, the ground's first, then the strips from the far one to the near one. All
        /// strips share one empty sprite, so they are told apart by their places.
        /// </summary>
        private List<SpriteRenderer> PartsOf(AreaClip clip)
        {
            var strips = Effects().Where(effect => effect.sortingLayerName == _rig.Config.UnitLayer).OrderByDescending(effect => effect.transform.localPosition.y).ToList();
            Assert.That(strips, Has.Count.EqualTo(clip.Strips.Length), "one object a strip");
            for (int i = 0; i < strips.Count; i++)
            {
                Assert.That(clip.Strips[i].Frames, Has.Member(strips[i].sprite), "each plays its own frames");
            }

            var ground = Effects().Where(effect => effect.sortingLayerName == _rig.Config.GroundLayer).ToList();
            Assert.That(ground, Has.Count.EqualTo(clip.Ground.Length > 0 ? 1 : 0), "one object on the ground");
            Assert.That(ground.All(part => clip.Ground.Contains(part.sprite)), Is.True, "it plays the ground's frames");
            return ground.Concat(strips).ToList();
        }

        /// <summary>Its ground part lies at the place under everything, each strip stands among the units at its own.</summary>
        private void AssertArea(AreaClip clip, Vector2 place, bool isMirrored)
        {
            var parts = PartsOf(clip);
            Assert.That(parts.Select(part => part.flipX), Has.All.EqualTo(isMirrored));
            if (clip.Ground.Length > 0)
            {
                AssertAt(parts[0], place);
                AssertOnGround(parts[0]);
                parts.RemoveAt(0);
            }

            for (int i = 0; i < parts.Count; i++)
            {
                AssertAt(parts[i], place + new Vector2(0f, clip.Strips[i].Place));
                Assert.That((parts[i].sortingLayerName, parts[i].sortingOrder), Is.EqualTo((_rig.Config.UnitLayer, 0)), "as the units' own groups");
                Assert.That(parts[i].spriteSortPoint, Is.EqualTo(SpriteSortPoint.Pivot), "by its place, not its picture's middle");
                Assert.That(parts[i].sharedMaterial, Is.SameAs(_rig.SortedSpriteMaterial.Material), "in the units' batches");
            }
        }

        /// <summary>One of each: the hit's clip as high up the body as a star, the struck one's where the feet were.</summary>
        private void AssertClipsOfSmash(SkillAsset smash, Vector2 feet, float height, bool isMirrored)
        {
            var wound = Single(smash.HitClip);
            AssertAt(wound, feet + new Vector2(0f, height));
            Assert.That(wound.flipX, Is.EqualTo(isMirrored));
            AssertArea(smash.StruckClip, feet, isMirrored);
        }

        /// <summary>The one light drawn now is the clip's, at the unit's feet: its circle under everything, its strips among the units.</summary>
        private void AssertLight(AreaClip clip, Entity unit)
        {
            AssertArea(clip, FeetOf(unit), false);
        }

        /// <summary>How many of the clip play now, by their parts on the ground.</summary>
        private int CountLights(AreaClip clip)
        {
            return Effects().Count(effect => effect.sortingLayerName == _rig.Config.GroundLayer && clip.Ground.Contains(effect.sprite));
        }

        /// <summary>An effect for the next tick.</summary>
        private void Land(Entity target, string effect, int level = 1)
        {
            _sim.Queue(new ApplyEffectRequest { Target = target, EffectId = new ContentId(effect), ChancePermille = 1000, Level = level, PowerPercent = 100 });
        }

        /// <summary>Whether a strip is drawn before a unit: on one layer and in one order the higher on the screen comes first (GraphicsSettings' sort axis).</summary>
        private bool IsBehind(SpriteRenderer strip, Entity unit)
        {
            var group = ViewOf(unit).Root.GetComponentInChildren<SortingGroup>();
            Assert.That((strip.sortingLayerID, strip.sortingOrder), Is.EqualTo((group.sortingLayerID, group.sortingOrder)), "sorted by the place alone");
            return strip.transform.position.y > group.transform.position.y;
        }

        /// <summary>What an effect is drawn with: one over the units with the material a sprite renderer comes with.</summary>
        private Material MaterialOf(bool isOnGround)
        {
            if (isOnGround)
            {
                return _rig.Config.GroundAreaMaterial;
            }

            var plain = new GameObject("Plain");
            try
            {
                return plain.AddComponent<SpriteRenderer>().sharedMaterial;
            }
            finally
            {
                Object.DestroyImmediate(plain);
            }
        }

        private void AssertOnGround(SpriteRenderer effect)
        {
            Assert.That((effect.sortingLayerName, effect.sortingOrder), Is.EqualTo((_rig.Config.GroundLayer, _rig.Config.AimOrder)));
            Assert.That(effect.sharedMaterial, Is.SameAs(MaterialOf(true)), "seen in tall grass");
        }

        /// <summary>The rat's cell alone is water; the hero stands ashore.</summary>
        private void PutTheRatInTheShallows(TestMaps maps)
        {
            var map = maps.Create(new int2(20, 20));
            maps.Paint(map.Ground, (int2)math.floor(_ratPlace), maps.CreateWaterTile("shallow_tile", WaterDepth.Shallow, maps.CreateWaterLook("marsh"), maps.GroundTile));
            var ground = new GroundTiles();
            ground.Read(map.Ground);
            _rig.Waters.Draw(map, ground);
            _rig.Waters.Finish();
        }

        /// <summary>From now on the effects know this one skill alone, with both clips of a hit: no shipped one is a blow with them.</summary>
        private SkillAsset GiveSmashItsClips()
        {
            var smash = Create<SkillAsset>("smash");
            smash.HitClip = _rig.Assets.HitClip(_spark)!;
            smash.StruckClip = _rig.Assets.AreaClip(_fireball)!;
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(smash);
            _effects.Dispose();
            _effects = CreateEffects(new ContentAssetIndex(catalog));
            return smash;
        }

        private T Create<T>(string name)
            where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            _created.Add(asset);
            return asset;
        }

        private HitEffects CreateEffects(ContentAssetIndex? assets = null)
        {
            return new HitEffects(_frame.Events, _frame.Watched, _frame.Units, new HitWays(_frame.Units, _frame.Projection), _rig.Looks, assets ?? _rig.Assets, _frame.Projection, _rig.Waters, _rig.Scene, _rig.Config, _rig.SortedSpriteMaterial, _rig.Destroyer);
        }

        /// <summary>The config's clips are read when the effects are made.</summary>
        private void RebuildEffects()
        {
            _effects.Dispose();
            _effects = CreateEffects();
        }

        /// <summary>A bite, a critical blow, a poison tick, a heal, mana and a blessing for the next tick.</summary>
        private void QueueFullTick()
        {
            Wound(_hero);
            _sim.SetMana(_hero, 0);
            _sim.RequestMana(_hero, 5);
            Land(_hero, HealerContent.WarBlessingEffect);
            _sim.EntityManager.SetHealth(_rat, 20);
            _sim.RequestHeal(_hero, 5);
            _sim.RequestDamage(_hero, 1, source: _rat, effectId: _poison);
            _sim.RequestDamage(_hero, 1, source: _rat);
            _sim.RequestDamage(_rat, 1, isCritical: true, source: _hero);
        }

        /// <summary>
        /// An area, nobody's, so that no attacker loses its trail to it, and a dead member that starts to get up, in the tick just
        /// run; gone with the next.
        /// </summary>
        private void AddAreaAndRise(ContentId skill)
        {
            _sim.EntityManager.AddComponent<SimEvent>(AddArea(skill, _heroPlace, Entity.Null));
            AddRise();
        }

        /// <summary>A dead member gets up at the rat's place in the newest tick.</summary>
        private void AddRise()
        {
            var entityManager = _sim.EntityManager;
            var rise = entityManager.CreateEntity(typeof(RiseEvent), typeof(SimEvent));
            entityManager.SetComponentData(rise, new RiseEvent { LocationIndex = _frame.Watched.Index, Position = _ratPlace + _frame.Watched.Origin });
        }

        /// <summary>A new tick with one blow and one area of every kind; those of the tick before are gone.</summary>
        private void QueueAreas()
        {
            using (var old = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<AreaHitEvent>()))
            {
                _sim.EntityManager.DestroyEntity(old);
            }

            _sim.RequestDamage(_rat, 1, source: _hero);
            _sim.Tick();
            AddArea(_bladeStorm, _heroPlace);
            AddArea(_cleave, _heroPlace, _hero, new float2(-1f, 0f));
            AddArea(_powerShot, _ratPlace);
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

        /// <summary>As <see cref="Hit"/>, a blow that two swords turned aside.</summary>
        private void Parry(Entity target, Entity source)
        {
            _sim.RequestDamage(target, 0, source: source, isParried: true);
            _sim.Tick();
            Draw(Step);
        }

        /// <summary>As <see cref="Hit"/>, a blow of the skill of <see cref="GiveSmashItsClips"/>.</summary>
        private void Smash(Entity target, Entity source, int amount = 1, bool isBlocked = false, float2? shotWay = null)
        {
            _sim.RequestDamage(target, amount, source: source, shotWay: shotWay, skillId: _smash, isBlocked: isBlocked);
            _sim.Tick();
            Draw(Step);
        }

        /// <summary>The hero holds the item beside its sword, drawn, and stands facing one side.</summary>
        private void GiveOffHand(string item, bool isFacingLeft)
        {
            Equip(_hero, item, EquipmentSlotKind.OffHand);
            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(isFacingLeft ? -0.25f : 0.25f, 0f));
            _sim.Tick();
            Draw(Step);
            _sim.Tick();
            Draw(1f);
            Assert.That(ViewOf(_hero).Facing, Is.EqualTo(isFacingLeft ? Facing.Left : Facing.Right), "precondition");
        }

        /// <summary>A hit's event in the watched field, as the tick just run would have written it.</summary>
        private void AddHit(HitEvent hit)
        {
            hit.LocationIndex = _frame.Watched.Index;
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), hit);
        }

        /// <summary>The hero's area, as <see cref="AddHit"/> adds a hit.</summary>
        private Entity AddArea(ContentId skill, float2 place)
        {
            return AddArea(skill, place, _hero);
        }

        /// <param name="direction">A cone's way along the ground; zero for a round area.</param>
        /// <param name="locationIndex">The watched location when null.</param>
        private Entity AddArea(ContentId skill, float2 place, Entity source, float2 direction = default, int? locationIndex = null)
        {
            var area = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(area, new AreaHitEvent
            {
                Source = source,
                SkillId = skill,
                LocationIndex = locationIndex ?? _frame.Watched.Index,
                Position = place + _frame.Watched.Origin,
                Direction = direction,
                IsShot = skill == _powerShot,
            });
            return area;
        }

        /// <summary>The way along the ground that goes this way on the screen, in degrees clockwise from straight up.</summary>
        private float2 OnTheGround(float screenDegrees)
        {
            var axes = _frame.Projection.Axes();
            math.sincos(math.radians(screenDegrees), out float right, out float up);
            var toScreen = new float2x2(axes.AlongX, axes.AlongY);
            return math.normalize(math.mul(math.inverse(toScreen), new float2(right, up)));
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        private void Draw(float seconds)
        {
            _now += seconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
            _effects.Sync(_now);
        }

        /// <summary>A new tick, drawn, in which the hero started a swing of a skill at the rat that lands in the next one.</summary>
        private void StartSwing(ContentId skill) => StartSwing(skill, _hero, _rat);

        private void StartSwing(ContentId skill, Entity user, Entity target)
        {
            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(user, new Swing { SkillId = skill, Target = target, StartTick = tick, ImpactTick = tick + 1 });
            _sim.EntityManager.SetComponentEnabled<Swing>(user, true);
            Draw(Step);
            // Ended by hand, so that the simulation adds no hit of its own.
            _sim.EntityManager.SetComponentEnabled<Swing>(user, false);
        }

        /// <summary>After a tick: the unit views see a direct write only when it is newer than their last walk.</summary>
        private void Equip(Entity character, string item, EquipmentSlotKind slot)
        {
            _sim.Tick();
            _sim.Equip(character, item, default(EquipmentLayout).SlotOf(slot));
        }

        private void Unequip(Entity character, EquipmentSlotKind slot)
        {
            _sim.Tick();
            var equipment = _sim.EntityManager.GetBuffer<EquipmentSlot>(character);
            equipment[default(EquipmentLayout).SlotOf(slot)] = new EquipmentSlot { Kind = slot };
        }

        private void Wound(Entity unit)
        {
            _sim.EntityManager.SetHealth(unit, 20);
        }

        private Entity SpawnOtherRat()
        {
            return Spawn("rat", _ratPlace + new float2(2f, 0f));
        }

        private Entity Spawn(string enemy, float2 place)
        {
            var unit = _sim.SpawnEnemy(enemy, "field", place);
            _sim.Tick();
            Draw(1f);
            return unit;
        }

        private UnitView ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, $"{unit} has a view");
            return view!;
        }

        private Vector2 FeetOf(Entity unit)
        {
            return ViewOf(unit).Root.transform.localPosition;
        }

        private float HitHeightOf(BodyLook look)
        {
            return look.MeasuredFrame.yMax * _rig.Config.HitHeightShare;
        }

        /// <summary>The renderers of the effects drawn now: right under the view root, where units and texts have none.</summary>
        private List<SpriteRenderer> Effects()
        {
            var effects = new List<SpriteRenderer>();
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent<SpriteRenderer>(out var renderer))
                {
                    effects.Add(renderer);
                }
            }

            return effects;
        }

        private List<SpriteRenderer> Shown(SpriteClip clip)
        {
            return Effects().Where(renderer => clip.Frames.Contains(renderer.sprite)).ToList();
        }

        private SpriteRenderer Single(SpriteClip clip)
        {
            var shown = Shown(clip);
            Assert.That(shown, Has.Count.EqualTo(1), "one effect of the clip");
            return shown[0];
        }

        private SpriteRenderer SingleBlood()
        {
            var shown = _clips.Blood.SelectMany(Shown).ToList();
            Assert.That(shown, Has.Count.EqualTo(1), "one splash of blood");
            return shown[0];
        }

        private void AssertAt(SpriteRenderer effect, Vector2 place)
        {
            Assert.That(Vector2.Distance(effect.transform.localPosition, place), Is.LessThan(Near), $"{effect.transform.localPosition} is at {place}");
        }

        private void AssertMirrored(bool isMirrored)
        {
            var effects = Effects();
            Assert.That(effects, Is.Not.Empty);
            foreach (var effect in effects)
            {
                Assert.That(effect.flipX, Is.EqualTo(isMirrored), effect.sprite.name);
            }
        }

        /// <summary>Of those over the units: the trails and rises over the blood and the dust, the stars over all.</summary>
        private void AssertOrders()
        {
            var debris = _clips.Blood.Append(_clips.BloodCrit).Append(_clips.Dust).SelectMany(clip => clip.Frames).ToHashSet();
            var stars = _clips.Impact.Frames.Concat(_clips.ImpactCrit.Frames).ToHashSet();
            foreach (var effect in Effects().Where(effect => effect.sortingLayerName == _rig.Config.OverlayLayer))
            {
                int order = _rig.Config.HitEffectOrder + (debris.Contains(effect.sprite) ? 0 : stars.Contains(effect.sprite) ? 2 : 1);
                Assert.That(effect.sortingOrder, Is.EqualTo(order));
            }
        }
    }
}
