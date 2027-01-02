using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    public sealed class UnitViewsTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        // A skill of two hits, this many ticks apart.
        private const string Twin = "twin";
        // The same with a motion of its own.
        private const string DoubleStrike = "double_strike";
        private const int HitInterval = 3;
        // Drawn with the shipped bandit's looks.
        private const string Bandit = "bandit";
        private const int ChilledTicks = 20;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private readonly List<Bodies> _bodies = new List<Bodies>();
        private PresentationFrame _frame = null!;
        private Entity _hero;
        private Entity _group;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            var content = new ChargeContent().Add(new StunContent().Add(new TestContent().Create()));
            foreach (string key in new[] { Twin, DoubleStrike })
            {
                content.Skills.Add(new SkillDefinition { Key = key, Target = SkillTarget.Enemy, Range = 0.5f, HitCount = 2, HitIntervalTicks = HitInterval, CooldownTicks = 10, DamagePercent = 100 });
            }

            content.Enemies.Add(new EnemyDefinition
            {
                Key = Bandit,
                BodyRadius = 0.3f,
                Stats = new StatBlock { MaxHp = 30, Attack = 6, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                BasicAttackSkill = "bite",
                LootTable = "bandit_loot",
                AggroRange = 5f,
                LeashRange = TestContent.WholeMapLeash,
            });
            content.LootTables.Add(new LootTableDefinition { Key = "bandit_loot", Entries = new List<LootEntryDefinition> { new LootEntryDefinition { Item = "rat_tail", ChancePermille = 1000, Min = 1, Max = 1 } } });
            // Drawn with the shipped effect's tint.
            content.Effects.Add(new EffectDefinition { Key = ArcaneArcherContent.Chilled, IsDebuff = true, DurationTicks = ChilledTicks });
            _sim = new SimTestWorld(content);
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            foreach (var bodies in _bodies)
            {
                bodies.Dispose();
            }

            _bodies.Clear();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void WatchedUnits_GetViewsAtTheirPositions()
        {
            var rat = _sim.TickUntilEnemyIn("field");

            DrawAtAlpha(1f);

            var units = UnitsIn("field");
            Assert.That(units, Has.Member(_hero).And.Member(rat));
            Assert.That(VisibleEntities(), Is.EquivalentTo(units));
            Assert.That(ActiveViewCount(), Is.EqualTo(units.Count));
            foreach (var unit in units)
            {
                AssertViewAt(unit, _sim.LocalPosition(unit));
            }

            var hero = FindVisible(_hero);
            Assert.That(hero.IsCharacter, Is.True);
            Assert.That(hero.Team, Is.EqualTo(TeamKind.Players));
            var bounds = _rig.Looks.PickBoundsOf(_rig.ShippedBodyOf(_sim, _hero));
            var feet = _frame.Projection.ToView(hero.LocalPosition);
            Assert.That(hero.Feet.x, Is.EqualTo(feet.x).Within(1e-5f), "drawn at the newest tick's position at alpha 1");
            Assert.That(hero.Feet.y, Is.EqualTo(feet.y).Within(1e-5f));
            Assert.That(hero.PickBounds.x, Is.EqualTo(feet.x + bounds.x).Within(1e-5f), "the look's pick bounds on the feet");
            Assert.That(hero.PickBounds.y, Is.EqualTo(feet.y + bounds.y).Within(1e-5f));
            Assert.That(hero.PickBounds.width, Is.EqualTo(bounds.width).Within(1e-5f));
            Assert.That(hero.PickBounds.height, Is.EqualTo(bounds.height).Within(1e-5f));
            Assert.That(math.distance(hero.LocalPosition, _sim.LocalPosition(_hero)), Is.LessThan(1e-5f));
            Assert.That(FindVisible(rat).IsCharacter, Is.False);
            Assert.That(FindVisible(rat).Team, Is.EqualTo(TeamKind.Enemies));
        }

        [Test]
        public void Views_InterpolateBetweenTicks()
        {
            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var before = _sim.LocalPosition(_hero);

            _sim.Tick();
            var after = _sim.LocalPosition(_hero);
            Assert.That(math.distance(before, after), Is.GreaterThan(0.01f), "the hero moves in one tick");
            DrawAtAlpha(0.5f);

            AssertViewAt(_hero, math.lerp(before, after, 0.5f));
        }

        [Test]
        public void WalkingUnit_PickedWhereItIsDrawn()
        {
            var pointer = new WorldPointer(_rig.Scene, _frame.Projection, _frame.Watched, _frame.Units);
            var middle = _rig.Scene.ViewRoot.TransformPoint(_frame.Projection.ToView(new float2(10f, 10f)));
            _rig.Scene.Camera.transform.position = new Vector3(middle.x, middle.y, -10f);
            _rig.Scene.Camera.orthographicSize = 12f;
            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            _sim.Tick();
            DrawAtAlpha(0.5f);
            var bounds = _rig.Looks.PickBoundsOf(_rig.ShippedBodyOf(_sim, _hero));
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out var drawnFeet), Is.True);
            var drawn = new Rect(drawnFeet.x + bounds.x, drawnFeet.y + bounds.y, bounds.width, bounds.height);
            var newestFeet = _frame.Projection.ToView(_sim.LocalPosition(_hero));
            var newest = new Rect(newestFeet.x + bounds.x, newestFeet.y + bounds.y, bounds.width, bounds.height);
            // The drawn area's corner trailing the move: inside the drawn sprite, outside the newest tick's area.
            var step = newest.center - drawn.center;
            var trailing = new Vector2(
                step.x > 0f ? drawn.xMin + 0.01f * drawn.width : drawn.xMax - 0.01f * drawn.width,
                step.y > 0f ? drawn.yMin + 0.01f * drawn.height : drawn.yMax - 0.01f * drawn.height);
            Assert.That(newest.Contains(trailing), Is.False, "precondition: outside the newest tick's area");

            var hit = pointer.Pick(_rig.ToScreen(trailing));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.OwnCharacter));
            Assert.That(hit.Unit, Is.EqualTo(_hero));
        }

        [Test]
        public void SeveralTicksInOneFrame_NoOvershoot()
        {
            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var before = _sim.LocalPosition(_hero);

            _sim.Tick(3);
            var newest = _sim.LocalPosition(_hero);
            Assert.That(math.distance(before, newest), Is.GreaterThan(0.01f), "the hero moves");
            Assert.That(math.distance(before, newest), Is.LessThan(_rig.Config.SnapDistance), "a slide, not a snap");

            // Halfway through: between the last drawn tick and the newest one.
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + TickSeconds * 0.5f);
            AssertViewAt(_hero, math.lerp(before, newest, 0.5f));

            // A long frame: never past the newest position.
            _frame.Sync(_now + 10f);
            AssertViewAt(_hero, newest);
        }

        [Test]
        public void FarJump_Snaps()
        {
            DrawAtAlpha(1f);

            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(10f, 0f));
            _sim.Tick();
            DrawAtAlpha(0f);

            AssertViewAt(_hero, _sim.LocalPosition(_hero));
        }

        [Test]
        public void HealthBar_ShowsHealthFraction()
        {
            _sim.EntityManager.SetHealth(_hero, _sim.EntityManager.MaxHealthOf(_hero) / 2);

            DrawAtAlpha(1f);

            var view = ViewOf(_hero);
            var fill = view.transform.Find("HealthBar/Fill");
            Assert.That(fill.localScale.x, Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void HealthBar_EmptyWhenMaxHpIsZero()
        {
            var stats = _sim.EntityManager.GetComponentData<FinalStats>(_hero);
            stats.Value.MaxHp = 0;
            _sim.EntityManager.SetComponentData(_hero, stats);

            DrawAtAlpha(1f);

            Assert.That(ViewOf(_hero).transform.Find("HealthBar/Fill").localScale.x, Is.EqualTo(0f));
        }

        [Test]
        public void Body_DrawnAtItsSpriteSize_HealthBarAboveItsFrame()
        {
            var rat = _sim.TickUntilEnemyIn("field");

            DrawAtAlpha(1f);

            var look = ShippedEnemy("rat").Look;
            var layers = ViewOf(rat).transform.Find("Sorted/Layers");
            var body = BodyOf(rat);
            Assert.That(look.Idle.Frames, Has.Member(body.sprite));
            Assert.That(body.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(layers.localScale, Is.EqualTo(Vector3.one));
            Assert.That(body.bounds.size.x, Is.EqualTo(body.sprite.bounds.size.x).Within(1e-4f), "drawn at the sprite's own size");
            Assert.That(body.sortingLayerName, Is.EqualTo(_rig.Config.UnitLayer));
            // The group sorts the unit's layers as one, at the feet, so a prop in front covers all of them.
            var group = layers.parent.GetComponent<SortingGroup>();
            Assert.That(group, Is.Not.Null);
            Assert.That(group.sortingLayerName, Is.EqualTo(_rig.Config.UnitLayer));
            Assert.That(layers.localPosition, Is.EqualTo(Vector3.zero));

            var bar = ViewOf(rat).transform.Find("HealthBar");
            var frame = bar.Find("Frame").GetComponent<SpriteRenderer>();
            var fill = bar.Find("Fill").GetComponent<SpriteRenderer>();
            var feet = ViewOf(rat).transform.position;
            Assert.That(frame.bounds.size.x, Is.EqualTo(_rig.Config.HealthBarSize.x).Within(1e-4f));
            Assert.That(frame.bounds.size.y, Is.EqualTo(_rig.Config.HealthBarSize.y).Within(1e-4f));
            Assert.That(frame.bounds.min.y - feet.y, Is.EqualTo(look.MeasuredFrame.yMax + _rig.Config.HealthBarOffset).Within(1e-4f));
            Assert.That(frame.bounds.center.x, Is.EqualTo(feet.x).Within(1e-4f));
            Assert.That(frame.sortingLayerName, Is.EqualTo(_rig.Config.OverlayLayer));
            // The art's own colors, the fill a pixel (at 64 per unit) inside the frame on every side.
            const float pixel = 1f / 64f;
            Assert.That((frame.sprite, frame.color), Is.EqualTo((_rig.Config.HealthBarFrame, Color.white)));
            Assert.That((fill.sprite, fill.color), Is.EqualTo((_rig.Config.HealthBarFill, Color.white)));
            Assert.That(fill.sortingOrder, Is.GreaterThan(frame.sortingOrder));
            Assert.That(Vector2.Distance(fill.bounds.min - frame.bounds.min, new Vector2(pixel, pixel)), Is.LessThan(1e-4f));
            Assert.That(Vector2.Distance(frame.bounds.max - fill.bounds.max, new Vector2(pixel, pixel)), Is.LessThan(1e-4f));
        }

        /// <summary>The bar of a look that says its frame hangs over it, however its sprites are cut.</summary>
        [Test]
        public void HealthBar_OverTheLooksFrame()
        {
            var look = _rig.ShippedBodyOf(_sim, _hero);
            Assert.That(look.Frame.yMax, Is.Not.EqualTo(look.Idle.Frames[0].bounds.max.y).Within(0.01f), "precondition: it is not the sprite's top");
            Wound(_hero);

            DrawAtAlpha(1f);

            var bar = ViewOf(_hero).transform.Find("HealthBar/Frame").GetComponent<SpriteRenderer>();
            Assert.That(bar.bounds.min.y - ViewOf(_hero).transform.position.y, Is.EqualTo(look.Frame.yMax + _rig.Config.HealthBarOffset).Within(1e-4f));
        }

        [Test]
        public void FullHealth_NoBar_WoundedHasOne()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(HasBar(_hero), Is.False, "a character at full health");
            Assert.That(HasBar(rat), Is.False, "an enemy at full health");

            Wound(_hero);
            Wound(rat);
            DrawAtAlpha(1f);

            Assert.That(HasBar(_hero), Is.True);
            Assert.That(HasBar(rat), Is.True);
        }

        [Test]
        public void HealedToFull_BarGoes()
        {
            Wound(_hero);
            DrawAtAlpha(1f);
            Assert.That(HasBar(_hero), Is.True, "precondition: wounded");

            _sim.EntityManager.SetComponentData(_hero, new Health { Current = MaxHpOf(_hero) });
            DrawAtAlpha(1f);

            Assert.That(HasBar(_hero), Is.False);
        }

        [Test]
        public void KeyOnly_AltHeld_EveryBar_UntilReleased()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            Wound(_hero);
            _frame.Settings.HealthBars = HealthBarDisplay.KeyOnly;
            using var alt = new AltKey(_frame);

            alt.Hold();
            DrawAtAlpha(1f);
            Assert.That((HasBar(_hero), HasBar(rat)), Is.EqualTo((true, true)));

            alt.Release();
            DrawAtAlpha(1f);
            Assert.That((HasBar(_hero), HasBar(rat)), Is.EqualTo((false, false)));
        }

        [Test]
        public void Wounded_AltHeld_OnlyWoundedHaveBars()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            Wound(_hero);
            using var alt = new AltKey(_frame);

            alt.Hold();
            Assert.That(_frame.Details.IsShown, Is.True, "precondition: the details are shown");
            DrawAtAlpha(1f);
            Assert.That((HasBar(_hero), HasBar(rat)), Is.EqualTo((true, false)));
        }

        [Test]
        public void Always_FullHealthHasBar_SettingFollowedAtOnce()
        {
            _frame.Settings.HealthBars = HealthBarDisplay.Always;
            DrawAtAlpha(1f);
            Assert.That(HasBar(_hero), Is.True);

            _frame.Settings.HealthBars = HealthBarDisplay.Wounded;
            DrawAtAlpha(1f);
            Assert.That(HasBar(_hero), Is.False);
        }

        /// <summary>The helmet switch in a frame without a new tick: only the characters are styled again, once, and nothing they play starts over.</summary>
        [Test]
        public void HelmetsSwitched_RedrawnNextFrame()
        {
            _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.EntityManager.SetComponentData(_hero, new Appearance { Body = BodyType.Male, Hair = new ContentId("hair_short"), Skin = new ContentId("skin_light") });
            _sim.Equip(_hero, "iron_helmet", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet));
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(_frame.Units.TryGetView(_hero, out var view), Is.True);
            Assert.That(IsLayerShown(view!, UnitLayer.Helmet), Is.True, "precondition: the helmet is drawn");
            Assert.That(IsLayerShown(view!, UnitLayer.Hair), Is.False, "precondition: it hides the hair");
            var (clip, clipStart) = (view!.Clip, view.ClipStart);
            int applied = _rig.Layers.AppliedCount;

            _frame.Settings.ShowHelmets = false;
            DrawAtAlpha(1f);
            Assert.That(_frame.Clock.IsNewTick, Is.False, "precondition: the game stands still");
            Assert.That(IsLayerShown(view, UnitLayer.Helmet), Is.False);
            Assert.That(IsLayerShown(view, UnitLayer.Hair), Is.True);
            Assert.That(view.Renderers[(int)UnitLayer.Hair].sprite, Is.Not.Null, "drawn in the same frame");
            Assert.That((view.Clip, view.ClipStart), Is.EqualTo((clip, clipStart)), "its clip goes on");
            Assert.That(_rig.Layers.AppliedCount, Is.EqualTo(applied + 1), "the one character, not the enemies");

            DrawAtAlpha(1f);
            Assert.That(_rig.Layers.AppliedCount, Is.EqualTo(applied + 1), "a steady frame styles nothing");

            _frame.Settings.ShowHelmets = true;
            DrawAtAlpha(1f);
            Assert.That(IsLayerShown(view, UnitLayer.Helmet), Is.True);
            Assert.That(IsLayerShown(view, UnitLayer.Hair), Is.False);
        }

        [Test]
        public void KeyOnly_WoundedHasNoBar()
        {
            _frame.Settings.HealthBars = HealthBarDisplay.KeyOnly;
            Wound(_hero);

            DrawAtAlpha(1f);

            Assert.That(HasBar(_hero), Is.False);
        }

        /// <summary>
        /// A wounded rat's view, back in the pool, taken by a unit at full health: after lying as a corpse (one tick, the
        /// death is seen) and straight from the rat (two ticks, no frame saw it, its bar still shown).
        /// </summary>
        [TestCase(1)]
        [TestCase(2)]
        public void PooledView_NoBarLeftOver(int deathTicks)
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            Wound(rat);
            DrawAtAlpha(1f);
            Assert.That(HasBar(rat), Is.True, "precondition: wounded");
            var pooled = ViewFor(rat);
            _sim.RequestDamage(rat, 1000);
            _sim.Tick(deathTicks);
            DrawAtAlpha(1f);
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(deathTicks == 1 ? 1 : 0), "precondition");
            _now += 100f;
            DrawAtAlpha(1f);
            Assert.That(pooled.Root.activeSelf, Is.False, "precondition: back in the pool");

            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(other), Is.SameAs(pooled), "precondition: the newcomer took the pooled view");
            Assert.That(HasBar(other), Is.False);
            Assert.That(pooled.HealthFill.localScale.x, Is.EqualTo(1f), "its own health, for when Alt shows it");
        }

        /// <summary>At a sliver of health the fill starts at the frame's left edge and is as long as the health says, on a mirrored unit.</summary>
        [Test]
        public void LowHealth_FillFromLeftEdge_NotMirrored()
        {
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            StepHero(new float2(-0.25f, 0f), 2);
            Assert.That(ViewFor(_hero).Layers.localScale.x, Is.EqualTo(-1f), "precondition: mirrored");
            var stats = _sim.EntityManager.GetComponentData<FinalStats>(_hero);
            stats.Value.MaxHp = PointReads.Hundredths(100);
            _sim.EntityManager.SetComponentData(_hero, stats);
            _sim.EntityManager.SetHealth(_hero, 5);

            DrawAtAlpha(1f);

            var frame = ViewFor(_hero).HealthBar.Find("Frame").GetComponent<SpriteRenderer>().bounds;
            var fill = ViewFor(_hero).HealthFill.GetComponent<SpriteRenderer>().bounds;
            Assert.That(fill.min.x - frame.min.x, Is.EqualTo(1f / 64f).Within(1e-4f));
            Assert.That(fill.size.x, Is.EqualTo(0.05f * 27f / 64f).Within(1e-4f));
        }

        [Test]
        public void SteadyFrame_NoAllocation()
        {
            Wound(_hero);
            DrawAtAlpha(1f);
            DrawAtAlpha(1f);

            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now);
            Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// A frame in which nothing changed, within a tick or on a new one that has the hero's look read again, writes neither
        /// place, facing, bar nor tint: all are written on a change only. Each is set to a value no unit has behind the view's
        /// back, and a write would put the right one back (Transform.hasChanged doesn't tell: it misses a write of the same value).
        /// </summary>
        [Test]
        public void SteadyFrame_WritesNothing([Values(false, true)] bool isNewTick)
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.37f, 4.73f));
            Wound(_hero);
            DrawAtAlpha(1f);
            DrawAtAlpha(1f);
            var place = new Vector3(-50f, -60f, 0f);
            var scale = new Vector3(7f, 7f, 7f);
            foreach (var unit in new[] { _hero, rat })
            {
                var view = ViewFor(unit);
                view.Root.transform.localPosition = place;
                view.Layers.localScale = scale;
                view.HealthBar.localPosition = place;
                view.HealthFill.localScale = scale;
                view.Shadow.transform.localScale = scale;
                view.Body.color = Color.magenta;
            }

            if (isNewTick)
            {
                _sim.Tick();
                // Taken to write, so the chunk counts as changed.
                _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero);
            }

            DrawAtAlpha(1f);

            foreach (var unit in new[] { _hero, rat })
            {
                var view = ViewFor(unit);
                Assert.That(view.Root.transform.localPosition, Is.EqualTo(place), "the place");
                Assert.That(view.Layers.localScale, Is.EqualTo(scale), "the facing");
                Assert.That(view.HealthBar.localPosition, Is.EqualTo(place), "the bar's place");
                Assert.That(view.HealthFill.localScale, Is.EqualTo(scale), "the bar's fill");
                Assert.That(view.Shadow.transform.localScale, Is.EqualTo(scale), "the shadow's width");
                Assert.That(view.Body.color, Is.EqualTo(Color.magenta), "the tint");
            }
        }

        /// <summary>
        /// The shadow and the bar carry a property block, which takes them out of the SRP Batcher, so the renderer merges the
        /// shadows with each other and the bars with each other. Merging needs all of them alike: the same block, one material
        /// for every unit (not the layers', which sort among the plants). The block holds a value: with an empty one the merging is lost
        /// once a drawn renderer's object is switched off and on again. The layers stay in the batcher. The merged draws themselves show only in a rendered frame's count (MergedDrawTests).
        /// </summary>
        [Test]
        public void ShadowAndBar_DrawnMerged_LayersBatched()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            DrawAtAlpha(1f);
            var block = new MaterialPropertyBlock();
            var material = ViewFor(_hero).Shadow.sharedMaterial;
            Assert.That(material, Is.Not.Null);
            foreach (var unit in new[] { _hero, rat })
            {
                var view = ViewFor(unit);
                var bar = view.HealthBar.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(bar, Has.Length.EqualTo(2), "the frame and the fill");
                foreach (var renderer in new[] { view.Shadow, bar[0], bar[1] })
                {
                    Assert.That(renderer.HasPropertyBlock(), Is.True, renderer.name);
                    renderer.GetPropertyBlock(block);
                    Assert.That(block.isEmpty, Is.False, $"{renderer.name}: a value in the block");
                    Assert.That(renderer.sharedMaterial, Is.SameAs(material), renderer.name);
                }

                foreach (var layer in view.Renderers)
                {
                    Assert.That(layer.HasPropertyBlock(), Is.False, layer.name);
                }
            }
        }

        [Test]
        public void Unit_HasShadow_AtFeet_OnGroundLayer()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            // Walking left mirrors the layers.
            StepUnit(rat, new float2(-0.25f, 0f), 2);
            Assert.That(ViewFor(rat).Layers.localScale.x, Is.EqualTo(-1f), "precondition: mirrored");

            var view = ViewFor(rat);
            var shadow = view.Shadow;
            Assert.That(shadow.enabled, Is.True);
            Assert.That(shadow.sprite, Is.SameAs(_rig.Config.ShadowSprite));
            Assert.That(shadow.transform.parent, Is.SameAs(view.Root.transform), "outside the mirrored layers");
            Assert.That(shadow.transform.position, Is.EqualTo(view.Root.transform.position), "at the feet");
            Assert.That(shadow.transform.lossyScale.x, Is.GreaterThan(0f), "never mirrored");
            Assert.That(shadow.sortingLayerName, Is.EqualTo(_rig.Config.GroundLayer));
            Assert.That(shadow.sortingOrder, Is.EqualTo(_rig.Config.ShadowOrder));
        }

        [Test]
        public void Shadow_WidthFollowsLook()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            var ratKing = _sim.SpawnEnemy("rat_king", "field", new float2(10.5f, 4.5f));
            _sim.Tick();

            DrawAtAlpha(1f);

            AssertShadowFits(ViewFor(rat), ShippedEnemy("rat").Look);
            AssertShadowFits(ViewFor(ratKing), ShippedEnemy("rat_king").Look);
            Assert.That(ViewFor(ratKing).Shadow.bounds.size.x, Is.GreaterThan(ViewFor(rat).Shadow.bounds.size.x));
        }

        /// <summary>A rat king's view, its shadow gone while it lay as a corpse, taken from the pool by a character.</summary>
        [Test]
        public void PooledView_ShadowSizedForNewLook()
        {
            var ratKing = _sim.SpawnEnemy("rat_king", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var pooled = ViewFor(ratKing);
            _sim.RequestDamage(ratKing, 100000);
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: a corpse");
            var die = ShippedEnemy("rat_king").Look.Die;
            _now += die.Frames.Length / die.FramesPerSecond + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds;
            DrawAtAlpha(1f);
            Assert.That(pooled.Root.activeSelf, Is.False, "precondition: back in the pool");

            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(other), Is.SameAs(pooled), "precondition: the newcomer took the pooled view");
            Assert.That(pooled.Shadow.enabled, Is.True);
            AssertShadowFits(pooled, _rig.ShippedBodyOf(_sim, other));
        }

        [Test]
        public void Corpse_HasNoShadow()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var view = ViewFor(rat);

            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            DrawAtAlpha(0f);

            Assert.That(view.Clip, Is.EqualTo(UnitClip.Die), "precondition: the die clip starts");
            Assert.That(view.Shadow.enabled, Is.False, "gone when the die clip starts");
        }

        [Test]
        public void EnemyAndCharacter_UseTheirContentLooks()
        {
            var rat = _sim.TickUntilEnemyIn("field");

            DrawAtAlpha(1f);

            // A character is drawn with its appearance's body, tinted by its skin tone (New look Task 8b).
            var heroLook = _rig.ShippedBodyOf(_sim, _hero);
            var ratLook = ShippedEnemy("rat").Look;
            Assert.That(heroLook.Idle.Frames[0], Is.Not.SameAs(ratLook.Idle.Frames[0]), "precondition: the looks differ");
            Assert.That(heroLook.Idle.Frames, Has.Member(BodyOf(_hero).sprite));
            Assert.That(BodyOf(_hero).color, Is.EqualTo(_rig.SkinTintOf(_sim, _hero)));
            Assert.That(ratLook.Idle.Frames, Has.Member(BodyOf(rat).sprite));
            Assert.That(BodyOf(rat).color, Is.EqualTo(ratLook.Tint));
            Assert.That(ViewFor(_hero).Look, Is.SameAs(heroLook));
            Assert.That(ViewFor(rat).Look, Is.SameAs(ratLook));
        }

        [Test]
        public void WalkingUnit_PlaysWalk_StandingUnit_PlaysIdle()
        {
            _sim.Teleport(_hero, new float2(4.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Idle), "a new view stands");

            StepHero(new float2(0f, -0.25f), 3);

            var look = _rig.ShippedBodyOf(_sim, _hero);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Walk));
            Assert.That(look.Walk.Frames, Has.Member(BodyOf(_hero).sprite));

            StepHero(float2.zero, 2);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Idle));
            Assert.That(look.Idle.Frames, Has.Member(BodyOf(_hero).sprite));
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Right), "a standing unit keeps its last facing");
        }

        /// <summary>
        /// At a fifth of the speed, as in Bulwark, a tick's step is shorter on the screen than an ordinary unit's jostle, straight
        /// up and down shortest: it walks there all the same from its first step to its last, its legs as much slower.
        /// </summary>
        [Test]
        public void WalkingAtAFifthOfTheSpeed_NeverGlides([Values(0, 45, 90, 135, 180, 225, 270, 315)] int degrees)
        {
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            SetMoveSpeed(20);
            DrawAtAlpha(1f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Idle), "precondition: it stands");
            math.sincos(math.radians(degrees), out float y, out float x);
            var place = _sim.LocalPosition(_hero);
            _sim.OrderMove(_hero, place + new float2(x, y));

            int steps = 0;
            for (int tick = 0; tick < 30; tick++)
            {
                _sim.Tick();
                var next = _sim.LocalPosition(_hero);
                float step = math.distance(place, next);
                place = next;
                for (float alpha = 0f; alpha < 1f; alpha += 0.3f)
                {
                    DrawAtAlpha(alpha);
                    if (step > 0.04f)
                    {
                        Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).ClipSpeed), Is.EqualTo((UnitClip.Walk, 0.2f)), $"tick {tick}, a step of {step}");
                    }
                }

                steps += step > 0.04f ? 1 : 0;
            }

            Assert.That(steps, Is.GreaterThan(10), "precondition: it walked");
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Idle), "it stands again");
        }

        /// <summary>A faster unit's thresholds and legs are as the config and the clip say.</summary>
        [Test]
        public void WalkingAtTwiceTheSpeed_ClipAtItsOwnRate()
        {
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            SetMoveSpeed(200);
            _sim.OrderMove(_hero, new float2(10.5f, 6.5f));
            _sim.Tick(2);
            DrawAtAlpha(1f);
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).ClipSpeed), Is.EqualTo((UnitClip.Walk, 1f)));
        }

        [Test]
        public void Walk_PlaysItsFramesOverTime()
        {
            _sim.Teleport(_hero, new float2(4.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            StepHero(new float2(0f, -0.25f), 1);
            var view = ViewFor(_hero);
            var clip = _rig.ShippedBodyOf(_sim, _hero).Walk;
            float start = view.ClipStart;
            Assert.That(clip.Frames, Has.Length.GreaterThan(1), "precondition: a walk of several frames");

            var frames = new HashSet<Sprite>();
            for (int i = 0; i < clip.Frames.Length; i++)
            {
                _frame.Sync(start + (i + 0.5f) / clip.FramesPerSecond);
                frames.Add(BodyOf(_hero).sprite);
                Assert.That(BodyOf(_hero).sprite, Is.SameAs(clip.Frames[i]), $"frame {i}");
            }

            Assert.That(frames, Has.Count.EqualTo(clip.Frames.Length));
        }

        [Test]
        public void MovingLeft_Mirrored_SameFrames()
        {
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            var look = _rig.ShippedBodyOf(_sim, _hero);
            var layers = ViewOf(_hero).transform.Find("Sorted/Layers");

            // Local -x goes left and down the screen.
            StepHero(new float2(-0.25f, 0f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left));
            Assert.That(layers.localScale.x, Is.EqualTo(-1f));
            Assert.That(look.Walk.Frames, Has.Member(BodyOf(_hero).sprite));

            // Local +y goes left and up the screen: still the one drawn side, mirrored.
            StepHero(new float2(0f, 0.25f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left));
            Assert.That(layers.localScale.x, Is.EqualTo(-1f));
            Assert.That(look.Walk.Frames, Has.Member(BodyOf(_hero).sprite));

            // Local +x goes right and up the screen.
            StepHero(new float2(0.25f, 0f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Right));
            Assert.That(layers.localScale.x, Is.EqualTo(1f));
            Assert.That(look.Walk.Frames, Has.Member(BodyOf(_hero).sprite));
            Assert.That(ViewOf(_hero).transform.Find("HealthBar").lossyScale.x, Is.GreaterThan(0f), "the health bar is never mirrored");
        }

        /// <summary>
        /// Content without an appearance asset ignores the characters' appearances: their class look and tint, no hair
        /// or beard, nothing logged.
        /// </summary>
        [Test]
        public void NoAppearanceAsset_ClassLook()
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            try
            {
                // The shipped content without its appearance asset.
                foreach (var asset in _rig.Catalog.Assets)
                {
                    if (asset is not AppearanceAsset)
                    {
                        catalog.Assets.Add(asset);
                    }
                }

                var warrior = ShippedClass("warrior");
                using var views = CreateViews(new ContentAssetIndex(catalog));

                _now += 1f;
                _frame.Observe(_now);
                views.Sync(_now + TickSeconds);

                Assert.That(views.TryGetView(_hero, out var view), Is.True);
                Assert.That(_sim.EntityManager.HasComponent<Appearance>(_hero), Is.True, "precondition: the hero has an appearance");
                Assert.That(view!.Look, Is.SameAs(warrior.Look));
                Assert.That(view.Body.color, Is.EqualTo(warrior.Look.Tint), "no skin tone");
                Assert.That(view.Renderers[(int)UnitLayer.Hair].enabled, Is.False);
                Assert.That(view.Renderers[(int)UnitLayer.Beard].enabled, Is.False);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        /// <summary>
        /// Whoever is chilled is drawn bluish, its gear and a piece put on meanwhile too, and in its own colors again once the
        /// effect ran out.
        /// </summary>
        [Test]
        public void Chilled_Bluish_ThenPlain()
        {
            _sim.Equip(_hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            _sim.Tick();
            DrawAtAlpha(1f);
            var view = ViewFor(_hero);
            var sword = view.Renderers[(int)UnitLayer.MainHand];
            var cap = view.Renderers[(int)UnitLayer.Helmet];
            var plainBody = view.Body.color;
            var plainSword = sword.color;
            Assert.That(sword.enabled, Is.True, "precondition: the sword is drawn");
            var tint = _rig.Assets.HolderTint(new ContentId(ArcaneArcherContent.Chilled));
            Assert.That(tint.b, Is.GreaterThan(tint.r), "bluish");

            _sim.LandEffect(_hero, ArcaneArcherContent.Chilled);
            DrawAtAlpha(1f);

            Assert.That(view.Body.color, Is.EqualTo(plainBody * tint));
            Assert.That(sword.color, Is.EqualTo(plainSword * tint));

            _sim.Tick();
            _sim.Equip(_hero, "leather_cap", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet));
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(cap.enabled, Is.True, "precondition: the cap is drawn");
            Assert.That(cap.color, Is.EqualTo(view.LayerTints[(int)UnitLayer.Helmet] * tint), "put on meanwhile");

            _sim.Tick(ChilledTicks);
            DrawAtAlpha(1f);

            Assert.That(view.Body.color, Is.EqualTo(plainBody));
            Assert.That(sword.color, Is.EqualTo(plainSword));
            Assert.That(cap.color, Is.EqualTo(view.LayerTints[(int)UnitLayer.Helmet]));
        }

        /// <summary>Written only when it changes: a drawn frame or a new tick under the same effect writes no color.</summary>
        [Test]
        public void ChilledSteady_WritesNoColor()
        {
            _sim.LandEffect(_hero, ArcaneArcherContent.Chilled);
            DrawAtAlpha(1f);
            var body = ViewFor(_hero).Body;
            body.color = Color.magenta;

            DrawAtAlpha(0.5f);
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(body.color, Is.EqualTo(Color.magenta));
        }

        /// <summary>A new tick under the effect, once drawn, makes no garbage.</summary>
        [Test]
        public void ChilledNewTick_AllocatesNothing()
        {
            _sim.LandEffect(_hero, ArcaneArcherContent.Chilled);
            DrawAtAlpha(1f);
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(ViewFor(_hero).HolderTint, Is.Not.EqualTo(Color.white), "precondition: bluish");

            _sim.Tick();
            _now += 1f;
            _frame.Observe(_now);

            Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory());
        }

        /// <summary>A layer with nothing on it gets no color; the gear that comes to it later is drawn in the effect's.</summary>
        [Test]
        public void HiddenLayer_TintedWhenShown()
        {
            DrawAtAlpha(1f);
            var view = ViewFor(_hero);
            var cap = view.Renderers[(int)UnitLayer.Helmet];
            Assert.That(cap.enabled, Is.False, "precondition: a bare head");
            cap.color = Color.magenta;

            _sim.LandEffect(_hero, ArcaneArcherContent.Chilled);
            DrawAtAlpha(1f);
            Assert.That(view.HolderTint, Is.Not.EqualTo(Color.white), "precondition: bluish");
            Assert.That(cap.color, Is.EqualTo(Color.magenta), "nothing to color");

            _sim.Tick();
            _sim.Equip(_hero, "leather_cap", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet));
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(cap.enabled, Is.True, "precondition: the cap is drawn");
            Assert.That(cap.color, Is.EqualTo(view.LayerTints[(int)UnitLayer.Helmet] * view.HolderTint));
        }

        /// <summary>A unit first drawn in the tick its effect landed in has the landing, but on that tick's first frame alone.</summary>
        [Test]
        public void Landings_UnitFirstDrawn_OnlyOnANewTick([Values] bool isNewTick)
        {
            using var views = CreateViews(_rig.Assets);
            _sim.LandEffect(_hero, ArcaneArcherContent.Chilled);
            _frame.Observe(_now);
            if (!isNewTick)
            {
                _frame.Observe(_now);
            }

            Assert.That(_frame.Clock.IsNewTick, Is.EqualTo(isNewTick), "precondition");

            views.Sync(_now);

            Assert.That(views.TryGetView(_hero, out _), Is.True, "precondition: drawn");
            Assert.That(views.Landings, Has.Count.EqualTo(isNewTick ? 1 : 0));
        }

        [Test]
        public void Landings_TwoEffectsInOneTick_Both()
        {
            foreach (string effect in new[] { ArcaneArcherContent.Chilled, "poison" })
            {
                _sim.Queue(new ApplyEffectRequest { Target = _hero, EffectId = new ContentId(effect), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            }

            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(_frame.Units.Landings.Select(landing => landing.EffectId), Is.EquivalentTo(new[] { new ContentId(ArcaneArcherContent.Chilled), new ContentId("poison") }));
        }

        /// <summary>Of two effects that tint, the one that came first; when it is over, the other's.</summary>
        [Test]
        public void TwoTints_OldestShows()
        {
            var chilled = CreateTint(ArcaneArcherContent.Chilled, new Color(0.5f, 0.75f, 1f));
            var poison = CreateTint("poison", new Color(0.5f, 1f, 0.5f));
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets.AddRange(_rig.Catalog.Assets.FindAll(asset => asset is not EffectAsset));
            catalog.Assets.Add(chilled);
            catalog.Assets.Add(poison);
            try
            {
                using var views = CreateViews(new ContentAssetIndex(catalog));
                _sim.LandEffect(_hero, ArcaneArcherContent.Chilled);
                _sim.LandEffect(_hero, "poison");

                AssertTint(views, chilled.HolderTint, "the older");

                _sim.Tick(ChilledTicks);
                AssertTint(views, poison.HolderTint, "the one left");
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(chilled);
                Object.DestroyImmediate(poison);
            }
        }

        [Test]
        public void ChilledDies_CorpsePlain()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.LandEffect(rat, ArcaneArcherContent.Chilled);
            DrawAtAlpha(1f);
            var look = ShippedEnemy("rat").Look;
            var view = ViewFor(rat);
            Assert.That(view.Body.color, Is.Not.EqualTo(look.Tint), "precondition: bluish");

            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: a corpse");
            Assert.That(view.Body.color, Is.EqualTo(look.Tint));
        }

        /// <summary>A view that goes to its pool without a corpse, from a chilled rat to a sound one.</summary>
        [Test]
        public void PooledView_NoTintLeft()
        {
            _sim.Teleport(_hero, new float2(2.5f, 2.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.LandEffect(rat, ArcaneArcherContent.Chilled);
            DrawAtAlpha(1f);
            var pooled = ViewFor(rat);
            _sim.RequestDamage(rat, 1000);
            _sim.Tick(2);
            DrawAtAlpha(1f);
            Assert.That(pooled.Body.color, Is.EqualTo(ShippedEnemy("rat").Look.Tint), "plain in the pool");

            var other = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(ViewFor(other), Is.SameAs(pooled), "precondition: the newcomer took the pooled view");
            Assert.That(pooled.Body.color, Is.EqualTo(ShippedEnemy("rat").Look.Tint));
        }

        /// <summary>The swing's skill says the motion: the same hero casts with one and strikes with another.</summary>
        [Test]
        public void Swing_MotionOfItsSkill()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 4, skill: "fireball");
            DrawAtAlpha(0f);
            Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Cast)));

            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, false);
            _sim.Tick();
            DrawAtAlpha(0f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready), "a cancelled cast ends as a strike does");

            StartSwing(_hero, rat, impactTicks: 4);
            DrawAtAlpha(0f);
            Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).Motion), Is.EqualTo((UnitClip.Swing, SwingMotion.Strike)));
        }

        [Test]
        public void NoLook_UsesFallbackLook()
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            try
            {
                using var views = CreateViews(new ContentAssetIndex(catalog));
                LogAssert.Expect(LogType.Warning, new Regex("class.*fallback look"));

                _now += 1f;
                _frame.Observe(_now);
                views.Sync(_now + TickSeconds);

                Assert.That(views.TryGetView(_hero, out var view), Is.True);
                Assert.That(view!.Look, Is.SameAs(_rig.Config.FallbackLook));
                Assert.That(_rig.Config.FallbackLook.Idle.Frames, Has.Member(view.Body.sprite));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void IncompleteLook_UsesFallbackClip()
        {
            var broken = ScriptableObject.CreateInstance<ClassAsset>();
            broken.name = "warrior";
            var idle = _rig.CreateClip(2);
            broken.Look.Idle = idle;
            // A missing frame.
            broken.Look.Walk = _rig.CreateClip(4);
            broken.Look.Walk.Frames[2] = null!;
            // The hit frame outside the strike's clip.
            broken.Look.Swings.Add(_rig.CreateSwing(SwingMotion.Strike, 4, 4));
            // No frames at all.
            broken.Look.Die = new SpriteClip();
            broken.Look.Tint = Color.cyan;
            broken.Look.ShadowWidth = 0.7f;
            broken.Look.Trail = SwingTrail.Blade;
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets.Add(broken);
            var warnings = new List<string>();
            void Collect(string message, string stackTrace, LogType type)
            {
                if (type == LogType.Warning)
                {
                    warnings.Add(message);
                }
            }

            Application.logMessageReceived += Collect;
            try
            {
                var looks = new UnitLooks(new ContentAssetIndex(catalog), _rig.Config);
                var look = looks.ForClass(new ContentId("warrior"));
                var again = looks.ForClass(new ContentId("warrior"));

                var fallback = _rig.Config.FallbackLook;
                Assert.That(again, Is.SameAs(look));
                Assert.That(look.Idle, Is.SameAs(idle));
                Assert.That(look.Walk, Is.SameAs(fallback.Walk));
                Assert.That(look.Swings, Is.EqualTo(new[] { fallback.SwingOf(SwingMotion.Strike) }));
                Assert.That(look.Die, Is.SameAs(fallback.Die));
                Assert.That(look.Tint, Is.EqualTo(Color.cyan));
                Assert.That(look.ShadowWidth, Is.EqualTo(0.7f), "its own shadow");
                Assert.That(look.Trail, Is.EqualTo(SwingTrail.Blade), "its own trail");
                Assert.That(warnings, Has.Count.EqualTo(1), "logged once per look");
                Assert.That(warnings[0], Does.Contain("warrior").And.Contain("Walk").And.Contain("Strike").And.Contain("Die").And.Not.Contain("Idle"));

                using var views = CreateViews(new ContentAssetIndex(catalog));
                _sim.Teleport(_hero, new float2(4.5f, 4.5f));
                _sim.Tick();
                _now += 1f;
                _frame.Observe(_now);
                views.Sync(_now + TickSeconds * 0.5f);
                Assert.That(views.TryGetView(_hero, out var view), Is.True);
                Assert.That(idle.Frames, Has.Member(view!.Body.sprite));
                Assert.That(view.Body.color, Is.EqualTo(Color.cyan));

                _sim.Teleport(_hero, new float2(4.5f, 4.25f));
                _sim.Tick();
                _now += 1f;
                _frame.Observe(_now);
                views.Sync(_now + TickSeconds * 0.5f);
                Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk));
                Assert.That(fallback.Walk.Frames, Has.Member(view.Body.sprite));
            }
            finally
            {
                Application.logMessageReceived -= Collect;
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(broken);
            }
        }

        [Test]
        public void PooledView_StartsIdle()
        {
            _sim.Teleport(_hero, new float2(2.5f, 2.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            // The rat walks left (mirrored) and is drawn at a later walk frame.
            StepUnit(rat, new float2(-0.25f, 0f), 2);
            _frame.Sync(ViewFor(rat).ClipStart + 1.5f / ShippedEnemy("rat").Look.Walk.FramesPerSecond);
            Assert.That(ViewFor(rat).Clip, Is.EqualTo(UnitClip.Walk), "precondition: the rat walks");
            Assert.That(ViewOf(rat).transform.Find("Sorted/Layers").localScale.x, Is.EqualTo(-1f), "precondition: mirrored");
            Assert.That(BodyOf(rat).sprite, Is.Not.SameAs(ShippedEnemy("rat").Look.Walk.Frames[0]), "precondition: not the first frame");
            float ratWalkStart = ViewFor(rat).ClipStart;
            // Died in a tick no frame saw: no corpse, the view goes straight back to the pool.
            _sim.RequestDamage(rat, 1000);
            _sim.Tick(2);
            DrawAtAlpha(1f);
            int viewCount = _rig.Scene.ViewRoot.childCount;

            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            DrawAtAlpha(1f);

            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(viewCount), "the newcomer took the rat's pooled view");
            var warrior = _rig.ShippedBodyOf(_sim, other);
            var view = ViewFor(other);
            Assert.That(view.Look, Is.SameAs(warrior));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
            Assert.That(view.Facing, Is.EqualTo(Facing.Right));
            // The idle clip restarted for the newcomer, at its own phase: not the rat's walk.
            Assert.That(view.ClipStart, Is.GreaterThan(ratWalkStart + 1f));
            Assert.That(view.ClipStart, Is.LessThanOrEqualTo(_now + TickSeconds));
            Assert.That(warrior.Idle.Frames, Has.Member(BodyOf(other).sprite));
            Assert.That(BodyOf(other).color, Is.EqualTo(_rig.SkinTintOf(_sim, other)));
            Assert.That(ViewOf(other).transform.Find("Sorted/Layers").localScale.x, Is.EqualTo(1f));
        }

        [Test]
        public void DeadUnitInAChunkOfLivingOnes_NotDrawn()
        {
            // Without death outcomes the dead rat stays in its chunk, next to the living rats, with Dead enabled.
            _sim.DisableSystem<EnemyDeathSystem>();
            var doomed = _sim.SpawnEnemy("rat", "field", new float2(1.5f, 6.5f));
            var first = _sim.SpawnEnemy("rat", "field", new float2(1.5f, 15.5f));
            var second = _sim.SpawnEnemy("rat", "field", new float2(3.5f, 15.5f));
            Assert.That(_sim.EntityManager.GetChunk(doomed), Is.EqualTo(_sim.EntityManager.GetChunk(first)).And.EqualTo(_sim.EntityManager.GetChunk(second)), "precondition: the rats share one chunk");
            DrawAtAlpha(1f);
            var doomedView = ViewOf(doomed);

            _sim.RequestDamage(doomed, 1000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.Exists(doomed) && _sim.EntityManager.IsComponentEnabled<Dead>(doomed), Is.True, "precondition: the rat is dead and still exists");
            DrawAtAlpha(1f);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "the dead rat lies as a corpse");
            Assert.That(_frame.Units.TryGetViewPosition(doomed, out _), Is.False);
            Assert.That(VisibleEntities(), Has.No.Member(doomed).And.Member(first).And.Member(second).And.Member(_hero));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count + 1));
        }

        [Test]
        public void Swing_StartsAttackClip_FacingTarget()
        {
            var rat = StandHeroBelowRat();
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Right), "precondition: a new view faces right");

            StartSwing(_hero, rat, impactTicks: 4);
            float start = _now + 1f;
            DrawAt(start);

            var view = ViewFor(_hero);
            var look = _rig.ShippedBodyOf(_sim, _hero);
            var strike = look.SwingOf(SwingMotion.Strike)!;
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing));
            // Local +y goes left and up the screen.
            Assert.That(view.Facing, Is.EqualTo(Facing.Left), "faces the target");
            Assert.That(ViewOf(_hero).transform.Find("Sorted/Layers").localScale.x, Is.EqualTo(-1f));
            Assert.That(view.ClipStart, Is.EqualTo(start).Within(1e-5f), "starts from its first frame");
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(strike.Clip.Frames[0]));

            // The hit frame shows when the impact's tick is first drawn, 4 ticks after the start's.
            int hitFrame = strike.HitFrames[0];
            Assert.That(hitFrame, Is.GreaterThan(0), "precondition: frames before the hit");
            _frame.Sync(start + 4 * TickSeconds - 0.01f);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(strike.Clip.Frames[hitFrame - 1]));
            // A hair after: at a hundred seconds in, float time can't land on the impact exactly.
            _frame.Sync(start + 4 * TickSeconds + 0.001f);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(strike.Clip.Frames[hitFrame]));

            // After the clip, back to standing, still facing the target.
            _frame.Sync(start + 10f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
            Assert.That(view.Facing, Is.EqualTo(Facing.Left));
            Assert.That(look.Idle.Frames, Has.Member(BodyOf(_hero).sprite));
        }

        /// <summary>The shipped character stands ready in all it wears; a beast, which has no stance, idle.</summary>
        [Test]
        public void AfterItsBlow_CharacterStandsReady_EnemyIdle()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 2);
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(rat, new Swing { SkillId = new ContentId("slash"), Target = _hero, StartTick = tick, ImpactTick = tick + 2 });
            _sim.EntityManager.SetComponentEnabled<Swing>(rat, true);
            float start = _now + 1f;
            DrawAt(start);
            Assert.That((ViewFor(_hero).Clip, ViewFor(rat).Clip), Is.EqualTo((UnitClip.Swing, UnitClip.Swing)), "precondition");

            float impact = start + 2f * TickSeconds;
            _frame.Sync(impact + 2f);

            var view = ViewFor(_hero);
            Assert.That((view.Clip, ViewFor(rat).Clip), Is.EqualTo((UnitClip.Ready, UnitClip.Idle)));
            Assert.That(view.Body.sprite, Is.SameAs(_rig.ShippedBodyOf(_sim, _hero).Ready.Frames[view.Frame]));
            int worn = 0;
            for (int layer = 0; layer < view.LayerClips.Length; layer++)
            {
                if (view.LayerClips[layer] is { } gear)
                {
                    Assert.That(view.Renderers[layer].sprite, Is.SameAs(gear.Ready.Frames[view.Frame]), $"{(UnitLayer)layer}");
                    worn++;
                }
            }

            Assert.That(worn, Is.GreaterThan(0), "precondition: it wears something");
            _frame.Sync(impact + _rig.Config.ReadySeconds + 0.01f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>A skill that lands in the tick it starts, as a potion, a scroll and a stance do, plays no clip: the stance ends when it would have.</summary>
        [Test]
        public void SwingWithoutAClip_LeavesTheStanceAlone()
        {
            var rat = StandHeroBelowRat();
            _sim.Teleport(rat, new float2(6.5f, 5.3f));
            StartSwing(_hero, rat, impactTicks: 2);
            float start = _now + 1f;
            DrawAt(start);
            _sim.Tick(2);
            float impact = start + 2f * TickSeconds;
            DrawAt(impact + 2f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready), "precondition");

            int ratHp = _sim.EntityManager.HealthOf(rat);
            _sim.OrderSkill(_hero, "slash", rat);
            _sim.Tick();
            Assert.That(_sim.EntityManager.HealthOf(rat), Is.LessThan(ratHp), "precondition: the slash landed");
            DrawAt(impact + 2.1f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready), "not ended");

            _sim.Tick();
            DrawAt(impact + _rig.Config.ReadySeconds + 0.01f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Idle), "nor begun anew");
        }

        [Test]
        public void SameSwing_NotRestarted()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 4);
            float start = _now + 1f;
            DrawAt(start);

            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.True, "precondition: still swinging");
            DrawAt(start + TickSeconds);

            var view = ViewFor(_hero);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing));
            Assert.That(view.ClipStart, Is.EqualTo(start).Within(1e-5f), "the swing's clip keeps its time");

            // A long frame ended the clip; a new tick with the same swing still on doesn't play it again.
            _frame.Sync(start + 10f);
            _sim.Tick();
            DrawAt(start + 10.1f);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>
        /// Every blow of a use shows its hit frame in the tick it lands (Plan 06 M6): the first holds it for HitHoldSeconds,
        /// then the clip winds up again to the second.
        /// </summary>
        [Test]
        public void SecondHit_PlaysAttackAgain()
        {
            var rat = StandHeroBelowRat();
            _sim.Teleport(rat, new float2(6.5f, 5.3f));
            StartSwing(_hero, rat, impactTicks: 2, hitsLeft: 1, skill: Twin);
            var strike = _rig.ShippedBodyOf(_sim, _hero).SwingOf(SwingMotion.Strike)!;
            var attack = strike.Clip.Frames;
            var hit = attack[strike.HitFrames[0]];
            float start = _now + 1f;
            DrawAt(start);
            _sim.Tick();
            DrawAt(start + TickSeconds);
            Assert.That(ViewFor(_hero).ClipStart, Is.EqualTo(start).Within(1e-5f), "precondition: the first hit's clip plays");

            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.True, "precondition: the second hit is to come");
            float landed = start + 2 * TickSeconds;
            DrawAt(landed);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing));
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(hit), "the first lands");
            DrawAt(landed + 0.9f * _rig.Config.HitHoldSeconds);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(hit), "held");

            _sim.Tick();
            DrawAt(landed + 1.2f * TickSeconds);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(attack[0]), "winds up again");
            _sim.Tick();
            DrawAt(landed + 2.2f * TickSeconds);
            Assert.That(BodyOf(_hero).sprite, Is.Not.SameAs(hit), "before the second");
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the second landed");
            DrawAt(landed + (HitInterval + 0.1f) * TickSeconds);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(hit), "the second lands");
        }

        /// <summary>The two blows of one use are the clip's two, each on its own frame in the tick it lands, at any attack speed.</summary>
        [TestCase(0, HitInterval)]
        [TestCase(50, 2)]
        [TestCase(400, 1)]
        public void DoubleStrike_EachBlowAtItsImpact(int attackSpeed, int interval)
        {
            var rat = StandHeroBelowRat();
            _sim.Teleport(rat, new float2(6.5f, 5.3f));
            _sim.AddModifier(_hero, StatType.AttackSpeed, attackSpeed);
            var (frames, first, second) = DoubleStrikeOfHero();
            StartSwing(_hero, rat, impactTicks: 2, hitsLeft: 1, skill: DoubleStrike);
            float start = _now + 1f;
            DrawAt(start);
            _sim.Tick();
            DrawAt(start + TickSeconds);

            _sim.Tick();
            float landed = start + 2f * TickSeconds + 0.001f;
            DrawAt(landed);
            var swing = _sim.EntityManager.GetComponentData<Swing>(_hero);
            Assert.That((swing.HitIndex, swing.ImpactTick - swing.StartTick), Is.EqualTo((1, (uint)interval)), "precondition: the second is to come");
            Assert.That(ViewFor(_hero).Motion, Is.EqualTo(SwingMotion.Double));
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(frames[first]), "the first lands");

            _frame.Sync(landed + (interval - 0.1f) * TickSeconds);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(frames[second - 1]), "just before the second");
            _sim.Tick(interval);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the second landed");
            DrawAt(landed + interval * TickSeconds + 0.001f);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(frames[second]), "the second lands");
        }

        /// <summary>Two ticks after the first blow, which no frame showed: a view just taken, and one that last saw the swing begin.</summary>
        [Test]
        public void DoubleStrike_FirstDrawnBetweenTheBlows_OnItsWayToTheSecond([Values] bool isNewView)
        {
            var rat = StandHeroBelowRat();
            _sim.Teleport(rat, new float2(6.5f, 5.3f));
            var (frames, first, second) = DoubleStrikeOfHero();
            using var fresh = CreateViews(_rig.Assets);
            var views = isNewView ? fresh : _frame.Units;
            StartSwing(_hero, rat, impactTicks: 2, hitsLeft: 1, skill: DoubleStrike);
            DrawAt(_now + 1f);

            _sim.Tick(4);
            _now += 4f * TickSeconds;
            _frame.Observe(_now);
            views.Sync(_now);

            Assert.That(views.TryGetView(_hero, out var view), Is.True);
            Assert.That(second - first, Is.EqualTo(HitInterval), "precondition: a frame for each tick between them");
            _frame.Observe(_now);
            views.Sync(_now + 0.05f);
            Assert.That(view!.Body.sprite, Is.SameAs(frames[first + 2]));
            views.Sync(_now + 0.101f);
            Assert.That(view.Body.sprite, Is.SameAs(frames[second]));
        }

        /// <summary>The first blow killed: the second is struck all the same, into the air, the way the first went.</summary>
        [Test]
        public void DoubleStrike_FirstKills_SecondIntoTheAir()
        {
            var rat = StandHeroBelowRat();
            _sim.Teleport(rat, new float2(6.5f, 5.3f));
            _sim.EntityManager.SetHealth(rat, 1);
            var (frames, _, second) = DoubleStrikeOfHero();
            StartSwing(_hero, rat, impactTicks: 2, hitsLeft: 1, skill: DoubleStrike);
            float start = _now + 1f;
            DrawAt(start);
            _sim.Tick(2);
            float landed = start + 2f * TickSeconds;
            DrawAt(landed);
            Assert.That(_sim.EntityManager.Exists(rat), Is.False, "precondition: it died of the first");

            _sim.Tick(HitInterval);
            DrawAt(landed + HitInterval * TickSeconds + 0.001f);

            Assert.That(BodyOf(_hero).sprite, Is.SameAs(frames[second]));
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left), "as for the first");
        }

        /// <summary>The first blow reached nobody, which ends the use: its frame, the clip's last one, and the second is never seen.</summary>
        [Test]
        public void DoubleStrike_FirstReachesNobody_NoSecondBlow()
        {
            var rat = StandHeroBelowRat();
            var (frames, first, second) = DoubleStrikeOfHero();
            StartSwing(_hero, rat, impactTicks: 2, hitsLeft: 1, skill: DoubleStrike);
            float start = _now + 1f;
            DrawAt(start);
            _sim.Tick(2);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the rat is out of reach");
            float landed = start + 2f * TickSeconds + 0.001f;
            DrawAt(landed);
            var seen = new List<Sprite>();
            for (float seconds = 0f; ViewFor(_hero).Clip == UnitClip.Swing; seconds += 0.01f)
            {
                Assert.That(seconds, Is.LessThan(3f), "the clip ends");
                if (seen.Count == 0 || seen[^1] != BodyOf(_hero).sprite)
                {
                    seen.Add(BodyOf(_hero).sprite);
                }

                _frame.Sync(landed + seconds);
            }

            Assert.That(seen, Is.EqualTo(new[] { frames[first], frames[^1] }));
        }

        /// <summary>
        /// Broken off in the tick of its first blow, whose second is already in the swing: the first was struck, so its frame is held.
        /// </summary>
        [Test]
        public void DoubleStrike_BrokenOffInTheFirstImpactTick_HoldsTheBlow([Values] bool isPush)
        {
            var (frames, first, _) = DoubleStrikeOfHero();
            float start = StartDoubleStrike();
            _sim.Tick();
            DrawAt(start + TickSeconds);

            BreakOff(isPush);
            var swing = _sim.EntityManager.GetComponentData<Swing>(_hero);
            Assert.That((swing.HitIndex, swing.StartTick), Is.EqualTo((1, _sim.CurrentTick)), "precondition: the first landed in this tick");
            DrawAt(start + 2f * TickSeconds + 0.001f);

            AssertHeld(frames[first]);
        }

        /// <summary>The blow to come is lost, the first or the second: its raised arm isn't what is held.</summary>
        [Test]
        public void DoubleStrike_BrokenOffBeforeABlow_StandsFrozen([Values] bool isPush, [Values] bool isFirstLanded)
        {
            float drawn = StartDoubleStrike();
            if (isFirstLanded)
            {
                drawn = DrawFirstBlow(drawn);
            }

            BreakOff(isPush);
            AssertBeforeImpact();
            DrawAt(drawn + TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready));
            AssertHeld(_rig.ShippedBodyOf(_sim, _hero).Ready.Frames[0]);
        }

        [Test]
        public void DoubleStrike_BrokenOffAfterTheLastBlow_HoldsIt([Values] bool isPush)
        {
            var (frames, _, second) = DoubleStrikeOfHero();
            float landed = DrawBothBlows();

            BreakOff(isPush);
            // Still within the hit frame.
            DrawAt(landed + 0.02f);

            AssertHeld(frames[second]);
        }

        /// <summary>A move order after the last blow: only the clip is left to end.</summary>
        [Test]
        public void DoubleStrike_OrderedAwayAfterTheLastBlow_WalksOff()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            float drawn = DrawBothBlows();
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing), "precondition: its clip still plays");

            _sim.OrderManualMove(_hero, _sim.LocalPosition(_hero) + new float2(5f, 0f));
            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(0.25f, 0f));
            DrawAt(drawn + TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Walk));
        }

        [Test]
        public void DoubleStrike_Stopped_ClipEnds([Values] bool isFirstLanded)
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            float drawn = StartDoubleStrike();
            if (isFirstLanded)
            {
                drawn = DrawFirstBlow(drawn);
            }

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing), "precondition: swinging");
            _sim.OrderManualStop(_hero);
            AssertBeforeImpact();
            DrawAt(drawn + TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready));
        }

        /// <summary>A move order before the first blow or between the two: both blows are drawn where the hero stands, then it walks.</summary>
        [Test]
        public void DoubleStrike_OrderedAway_BothBlowsThenWalks([Values] bool isFirstLanded)
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            _sim.EnableSystem<CharacterDecisionSystem>();
            var (frames, _, second) = DoubleStrikeOfHero();
            float drawn = StartDoubleStrike();
            if (isFirstLanded)
            {
                drawn = DrawFirstBlow(drawn);
            }

            var place = _sim.LocalPosition(_hero);
            _sim.OrderManualMove(_hero, place + new float2(-5f, 0f));
            DrawAt(drawn + TickSeconds);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing), "it goes on");

            int left = (isFirstLanded ? HitInterval : 2 + HitInterval) - 1;
            for (int i = 0; i < left; i++)
            {
                _sim.Tick();
                DrawAt(drawn + (i + 2) * TickSeconds + 0.001f);
            }

            Assert.That((IsOn<Swing>(), _sim.LocalPosition(_hero)), Is.EqualTo((false, place)), "precondition: both landed, and it stood");
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(frames[second]), "the second blow");

            _sim.Tick(2);
            DrawAt(drawn + (left + 3) * TickSeconds + 0.001f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Walk));
        }

        /// <summary>A dead member has no place of its own: the one who raises it turns to its body.</summary>
        [Test]
        public void Raiser_TurnsToBody()
        {
            var member = _sim.Hire("member", "warrior");
            var group = _sim.CreateGroup(member, _sim.Hire("third", "warrior"));
            _sim.SendGroup(group, "field");
            // Local +y goes left and up the screen.
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Teleport(member, new float2(6.5f, 7.5f));
            _sim.RequestDamage(member, 100000);
            _sim.Tick();
            DrawAt(_now + 1f);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(member), Is.True, "precondition");
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Right), "precondition: a new view faces right");

            StartSwing(_hero, member, impactTicks: 4);
            DrawAt(_now + 1f);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing));
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left));
        }

        /// <summary>A cone lands where it pointed at its start, so its later hits face that way, not the target that walked behind.</summary>
        [Test]
        public void ConeSwing_FacesItsDirection()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 4);
            var swing = _sim.EntityManager.GetComponentData<Swing>(_hero);
            // Local -y goes right and down the screen; the rat stands on the other side.
            swing.Direction = new float2(0f, -1f);
            _sim.EntityManager.SetComponentData(_hero, swing);

            DrawAt(_now + 1f);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing));
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Right));
        }

        [Test]
        public void CancelledSwing_StopsTheAttackClip()
        {
            var rat = StandHeroBelowRat();
            _sim.SetControlMode(_hero, ControlMode.Manual);
            StartSwing(_hero, rat, impactTicks: 4);
            float start = _now + 1f;
            DrawAt(start);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing), "precondition: swinging");

            // A manual move order cancels the swing before its impact (ManualCommandSystem), and the hero walks off.
            _sim.OrderManualMove(_hero, _sim.LocalPosition(_hero) + new float2(5f, 0f));
            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(0.25f, 0f));
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the order cancelled the swing");
            Assert.That(_sim.CurrentTick, Is.LessThan(_sim.EntityManager.GetComponentData<Swing>(_hero).ImpactTick), "precondition: before its impact");
            DrawAt(start + TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Walk));
        }

        /// <summary>
        /// The frame it showed stays, whatever the time and though it is pushed; after the stun a standing unit plays on from that
        /// frame, and one that walked goes by its moves again.
        /// </summary>
        [Test]
        public void Stunned_BodyFrozen_ThenPlaysOn([Values] bool isWalking)
        {
            _sim.Teleport(_hero, new float2(4.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            StepHero(isWalking ? new float2(0f, -0.25f) : float2.zero, 3);
            var clip = isWalking ? UnitClip.Walk : UnitClip.Idle;
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(clip), "precondition");

            _sim.LandEffect(_hero, StunContent.Stunned);
            DrawAt(_now + 1f);
            var held = BodyOf(_hero).sprite;
            var facing = ViewFor(_hero).Facing;
            AssertHeld(held);

            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(-0.25f, 0.25f));
            _sim.Tick();
            DrawAt(_now + 1f);
            AssertHeld(held);
            Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).Facing), Is.EqualTo((clip, facing)), "a push neither turns it nor makes it walk");

            _sim.Tick(StunContent.StunnedTicks);
            DrawAt(_now + 1f);
            var idle = _rig.ShippedBodyOf(_sim, _hero).Idle;
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Idle), "it stands");
            if (!isWalking)
            {
                Assert.That(BodyOf(_hero).sprite, Is.SameAs(held), "on from where it stopped");
            }

            Assert.That(FramesOver(idle), Is.EquivalentTo(idle.Frames.Distinct()), "it moves again");
        }

        /// <summary>The cancelled swing's clip doesn't stay raised: the unit stands in the fight stance's first frame.</summary>
        [Test]
        public void StunInAttackClip_StandsFrozen()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 4);
            DrawAt(_now + 1f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing), "precondition: swinging");

            _sim.LandEffect(_hero, StunContent.Stunned);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the stun cancelled the swing");
            DrawAt(_now + TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready));
            AssertHeld(_rig.ShippedBodyOf(_sim, _hero).Ready.Frames[0]);
        }

        /// <summary>A stun a tick before the blow, first drawn when the blow would long have landed: the raised arm isn't what is held.</summary>
        [Test]
        public void StunBeforeImpact_FirstDrawnAfterIt_StandsFrozen()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 4);
            DrawAt(_now + 1f);
            uint impactTick = _sim.EntityManager.GetComponentData<Swing>(_hero).ImpactTick;
            _sim.LandEffect(_hero, StunContent.Stunned);
            Assert.That(_sim.CurrentTick, Is.LessThan(impactTick), "precondition: before the blow");

            _sim.Tick(4);
            Assert.That(_sim.CurrentTick, Is.GreaterThan(impactTick), "precondition: no frame saw the ticks between");
            DrawAt(_now + 2f * TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready));
            AssertHeld(_rig.ShippedBodyOf(_sim, _hero).Ready.Frames[0]);
        }

        /// <summary>A blow that landed in the tick of the stun was struck: its frame is held, not the idle's.</summary>
        [Test]
        public void StunInTheImpactTick_HoldsTheBlow()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 2);
            float start = _now + 1f;
            DrawAt(start);
            _sim.Tick();
            uint impactTick = _sim.EntityManager.GetComponentData<Swing>(_hero).ImpactTick;
            _sim.LandEffect(_hero, StunContent.Stunned);
            Assert.That(_sim.CurrentTick, Is.EqualTo(impactTick), "precondition");

            DrawAt(start + 2f * TickSeconds + 0.001f);

            var strike = _rig.ShippedBodyOf(_sim, _hero).SwingOf(SwingMotion.Strike)!;
            AssertHeld(strike.Clip.Frames[strike.HitFrames[0]]);
        }

        /// <summary>A view released while its unit was stunned (a death in a tick no frame saw) neither stars nor stands still for the unit that takes it.</summary>
        [Test]
        public void PooledView_NoStarsNoFreezeLeft()
        {
            _sim.Teleport(_hero, new float2(2.5f, 2.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.LandEffect(rat, StunContent.Stunned);
            DrawAtAlpha(1f);
            var pooled = ViewFor(rat);
            Assert.That(pooled.Mark, Is.Not.Null, "precondition: stars");
            _sim.RequestDamage(rat, 1000);
            _sim.Tick(2);
            DrawAtAlpha(1f);

            var other = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(ViewFor(other), Is.SameAs(pooled), "precondition: the newcomer took the pooled view");
            Assert.That(pooled.Mark, Is.Null);
            Assert.That(pooled.MarkRenderer!.enabled, Is.False);
            var idle = ShippedEnemy("rat").Look.Idle;
            Assert.That(FramesOver(idle, other), Is.EquivalentTo(idle.Frames), "it moves");
        }

        /// <summary>From the tick it starts in, before its first step: it turns to its target, and its legs run.</summary>
        [Test]
        public void Charging_FacesTarget_FastWalk()
        {
            _sim.Teleport(_hero, new float2(4.5f, 4.5f));
            // Up the ground's y: to the left on the screen.
            var rat = _sim.SpawnEnemy("rat", "field", new float2(4.5f, 9.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That((ViewFor(_hero).Facing, ViewFor(_hero).Clip), Is.EqualTo((Facing.Right, UnitClip.Idle)), "precondition");

            StartCharge(rat);
            DrawAt(_now + TickSeconds);
            AssertRuns(Facing.Left);

            // Runs it past its target's side: it still faces it.
            _sim.Tick();
            _sim.Teleport(rat, _sim.LocalPosition(_hero) + new float2(3f, -1f));
            DrawAt(_now + TickSeconds);
            AssertRuns(Facing.Right);

            _sim.EntityManager.SetComponentEnabled<Charge>(_hero, false);
            _sim.Tick();
            DrawAt(_now + TickSeconds);
            Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).ClipSpeed), Is.EqualTo((UnitClip.Idle, 1f)), "it stands");

            void AssertRuns(Facing facing)
            {
                var view = ViewFor(_hero);
                Assert.That((view.Clip, view.ClipSpeed, view.Facing), Is.EqualTo((UnitClip.Walk, _rig.Config.ChargeClipSpeed, facing)));
            }
        }

        /// <summary>A charge that a stun broke off: the unit stands frozen, it neither runs nor turns.</summary>
        [Test]
        public void StunnedOnItsCharge_StandsFrozen()
        {
            _sim.Teleport(_hero, new float2(4.5f, 4.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(4.5f, 9.5f));
            StartCharge(rat);
            DrawAt(_now + 1f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Walk), "precondition: it runs");

            _sim.LandEffect(_hero, StunContent.Stunned);
            _sim.Teleport(rat, new float2(9.5f, 4.5f));
            DrawAt(_now + TickSeconds);

            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left));
            AssertHeld(BodyOf(_hero).sprite);
        }

        /// <summary>
        /// Knocked back to the other side, by one step and by several, its last step included: the facing and the frame stay; then
        /// it plays on.
        /// </summary>
        [Test]
        public void Pushed_KeepsFacing([Values(0.5f, 2f)] float distance)
        {
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var start = _sim.LocalPosition(_hero);
            _sim.Queue(new PushRequest { Target = _hero, Direction = math.normalize(new float2(-1f, 1f)), Distance = distance });
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Push>(_hero), Is.True, "precondition");
            DrawAt(_now + TickSeconds);
            var held = BodyOf(_hero).sprite;
            AssertHeld(held);

            for (int tick = 0; _sim.EntityManager.IsComponentEnabled<Push>(_hero); tick++)
            {
                Assert.That(tick, Is.LessThan(10), "precondition: the push ends");
                _sim.Tick();
                DrawAt(_now + TickSeconds);
                Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).Facing), Is.EqualTo((UnitClip.Idle, Facing.Right)), $"tick {tick}");
                AssertHeld(held);
            }

            Assert.That(math.distance(start, _sim.LocalPosition(_hero)), Is.EqualTo(distance).Within(0.05f), "precondition: it flew to the left");
            _sim.Tick();
            DrawAt(_now + TickSeconds);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Right));
            var idle = _rig.ShippedBodyOf(_sim, _hero).Idle;
            Assert.That(FramesOver(idle), Is.EquivalentTo(idle.Frames.Distinct()), "it moves again");
        }

        /// <summary>Whichever ends first, the other one still holds it, on the same frame.</summary>
        [Test]
        public void StunnedAndPushed_HeldUntilBothAreOver([Values] bool isPushLast)
        {
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            _sim.LandEffect(_hero, StunContent.Stunned);
            DrawAt(_now + TickSeconds);
            var held = BodyOf(_hero).sprite;
            if (isPushLast)
            {
                // The push's three steps outlast what is left of the stun.
                _sim.Tick(StunContent.StunnedTicks - 3);
            }

            _sim.Queue(new PushRequest { Target = _hero, Direction = new float2(0f, 1f), Distance = 2f });
            _sim.Tick();
            DrawAt(_now + TickSeconds);
            Assert.That((IsOn<Stunned>(), IsOn<Push>()), Is.EqualTo((true, true)), "precondition");
            AssertHeld(held);

            bool isHeld = true;
            for (int tick = 0; isHeld; tick++)
            {
                Assert.That(tick, Is.LessThan(2 * StunContent.StunnedTicks), "precondition: both end");
                bool wasPushed = IsOn<Push>();
                _sim.Tick();
                DrawAt(_now + TickSeconds);
                bool isByPush = wasPushed || IsOn<Push>();
                isHeld = isByPush || IsOn<Stunned>();
                if (isHeld)
                {
                    AssertHeld(held);
                }

                if (isByPush != IsOn<Stunned>())
                {
                    Assert.That(isByPush, Is.EqualTo(isPushLast), "precondition: which one is left");
                }
            }

            var idle = _rig.ShippedBodyOf(_sim, _hero).Idle;
            Assert.That(FramesOver(idle), Is.EquivalentTo(idle.Frames.Distinct()), "it moves again");
        }

        /// <summary>A frame that sees the push, then one several ticks later: what the unit began meanwhile isn't held back.</summary>
        [Test]
        public void PushOverBeforeTheFrame_ActsAtOnce([Values] bool isCharge)
        {
            var rat = StandHeroBelowRat();
            _sim.Queue(new PushRequest { Target = _hero, Direction = new float2(0f, -1f), Distance = 0.5f });
            _sim.Tick();
            DrawAt(_now + 1f);
            Assert.That(ViewFor(_hero).IsPushed, Is.True, "precondition");

            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Push>(_hero), Is.False, "precondition: it is over");
            if (isCharge)
            {
                StartCharge(rat);
            }
            else
            {
                StartSwing(_hero, rat, impactTicks: 4);
            }

            DrawAt(_now + 2f * TickSeconds);

            Assert.That((ViewFor(_hero).Clip, ViewFor(_hero).FrozenAt), Is.EqualTo((isCharge ? UnitClip.Walk : UnitClip.Swing, (float?)null)));
        }

        /// <summary>As a stun does: the lost swing's arm doesn't stay raised.</summary>
        [Test]
        public void PushInAttackClip_StandsFrozen()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 4);
            DrawAt(_now + 1f);
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing), "precondition: swinging");

            _sim.Queue(new PushRequest { Target = _hero, Direction = new float2(0f, -1f), Distance = 2f });
            _sim.Tick();
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the push broke the swing");
            DrawAt(_now + TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Ready));
            AssertHeld(_rig.ShippedBodyOf(_sim, _hero).Ready.Frames[0]);
        }

        /// <summary>A view released while its unit was pushed (a death in a tick no frame saw) doesn't stand still for the unit that takes it.</summary>
        [Test]
        public void PooledView_NothingLeft()
        {
            _sim.Teleport(_hero, new float2(2.5f, 2.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Queue(new PushRequest { Target = rat, Direction = new float2(1f, 0f), Distance = 2f });
            _sim.Tick();
            DrawAtAlpha(1f);
            var pooled = ViewFor(rat);
            Assert.That(pooled.IsPushed, Is.True, "precondition");
            _sim.RequestDamage(rat, 1000);
            _sim.Tick(2);
            DrawAtAlpha(1f);

            var other = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(ViewFor(other), Is.SameAs(pooled), "precondition: the newcomer took the pooled view");
            Assert.That(pooled.IsPushed, Is.False);
            var idle = ShippedEnemy("rat").Look.Idle;
            Assert.That(FramesOver(idle, other), Is.EquivalentTo(idle.Frames), "it moves");
        }

        [Test]
        public void SwingingUnit_KeepsTheAttackClipOnANewTick()
        {
            var rat = StandHeroBelowRat();
            StartSwing(_hero, rat, impactTicks: 4);
            float start = _now + 1f;
            DrawAt(start);

            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left), "precondition: facing the rat");

            // Pushed while swinging (local +x: right and up the screen): a new tick's move neither switches the clip to
            // walk nor turns the hero away from its target.
            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(0.25f, 0f));
            _sim.Tick();
            DrawAt(start + TickSeconds);

            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Swing));
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left), "keeps facing its target");
        }

        [Test]
        public void ImpactTicksZero_NoAttackClipNeeded()
        {
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 5.3f));
            _sim.Tick();
            DrawAtAlpha(1f);
            int ratHp = _sim.EntityManager.HealthOf(rat);

            // The test content's slash lands in the tick it starts: presentation never sees the swing on.
            _sim.OrderSkill(_hero, "slash", rat);
            _sim.Tick();
            Assert.That(_sim.EntityManager.HealthOf(rat), Is.LessThan(ratHp), "precondition: the slash landed");
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the swing is over");

            Assert.DoesNotThrow(() => DrawAtAlpha(0.5f));

            LogAssert.NoUnexpectedReceived();
            Assert.That(ViewFor(_hero).Clip, Is.EqualTo(UnitClip.Idle));
        }

        [Test]
        public void UnitDied_ViewBecomesCorpse_PlaysDieThenFadesThenReleased()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var ratObject = ViewOf(rat);
            var ratPosition = _sim.LocalPosition(rat);

            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            float diedAt = _now + 1f;
            DrawAt(diedAt);

            var look = ShippedEnemy("rat").Look;
            var body = ratObject.transform.Find("Sorted/Layers/Body").GetComponent<SpriteRenderer>();
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1));
            Assert.That(ratObject.activeSelf, Is.True, "the corpse stays drawn");
            Assert.That(_frame.Units.TryGetView(rat, out _), Is.False, "no longer a unit's view");
            Assert.That(VisibleEntities(), Has.No.Member(rat));
            Assert.That(ratObject.transform.Find("HealthBar").gameObject.activeSelf, Is.False, "a corpse has no health bar");
            Assert.That(Vector3.Distance(ratObject.transform.localPosition, _frame.Projection.ToView(ratPosition)), Is.LessThan(1e-3f), "where it fell");
            Assert.That(body.sprite, Is.SameAs(look.Die.Frames[0]));
            Assert.That(body.sortingLayerName, Is.EqualTo(_rig.Config.UnitLayer));

            float dieSeconds = look.Die.Frames.Length / look.Die.FramesPerSecond;
            _frame.Sync(diedAt + dieSeconds + _rig.Config.CorpseSeconds * 0.5f);
            Assert.That(body.sprite, Is.SameAs(look.Die.Frames[look.Die.Frames.Length - 1]), "holds the last frame");
            Assert.That(body.color.a, Is.EqualTo(look.Tint.a).Within(1e-4f), "not fading yet");

            _frame.Sync(diedAt + dieSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds * 0.5f);
            Assert.That(body.color.a, Is.EqualTo(look.Tint.a * 0.5f).Within(1e-3f), "half faded");
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1));

            _frame.Sync(diedAt + dieSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds + 0.01f);
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0));
            Assert.That(ratObject.activeSelf, Is.False, "back in the pool");

            // The next rat takes the pooled view: whole again.
            var next = _sim.SpawnEnemy("rat", "field", new float2(3.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(ViewOf(next), Is.SameAs(ratObject), "precondition: the corpse's view was reused");
            Assert.That(body.color, Is.EqualTo(look.Tint));
            Assert.That(ViewFor(next).Shadow.enabled, Is.True);
            Assert.That(ratObject.transform.Find("HealthBar").gameObject.activeSelf, Is.False, "the newcomer is at full health");
            Assert.That(ViewFor(next).Clip, Is.EqualTo(UnitClip.Idle));
        }

        /// <summary>Bandits are drawn in each of their looks; each keeps its own while it stands and as it falls.</summary>
        [Test]
        public void EnemyWithOtherLooks_KeepsItsLook_AliveAndAsCorpse()
        {
            var asset = ShippedEnemy(Bandit);
            var looks = asset.AllLooks.ToList();
            Assert.That(looks, Has.Count.EqualTo(3), "precondition");
            // The look goes by the entity's index, and the tests run before may have left gaps in the indexes: one bandit of each.
            var bandits = Enumerable.Range(0, 12).Select(i => _sim.SpawnEnemy(Bandit, "field", new float2(6.5f + (2f * (i % 4)), 4.5f + (2f * (i / 4)))))
                .GroupBy(bandit => bandit.Index % looks.Count).Select(sameLook => sameLook.First()).ToList();
            Assert.That(bandits, Has.Count.EqualTo(3), "precondition: one of each look");
            _sim.Tick();
            DrawAtAlpha(1f);

            var views = bandits.Select(ViewFor).ToList();
            var drawn = views.Select(view => view.Look!).ToList();
            Assert.That(drawn, Is.EquivalentTo(looks));

            _sim.Tick(3);
            DrawAtAlpha(1f);
            Assert.That(bandits.Select(bandit => ViewFor(bandit).Look), Is.EqualTo(drawn), "standing on");

            foreach (var bandit in bandits)
            {
                _sim.RequestDamage(bandit, 1000);
            }

            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(_frame.Units.Corpses, Is.EquivalentTo(views), "precondition: they fell");
            Assert.That(views.Select(view => view.Look), Is.EqualTo(drawn), "lying");
            Assert.That(views.Select(view => view.Body.sprite), Is.EqualTo(drawn.Select(look => look.Die.Frames[0])));
        }

        [Test]
        public void DiedInSkippedTick_ViewReleasedWithoutCorpse()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var ratObject = ViewOf(rat);

            // Two ticks in one frame: the death's event is gone by the time the frame looks.
            _sim.RequestDamage(rat, 1000);
            _sim.Tick(2);
            DrawAtAlpha(1f);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0));
            Assert.That(ratObject.activeSelf, Is.False, "back in the pool");
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
        }

        [Test]
        public void LocationSwitch_ReleasesCorpses()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: a corpse");

            _sim.Observe(otherGroup);
            _sim.Tick();
            DrawAtAlpha(1f);

            // The corpse's view went back to the pool (a cellar unit may have taken it): only unit views are drawn.
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
            Assert.That(VisibleEntities(), Is.EquivalentTo(UnitsIn("cellar")));
        }

        [Test]
        public void Corpse_NotPickable()
        {
            var pointer = new WorldPointer(_rig.Scene, _frame.Projection, _frame.Watched, _frame.Units);
            var middle = _rig.Scene.ViewRoot.TransformPoint(_frame.Projection.ToView(new float2(10f, 10f)));
            _rig.Scene.Camera.transform.position = new Vector3(middle.x, middle.y, -10f);
            _rig.Scene.Camera.orthographicSize = 12f;
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            // The middle of the drawn body.
            var ratBody = _rig.ToScreen(FindVisible(rat).PickBounds.center);
            Assert.That(pointer.Pick(ratBody).Unit, Is.EqualTo(rat), "precondition: the living rat is picked");

            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: a corpse");

            var hit = pointer.Pick(ratBody);

            Assert.That(hit.Kind, Is.Not.EqualTo(PointerHitKind.Enemy));
            Assert.That(hit.Unit, Is.Not.EqualTo(rat));
        }

        [Test]
        public void CharacterWithABody_NoCorpse_UnitViewReleased()
        {
            var fallen = _sim.Hire("fallen", "warrior");
            var pair = _sim.CreateGroup(fallen, _sim.Hire("living", "warrior"));
            _sim.SendGroup(pair, "field");
            _sim.Observe(pair);
            _sim.Tick();
            DrawAtAlpha(1f);
            var fallenObject = ViewOf(fallen);

            _sim.RequestDamage(fallen, 100000);
            _sim.Tick();
            DrawAtAlpha(0f);

            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(fallen), Is.True, "precondition: it lies in the field, its group's other member alive");
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0), "its body is drawn instead");
            Assert.That(_frame.Units.TryGetView(fallen, out _), Is.False);
            Assert.That(fallenObject.activeSelf, Is.False, "the unit's view went back to the pool");
            Assert.That(_frame.Units.BodyCount, Is.EqualTo(1));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count + 1), "the body, drawn once");
        }

        /// <summary>A wiped group lies in its location (Yura, 2026-12-08): its last death is a body like any other, seen from another group watched there.</summary>
        [Test]
        public void WipedGroupInTheWatchedLocation_LastDeath_ABody()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            _sim.Tick();
            DrawAtAlpha(1f);

            _sim.RequestDamage(other, 100000);
            _sim.Tick();
            DrawAtAlpha(0f);

            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(other), Is.True, "precondition: the wiped group lies in the field");
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(0), "no corpse that fades");
            Assert.That(_frame.Units.BodyCount, Is.EqualTo(1), "its body is drawn");
        }

        // Outside play mode (as here, and as when Unity has just left it) Object.Destroy logs an error.
        [Test]
        public void Dispose_DestroysDrawnAndPooledViewsWithoutErrors()
        {
            DrawHeroAndPooledRat();

            _frame.Units.Dispose();

            LogAssert.NoUnexpectedReceived();
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(0));
        }

        [Test]
        public void Dispose_WithACorpseLying_DestroysItWithoutErrors()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            DrawAtAlpha(0f);
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: a corpse");

            _frame.Units.Dispose();

            LogAssert.NoUnexpectedReceived();
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(0), "no view left behind, the corpse's included");
        }

        [Test]
        public void Dispose_AfterTheSceneIsGone_LogsNothing()
        {
            DrawHeroAndPooledRat();
            // Leaving play mode destroys the scene, with every view under the view root, before the views are disposed.
            Object.DestroyImmediate(_rig.Scene.ViewRoot.gameObject);

            _frame.Units.Dispose();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ReusedEntityIndex_FreshViewNoSlide()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            DrawAtAlpha(1f);

            Assert.That(math.distance(_sim.LocalPosition(rat), new float2(3.5f, 15.5f)), Is.GreaterThan(0.1f), "the newcomer stands elsewhere");
            _sim.EntityManager.DestroyEntity(rat);
            var newcomer = CreateUnitAtIndex(rat.Index, "field", new float2(3.5f, 15.5f));
            Assert.That(newcomer.Index, Is.EqualTo(rat.Index));
            Assert.That(newcomer.Version, Is.Not.EqualTo(rat.Version));
            DrawAtAlpha(0f);

            Assert.That(_frame.Units.TryGetViewPosition(rat, out _), Is.False);
            AssertViewAt(newcomer, new float2(3.5f, 15.5f));
            Assert.That(VisibleEntities(), Has.Member(newcomer).And.No.Member(rat));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
        }

        [Test]
        public void SwitchWatchedGroup_ReleasesOldViewsAndRedrawsMap()
        {
            _sim.TickUntilEnemyIn("field");
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            _sim.TickUntilEnemyIn("cellar");
            DrawAtAlpha(1f);
            Assert.That(VisibleEntities(), Has.Member(_hero), "precondition: the hero is drawn");

            _sim.Observe(otherGroup);
            _sim.Tick();
            DrawAtAlpha(1f);

            var cellarUnits = UnitsIn("cellar");
            Assert.That(cellarUnits, Has.Member(other));
            Assert.That(VisibleEntities(), Is.EquivalentTo(cellarUnits));
            Assert.That(ActiveViewCount(), Is.EqualTo(cellarUnits.Count));
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out _), Is.False);
            foreach (var unit in cellarUnits)
            {
                AssertViewAt(unit, _sim.LocalPosition(unit));
            }

            // The cellar's map is drawn and nothing of the field's is left.
            Assert.That(_rig.Assets.TryGetLocation(new ContentId("cellar"), out var cellar), Is.True);
            Assert.That(_frame.Map.Instance != null, Is.True);
            var painted = cellar!.Map!.Ground;
            foreach (var cell in painted.cellBounds.allPositionsWithin)
            {
                Assert.That(_frame.Map.Instance!.Ground.GetTile(cell), Is.SameAs(painted.GetTile(cell)), $"the cellar's floor at {cell}");
            }

            Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(1));
        }

        [Test]
        public void SameUnitInAnotherLocationWithinOneFrame_FreshView()
        {
            // One tile from the cellar's entry: close enough to slide if the old view were kept.
            _sim.Teleport(_hero, new float2(2.5f, 1.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(math.distance(_sim.LocalPosition(_hero), new float2(2.5f, 1.5f)), Is.LessThan(0.01f), "precondition: the hero is at the cellar entry");

            // Recalled and sent to the cellar between two frames: presentation never sees the hub.
            _sim.Recall(_group);
            _sim.SendGroup(_group, "cellar");
            _sim.Tick();
            var cellarPosition = _sim.LocalPosition(_hero);
            Assert.That(math.distance(cellarPosition, new float2(2.5f, 1.5f)), Is.InRange(0.1f, _rig.Config.SnapDistance), "a slide if the view were kept");
            DrawAtAlpha(0f);

            Assert.That(_sim.EntityManager.GetSharedComponent<LocationId>(_hero).Index, Is.EqualTo(LocationIndex("cellar")));
            AssertViewAt(_hero, cellarPosition);
            Assert.That(VisibleEntities(), Is.EquivalentTo(UnitsIn("cellar")));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
        }

        [Test]
        public void WatchedGroupRecalled_ClearsViews_DrawsTheVillage()
        {
            _sim.TickUntilEnemyIn("field");
            DrawAtAlpha(1f);
            Assert.That(ActiveViewCount(), Is.GreaterThan(0), "precondition: views are active");
            var field = _frame.Map.Instance;

            _sim.Recall(_group);
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(ActiveViewCount(), Is.EqualTo(0));
            Assert.That(_frame.Units.Visible, Is.Empty);
            Assert.That(field == null, Is.True, "the field's map is destroyed");
            Assert.That(_frame.Watched.IsHub, Is.True);
            Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(1), "the hub view draws the village");
        }

        /// <summary>The watched group wiped out stays watched (Yura, 2026-12-08): the hero's unit view is gone, its body lies, the field's units are still drawn.</summary>
        [Test]
        public void WatchedGroupWipedOut_StaysWatched_BodyDrawn()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            DrawAtAlpha(1f);

            _sim.RequestDamage(_hero, 100000);
            for (int i = 0; i < 10 && _sim.EntityManager.HasComponent<LocalTransform>(_hero); i++)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.IsComponentEnabled<Fallen>(_hero), Is.True, "the hero died and lies in the field");
            Assert.DoesNotThrow(() => DrawAtAlpha(1f));

            Assert.That(_frame.Watched.IsLocation, Is.True, "still watched");
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out _), Is.False, "no unit view");
            Assert.That(VisibleEntities(), Has.Member(rat), "the field's units are still drawn");
            Assert.That(_frame.Units.BodyCount, Is.EqualTo(1));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count + 1), "the units and the body");
        }

        [Test]
        public void HubView_DrawsNoUnits()
        {
            _sim.TickUntilEnemyIn("field");
            DrawAtAlpha(1f);

            _sim.Observe(Entity.Null);
            DrawAtAlpha(1f);

            Assert.That(ActiveViewCount(), Is.EqualTo(0));
            Assert.That(_frame.Units.Visible, Is.Empty);
        }

        [Test]
        public void ViewSync_DoesNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withViews: true), Is.EqualTo(RunWatchedField(withViews: false)));
        }

        /// <summary>A warrior on autobattle in the watched field for 600 ticks; the state hash at the end.</summary>
        private ulong RunWatchedField(bool withViews)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var frame = new PresentationFrame(sim, rig);
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            for (int tick = 0; tick < 600; tick++)
            {
                sim.Tick();
                if (withViews)
                {
                    frame.Observe(tick * TickSeconds);
                    frame.Sync(tick * TickSeconds + TickSeconds * 0.5f);
                }
            }

            if (withViews)
            {
                Assert.That(frame.Units.Visible.Count, Is.GreaterThan(0), "the views drew something");
            }

            return new SimStateHasher().Hash(sim);
        }

        /// <summary>The hero standing at local (6.5, 4.5) and a rat two tiles up its local y, both drawn; the rat.</summary>
        private Entity StandHeroBelowRat()
        {
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            return rat;
        }

        /// <summary>
        /// A new tick in which <paramref name="unit"/> started a swing at <paramref name="target"/>, as SkillExecutionSystem
        /// starts one; not drawn yet.
        /// </summary>
        private void StartSwing(Entity unit, Entity target, uint impactTicks, int hitsLeft = 0, string skill = "slash")
        {
            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(unit, new Swing { SkillId = new ContentId(skill), Target = target, StartTick = tick, ImpactTick = tick + impactTicks, HitsLeft = hitsLeft });
            _sim.EntityManager.SetComponentEnabled<Swing>(unit, true);
        }

        /// <summary>The frames of the hero's double strike and those its two blows land on, with one weapon in hand.</summary>
        private (Sprite[] Frames, int First, int Second) DoubleStrikeOfHero()
        {
            var swing = _rig.ShippedBodyOf(_sim, _hero).SwingOf(SwingMotion.Double)!;
            return (swing.Clip.Frames, swing.HitFrames[0], swing.HitFrames[1]);
        }

        /// <summary>The hero starts a double strike at a rat in its reach, the first blow two ticks away; drawn at the time returned.</summary>
        private float StartDoubleStrike()
        {
            var rat = StandHeroBelowRat();
            _sim.Teleport(rat, new float2(6.5f, 5.3f));
            StartSwing(_hero, rat, impactTicks: 2, hitsLeft: 1, skill: DoubleStrike);
            DrawAt(_now + 1f);
            return _now;
        }

        /// <summary>The first blow of a double strike drawn at <paramref name="start"/> lands and is drawn, at the time returned.</summary>
        private float DrawFirstBlow(float start)
        {
            _sim.Tick(2);
            DrawAt(start + 2f * TickSeconds + 0.001f);
            Assert.That(BodyOf(_hero).sprite, Is.SameAs(DoubleStrikeOfHero().Frames[DoubleStrikeOfHero().First]), "precondition: the first lands");
            return _now;
        }

        /// <summary>A double strike from its start to its second blow, both drawn as they land; the second at the time returned.</summary>
        private float DrawBothBlows()
        {
            float landed = DrawFirstBlow(StartDoubleStrike());
            _sim.Tick(HitInterval);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.False, "precondition: the second landed");
            DrawAt(landed + HitInterval * TickSeconds + 0.001f);
            return _now;
        }

        /// <summary>A tick in which a push or a stun lands on the hero.</summary>
        private void BreakOff(bool isPush)
        {
            if (isPush)
            {
                _sim.Queue(new PushRequest { Target = _hero, Direction = new float2(0f, -1f), Distance = 2f });
                _sim.Tick();
            }
            else
            {
                _sim.LandEffect(_hero, StunContent.Stunned);
            }

            Assert.That((IsOn<Swing>(), IsOn<Push>(), IsOn<Stunned>()), Is.EqualTo((false, isPush, !isPush)), "precondition: what holds the hero");
        }

        private bool IsOn<T>()
            where T : unmanaged, IComponentData, IEnableableComponent
        {
            return _sim.EntityManager.IsComponentEnabled<T>(_hero);
        }

        /// <summary>The hero's last swing was gone before its blow.</summary>
        private void AssertBeforeImpact()
        {
            Assert.That(_sim.CurrentTick, Is.LessThan(_sim.EntityManager.GetComponentData<Swing>(_hero).ImpactTick), "precondition: before its impact");
        }

        /// <summary>A new tick in which the hero started a charge at the target, as SkillExecutionSystem starts one; not drawn yet.</summary>
        private void StartCharge(Entity target)
        {
            _sim.Tick();
            _sim.EntityManager.SetComponentData(_hero, new Charge { Target = target, SkillId = new ContentId(ChargeContent.Charge), Level = 1, EndTick = _sim.CurrentTick + 20 });
            _sim.EntityManager.SetComponentEnabled<Charge>(_hero, true);
        }

        /// <summary>A frame at <paramref name="time"/>: refresh, map, clock, then the unit views.</summary>
        private void DrawAt(float time)
        {
            _now = time;
            _frame.Observe(time);
            _frame.Sync(time);
        }

        /// <summary>A frame at a fixed alpha of the newest tick: refresh, map, clock, then the unit views.</summary>
        private void DrawAtAlpha(float alpha)
        {
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + alpha * TickSeconds);
        }

        /// <summary>The hero's body shows this sprite now and in the next seconds.</summary>
        private void AssertHeld(Sprite sprite)
        {
            for (int i = 0; i < 20; i++)
            {
                _frame.Sync(_now + i * 0.13f);
                Assert.That(BodyOf(_hero).sprite, Is.SameAs(sprite), $"frame {i}");
            }
        }

        /// <summary>What a body shows over one round of the clip from now on: the hero's by default.</summary>
        private HashSet<Sprite> FramesOver(SpriteClip clip, Entity? unit = null)
        {
            var shown = new HashSet<Sprite>();
            // Two looks a frame: one of them is off the frames' edges, where rounding may show either neighbor.
            for (int i = 0; i < 2 * clip.Frames.Length; i++)
            {
                _frame.Sync(_now + i / (2f * clip.FramesPerSecond));
                shown.Add(BodyOf(unit ?? _hero).sprite);
            }

            return shown;
        }

        private bool IsLayerShown(UnitView view, UnitLayer layer)
        {
            return view.Renderers[(int)layer].enabled;
        }

        private bool HasBar(Entity unit)
        {
            return ViewFor(unit).HealthBar.gameObject.activeSelf;
        }

        private int MaxHpOf(Entity unit)
        {
            return _sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp;
        }

        private void Wound(Entity unit)
        {
            _sim.EntityManager.SetComponentData(unit, new Health { Current = MaxHpOf(unit) - StatRules.Point });
        }

        private int LocationIndex(string locationKey)
        {
            return _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(locationKey)).Index;
        }

        /// <summary>Living units (not Dead) in a location.</summary>
        private List<Entity> UnitsIn(string locationKey)
        {
            int index = LocationIndex(locationKey);
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<Team>(), ComponentType.ReadOnly<LocationId>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            var units = new List<Entity>();
            foreach (var entity in entities)
            {
                bool isDead = _sim.EntityManager.IsComponentEnabled<Dead>(entity);
                if (!isDead && _sim.EntityManager.GetSharedComponent<LocationId>(entity).Index == index)
                {
                    units.Add(entity);
                }
            }

            return units;
        }

        /// <summary>
        /// An enemy-like unit (the components the views read) on a freed entity index. The allocator doesn't hand a freed
        /// index out to the very next entity, so bare entities are created until it does; they hold no components and
        /// are left alone.
        /// </summary>
        private Entity CreateUnitAtIndex(int index, string locationKey, float2 localPosition)
        {
            var entityManager = _sim.EntityManager;
            for (int i = 0; i < 100000; i++)
            {
                var entity = entityManager.CreateEntity();
                if (entity.Index != index)
                {
                    continue;
                }

                var location = entityManager.GetComponentData<Location>(_sim.GetLocation(locationKey));
                entityManager.AddComponentData(entity, LocalTransform.FromPosition(new float3(location.Origin + localPosition, 0f)));
                entityManager.AddComponentData(entity, new Team { Value = TeamKind.Enemies });
                entityManager.AddComponentData(entity, new BodyRadius { Value = 0.3f });
                entityManager.AddComponentData(entity, new Health { Current = PointReads.Hundredths(10) });
                entityManager.AddComponentData(entity, new FinalStats { Value = new StatBlock { MaxHp = PointReads.Hundredths(10) } });
                entityManager.AddSharedComponent(entity, new LocationId { Index = location.Index });
                return entity;
            }

            Assert.Inconclusive($"Entity index {index} was not handed out again.");
            return Entity.Null;
        }

        /// <summary>The hero's final speed, in percent of the ordinary one, from the next tick on.</summary>
        private void SetMoveSpeed(int percent)
        {
            _sim.Tick();
            _sim.AddModifier(_hero, StatType.MoveSpeed, percent - _sim.EntityManager.GetComponentData<FinalStats>(_hero).Value.MoveSpeed);
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<FinalStats>(_hero).Value.MoveSpeed, Is.EqualTo(percent), "precondition");
        }

        /// <summary>Moves the hero by a step per tick, drawing each tick halfway in.</summary>
        private void StepHero(float2 step, int ticks)
        {
            StepUnit(_hero, step, ticks);
        }

        /// <summary>Moves a unit by a step per tick (teleported: the AI is off), drawing each tick halfway in.</summary>
        private void StepUnit(Entity unit, float2 step, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _sim.Teleport(unit, _sim.LocalPosition(unit) + step);
                _sim.Tick();
                DrawAtAlpha(0.5f);
            }
        }

        private EffectAsset CreateTint(string key, Color tint)
        {
            var effect = ScriptableObject.CreateInstance<EffectAsset>();
            effect.name = key;
            effect.HolderTint = tint;
            return effect;
        }

        /// <summary>Draws the newest tick in a view set of its own and checks the hero's body there.</summary>
        private void AssertTint(UnitViews views, Color tint, string label)
        {
            _now += 1f;
            _frame.Observe(_now);
            views.Sync(_now + TickSeconds);
            Assert.That(views.TryGetView(_hero, out var view), Is.True);
            Assert.That(view!.Body.color, Is.EqualTo(view.BodyTint * tint), label);
        }

        /// <summary>A second view set on the rig's scene with its own content index; the caller disposes it.</summary>
        private UnitViews CreateViews(ContentAssetIndex assets)
        {
            var views = _rig.CreateUnitViews(_sim, _frame.Watched, _frame.Clock, _frame.Projection, out var bodies, new UnitLooks(assets, _rig.Config), new UnitLayers(assets, _rig.Config, _rig.Settings), assets: assets);
            _bodies.Add(bodies);
            return views;
        }

        private ClassAsset ShippedClass(string key)
        {
            Assert.That(_rig.Assets.TryGetClass(new ContentId(key), out var asset), Is.True, key);
            return asset!;
        }


        private EnemyAsset ShippedEnemy(string key)
        {
            Assert.That(_rig.Assets.TryGetEnemy(new ContentId(key), out var asset), Is.True, key);
            return asset!;
        }

        private UnitView ViewFor(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, $"{unit} has a view");
            return view!;
        }

        private SpriteRenderer BodyOf(Entity unit)
        {
            return ViewOf(unit).transform.Find("Sorted/Layers/Body").GetComponent<SpriteRenderer>();
        }

        /// <summary>The shadow is drawn as wide as its unit's look says, in its sprite's proportions.</summary>
        private void AssertShadowFits(UnitView view, BodyLook look)
        {
            var sprite = _rig.Config.ShadowSprite.bounds.size;
            var size = view.Shadow.bounds.size;
            Assert.That(look.ShadowWidth, Is.GreaterThan(0f), "precondition: the look has a shadow width");
            Assert.That(size.x, Is.EqualTo(look.ShadowWidth).Within(1e-4f));
            Assert.That(size.y / size.x, Is.EqualTo(sprite.y / sprite.x).Within(1e-4f), "not stretched");
        }

        /// <summary>The hero's view drawn and a dead rat's view back in the pool.</summary>
        private void DrawHeroAndPooledRat()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            DrawAtAlpha(1f);
            // Died in a tick no frame saw: no corpse, the view goes straight back to the pool.
            _sim.RequestDamage(rat, 1000);
            _sim.Tick(2);
            DrawAtAlpha(1f);
            Assert.That(VisibleEntities(), Has.Member(_hero), "precondition: the hero's view is drawn");
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.GreaterThan(ActiveViewCount()), "precondition: the rat's view is in the pool");
        }

        private List<Entity> VisibleEntities()
        {
            var entities = new List<Entity>();
            foreach (var unit in _frame.Units.Visible)
            {
                entities.Add(unit.Entity);
            }

            return entities;
        }

        private VisibleUnit FindVisible(Entity entity)
        {
            foreach (var unit in _frame.Units.Visible)
            {
                if (unit.Entity == entity)
                {
                    return unit;
                }
            }

            throw new AssertionException($"{entity} is not visible.");
        }

        private int ActiveViewCount()
        {
            int count = 0;
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                count += child.gameObject.activeSelf ? 1 : 0;
            }

            return count;
        }

        /// <summary>The active view object of a unit: the one standing where UnitViews says the unit's view is.</summary>
        private GameObject ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetViewPosition(unit, out var position), Is.True, $"{unit} has a view");
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.localPosition == position)
                {
                    return child.gameObject;
                }
            }

            throw new AssertionException($"No active view object of {unit}.");
        }

        private void AssertViewAt(Entity unit, float2 localPosition)
        {
            Assert.That(_frame.Units.TryGetViewPosition(unit, out var position), Is.True, $"{unit} has a view");
            var expected = _frame.Projection.ToView(localPosition);
            Assert.That(Vector3.Distance(position, expected), Is.LessThan(1e-3f), $"{unit}: view at {position}, expected {expected}");
        }

        /// <summary>Left Alt over the field, from the keyboard's state to the frame's details.</summary>
        private sealed class AltKey : System.IDisposable
        {
            private readonly EditModeInput _input = new EditModeInput();
            private readonly PresentationFrame _frame;

            public AltKey(PresentationFrame frame)
            {
                _frame = frame;
                _frame.Controls.Start();
            }

            public void Hold()
            {
                _input.Press(Key.LeftAlt);
                _frame.Details.Sync();
            }

            public void Release()
            {
                _input.Release();
                _frame.Details.Sync();
            }

            public void Dispose()
            {
                // The generated Dispose destroys its asset as in play mode.
                LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
                _frame.Controls.Dispose();
                _input.Dispose();
            }
        }
    }
}
