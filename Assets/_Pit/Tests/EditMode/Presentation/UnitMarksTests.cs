using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.Presentation
{
    /// <summary>The sign over the head of a unit that holds an effect with a Mark (Plan 06 M7 Task 2), with the shipped taunt's, and the stun's stars (M8).</summary>
    public sealed class UnitMarksTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;

        private readonly List<Object> _created = new List<Object>();
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private Entity _tank;
        private Entity _group;
        private Entity _rat;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(new StunContent().Add(new TauntContent().Add(new TestContent().Create())));
            _sim.DisableDecisions();
            _sim.DisableSystem<EnemySpawnSystem>();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _tank = _sim.Hire("tank", "warrior");
            _group = _sim.CreateGroup(_tank);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _rat = SpawnBeside(new float2(2f, 0f));
        }

        [TearDown]
        public void DisposeWorld()
        {
            // Only what SetUp got to build before a throw.
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Taunted_ShowsMark()
        {
            Draw();
            Assert.That(ShownMark(_rat), Is.Null, "precondition: not taunted yet");

            Taunt();
            Draw();

            Assert.That(ShownMark(_rat), Is.SameAs(TauntMark));
            Assert.That(ShownMark(_tank), Is.Null, "the taunter holds no effect");
            var view = ViewOf(_rat);
            var mark = view.MarkRenderer!;
            Assert.That(mark.transform.localPosition.x, Is.Zero, "over the feet");
            Assert.That(mark.bounds.min.y - view.Root.transform.position.y, Is.EqualTo(BodyTop(view) + Gap).Within(1e-4f), "over the head: a healthy unit has no bar");
            Assert.That((mark.sortingLayerName, mark.sortingOrder), Is.EqualTo((_rig.Config.OverlayLayer, _rig.Config.MarkOrder)));
            Assert.That(mark.transform.lossyScale, Is.EqualTo(Vector3.one), "at the art's own size");
        }

        /// <summary>The sign of a look that says its frame hangs over it, however its sprites are cut.</summary>
        [Test]
        public void MarkOverTheLooksFrame()
        {
            Apply(_tank, TauntContent.Taunted);
            Draw();

            var view = ViewOf(_tank);
            var look = view.Look!;
            Assert.That(look.Frame.yMax, Is.Not.EqualTo(look.Idle.Frames[0].bounds.max.y).Within(0.01f), "precondition: it is not the sprite's top");
            Assert.That(view.MarkRenderer!.bounds.min.y - view.Root.transform.position.y, Is.EqualTo(look.Frame.yMax + Gap).Within(1e-4f));
        }

        [Test]
        public void Ends_MarkGone()
        {
            Taunt();
            Draw();
            Assert.That(ShownMark(_rat), Is.Not.Null, "precondition");

            _sim.Tick(TauntContent.DurationTicks);
            Assert.That(_sim.EntityManager.GetBuffer<ActiveEffect>(_rat, true).Length, Is.Zero, "precondition: it ran out");
            Draw();

            Assert.That(ShownMark(_rat), Is.Null);
        }

        /// <summary>The bar comes with a wound and with the setting, and the sign makes room for it at once, within a tick too.</summary>
        [Test]
        public void WoundedUnit_MarkAboveBar()
        {
            Wound(_rat);
            Taunt();
            Draw();

            var view = ViewOf(_rat);
            Assert.That(view.IsHealthBarShown, Is.True, "precondition: wounded");
            AssertMarkAboveBar(view);

            _frame.Settings.HealthBars = HealthBarDisplay.KeyOnly;
            Draw();
            Assert.That(view.IsHealthBarShown, Is.False, "precondition: no bar");
            Assert.That(view.MarkRenderer!.bounds.min.y - view.Root.transform.position.y, Is.EqualTo(BodyTop(view) + Gap).Within(1e-4f), "down to the head");

            _frame.Settings.HealthBars = HealthBarDisplay.Always;
            Draw();
            AssertMarkAboveBar(view);
        }

        [Test]
        public void EffectWithoutMark_None()
        {
            Apply(_rat, "poison");
            Taunt();
            Draw();

            Assert.That(ShownMark(_rat), Is.SameAs(TauntMark), "one without a sign doesn't hide another's");

            var other = SpawnBeside(new float2(0f, 2f));
            Apply(other, "poison");
            Draw();

            Assert.That(ShownMark(other), Is.Null);
        }

        /// <summary>The body lies a while, but its sign goes with its life.</summary>
        [Test]
        public void UnitDies_MarkGone()
        {
            Taunt();
            Draw();
            var view = ViewOf(_rat);
            Assert.That(view.MarkRenderer!.enabled, Is.True, "precondition");

            _sim.RequestDamage(_rat, 1000);
            _sim.Tick();
            Draw();

            Assert.That((_frame.Units.CorpseCount, view.Root.activeSelf), Is.EqualTo((1, true)), "precondition: its view lies as a corpse");
            Assert.That(view.MarkRenderer.enabled, Is.False);
        }

        [Test]
        public void FallenCharacter_BodyHasNoMark()
        {
            Mark(_tank);
            Draw();
            Assert.That(ShownMark(_tank), Is.Not.Null, "precondition: a character shows one too");

            _sim.RequestDamage(_tank, 100000);
            _sim.Tick();
            Draw();

            Assert.That(_frame.Units.BodyCount, Is.EqualTo(1), "precondition: its body lies there");
            Assert.That(_frame.Bodies.TryGetView(_sim.Bodies()[0], out var body), Is.True, "precondition");
            Assert.That(body!.Mark, Is.Null);
        }

        /// <summary>A view released with its sign on (a death in a tick no frame saw) shows none for the unit that takes it.</summary>
        [Test]
        public void PooledView_NoMarkLeft()
        {
            Taunt();
            Draw();
            var pooled = ViewOf(_rat);
            Assert.That(ShownMark(_rat), Is.Not.Null, "precondition");
            _sim.RequestDamage(_rat, 1000);
            _sim.Tick(2);
            Draw();
            Assert.That((_frame.Units.CorpseCount, pooled.Root.activeSelf), Is.EqualTo((0, false)), "precondition: back in the pool");

            var other = SpawnBeside(new float2(0f, 2f));
            Draw();

            Assert.That(ViewOf(other), Is.SameAs(pooled), "precondition: the newcomer took the pooled view");
            Assert.That(ShownMark(other), Is.Null);
        }

        [Test]
        public void OtherLocation_NotShown()
        {
            Taunt();
            var elsewhere = _sim.Hire("elsewhere", "warrior");
            var group = _sim.CreateGroup(elsewhere);
            _sim.SendGroup(group, "cellar");
            _sim.Observe(group);

            Draw();

            Assert.That(IsMarked(_rat), Is.True, "precondition: still taunted");
            Assert.That(ShownMarks(), Is.Zero);

            _sim.Observe(_group);
            Draw();

            Assert.That(ShownMark(_rat), Is.SameAs(TauntMark), "seen again with its location");
            Assert.That(ShownMarks(), Is.EqualTo(1));
        }

        [Test]
        public void MirroredUnit_MarkNotMirrored()
        {
            Taunt();
            Draw();
            for (int i = 0; i < 2; i++)
            {
                _sim.Teleport(_rat, _sim.LocalPosition(_rat) + new float2(-0.25f, 0f));
                _sim.Tick();
                Draw();
            }

            var view = ViewOf(_rat);
            Assert.That(view.Layers.localScale.x, Is.EqualTo(-1f), "precondition: it turned to the left");
            Assert.That(view.MarkRenderer!.transform.lossyScale.x, Is.EqualTo(1f));
            Assert.That(view.MarkRenderer.flipX, Is.False);
        }

        /// <summary>Two effects with a sign each, in the order they came; when the older goes, the other's shows.</summary>
        [Test]
        public void SeveralMarks_OldestShown()
        {
            var first = CreateEffect("first");
            var second = CreateEffect("second");
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ScriptableObject[] { second, first });
            var factory = _rig.CreateUnitViewFactory(_frame.Projection);
            var marks = new UnitMarks(new ContentAssetIndex(catalog), factory);
            var view = factory.Create();
            factory.Apply(view, _rig.Config.FallbackLook, Color.white);
            var unit = _sim.EntityManager.CreateEntity(typeof(ActiveEffect));
            var effects = _sim.EntityManager.GetBuffer<ActiveEffect>(unit);
            effects.Add(new ActiveEffect { EffectId = new ContentId("first") });
            effects.Add(new ActiveEffect { EffectId = new ContentId("second") });

            marks.Show(view, effects);
            Assert.That(view.MarkRenderer!.sprite, Is.SameAs(first.Mark));

            effects.RemoveAt(0);
            marks.Show(view, effects);
            Assert.That(view.MarkRenderer.sprite, Is.SameAs(second.Mark));

            marks.Show(view, default);
            Assert.That(view.MarkRenderer.enabled, Is.False, "a unit that can hold no effect");
        }

        /// <summary>The whole clip, frame after frame and around again, over the head as a still sign; gone with the stun.</summary>
        [Test]
        public void Stunned_ShowsStars_Loop()
        {
            _sim.LandEffect(_rat, StunContent.Stunned);
            Draw();
            var frames = Stars.Frames;
            var view = ViewOf(_rat);
            // The middle of a frame.
            float start = (Mathf.Ceil(_now * Stars.FramesPerSecond) + 0.5f) / Stars.FramesPerSecond;
            _frame.Sync(start);
            int first = System.Array.IndexOf(frames, ShownMark(_rat));
            Assert.That(first, Is.GreaterThanOrEqualTo(0), "a star frame");
            Assert.That(view.MarkRenderer!.transform.localPosition.y, Is.EqualTo(BodyTop(view) + Gap).Within(1e-4f), "over the head");

            for (int i = 1; i <= frames.Length; i++)
            {
                _frame.Sync(start + i / Stars.FramesPerSecond);
                Assert.That(ShownMark(_rat), Is.SameAs(frames[(first + i) % frames.Length]), $"frame {i}");
            }

            Assert.That(ShownMark(_tank), Is.Null, "nobody else");
            _sim.Tick(StunContent.StunnedTicks);
            Draw();
            Assert.That(ShownMark(_rat), Is.Null, "the stun ran out");
        }

        /// <summary>Before an older sign too, which shows again once the stun ran out.</summary>
        [Test]
        public void StunAndTaunt_StarsShow([Values] bool isStunOlder)
        {
            if (isStunOlder)
            {
                _sim.LandEffect(_rat, StunContent.Stunned);
                Taunt();
            }
            else
            {
                Taunt();
                _sim.LandEffect(_rat, StunContent.Stunned);
            }

            Draw();
            Assert.That(Stars.Frames, Has.Member(ShownMark(_rat)));

            _sim.Tick(StunContent.StunnedTicks);
            Assert.That(IsMarked(_rat), Is.True, "precondition: still taunted");
            Draw();
            Assert.That(ShownMark(_rat), Is.SameAs(TauntMark));
        }

        [Test]
        public void Stars_Steady_NoAllocation()
        {
            _sim.LandEffect(_rat, StunContent.Stunned);
            Draw();
            _frame.Sync(_now);
            var before = ShownMark(_rat);
            float next = _now + 1.5f / Stars.FramesPerSecond;

            Assert.That(() => _frame.Sync(next), Is.Not.AllocatingGCMemory());

            Assert.That(ShownMark(_rat), Is.Not.SameAs(before), "precondition: another frame");
        }

        /// <summary>The signs are drawn merged as the bars are: a block with a value and the shadows' material.</summary>
        [Test]
        public void Mark_DrawnMerged_MadeOnlyWhenNeeded()
        {
            Taunt();
            Draw();

            Assert.That(ViewOf(_tank).MarkRenderer, Is.Null, "a unit that never had one has no object for it");
            var view = ViewOf(_rat);
            var mark = view.MarkRenderer!;
            var block = new MaterialPropertyBlock();
            Assert.That(mark.HasPropertyBlock(), Is.True);
            mark.GetPropertyBlock(block);
            Assert.That(block.isEmpty, Is.False, "a value in the block, else the merging is lost once the sign is hidden and shown again");
            Assert.That(mark.sharedMaterial, Is.SameAs(view.Shadow.sharedMaterial), "the shadows' and bars', not the layers'");
        }

        /// <summary>Neither a frame within a tick nor one on a new tick allocates or writes a sign that stays as it is.</summary>
        [Test]
        public void Steady_NoAllocation_NothingWritten()
        {
            Wound(_rat);
            Taunt();
            Draw();
            _sim.Tick();
            Draw();
            var view = ViewOf(_rat);
            var place = new Vector3(-50f, -60f, 0f);
            view.MarkRenderer!.transform.localPosition = place;

            _sim.Tick();
            _now += 1f;
            _frame.Observe(_now);
            Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory(), "a new tick");
            Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory(), "the same tick");

            Assert.That(view.MarkRenderer.transform.localPosition, Is.EqualTo(place));
            Assert.That(ShownMark(_rat), Is.SameAs(TauntMark));
        }

        private Sprite TauntMark => _rig.Assets.EffectMark(new ContentId(TauntContent.Taunted))!;

        private SpriteClip Stars => _rig.Assets.EffectMarkClip(new ContentId(StunContent.Stunned))!;

        private float Gap => _rig.Config.MarkOffset * _rig.Scene.Grid.cellSize.x;

        private void Taunt()
        {
            _sim.Tick();
            _sim.OrderSkill(_tank, TauntContent.Taunt, _rat);
            _sim.Tick();
            Assert.That(IsMarked(_rat), Is.True, "precondition: the taunt landed");
        }

        /// <summary>The taunt's effect put on a unit by hand, whoever it is.</summary>
        private void Mark(Entity unit)
        {
            _sim.EntityManager.GetBuffer<ActiveEffect>(unit).Add(new ActiveEffect
            {
                EffectId = new ContentId(TauntContent.Taunted),
                Source = _rat,
                RemainingTicks = TauntContent.DurationTicks,
                Level = 1,
                PowerPercent = 100,
            });
        }

        private void Apply(Entity unit, string effect)
        {
            _sim.EntityManager.GetBuffer<ActiveEffect>(unit).Add(new ActiveEffect { EffectId = new ContentId(effect), RemainingTicks = 50, Level = 1, PowerPercent = 100 });
        }

        private bool IsMarked(Entity unit)
        {
            foreach (var effect in _sim.EntityManager.GetBuffer<ActiveEffect>(unit, true))
            {
                if (effect.EffectId == new ContentId(TauntContent.Taunted))
                {
                    return true;
                }
            }

            return false;
        }

        private Entity SpawnBeside(float2 offset)
        {
            var enemy = _sim.SpawnEnemy("rat", "field", _sim.LocalPosition(_tank) + offset);
            _sim.Tick();
            return enemy;
        }

        private void Wound(Entity unit)
        {
            _sim.EntityManager.SetComponentData(unit, new Health { Current = _sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp - StatRules.Point });
        }

        /// <summary>A frame that draws the newest tick.</summary>
        private void Draw()
        {
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + TickSeconds);
        }

        private UnitView ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, "the unit is drawn");
            return view!;
        }

        /// <summary>The sprite drawn over the unit's head; null for none.</summary>
        private Sprite? ShownMark(Entity unit)
        {
            var renderer = ViewOf(unit).MarkRenderer;
            return renderer != null && renderer.enabled ? renderer.sprite : null;
        }

        /// <summary>How many taunt signs are on the screen, on whatever object.</summary>
        private int ShownMarks()
        {
            int count = 0;
            foreach (var renderer in _rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>())
            {
                count += renderer.enabled && renderer.sprite == TauntMark ? 1 : 0;
            }

            return count;
        }

        private float BodyTop(UnitView view)
        {
            return view.Look!.MeasuredFrame.yMax;
        }

        private void AssertMarkAboveBar(UnitView view)
        {
            var frame = view.HealthBar.Find("Frame").GetComponent<SpriteRenderer>();
            Assert.That(view.MarkRenderer!.bounds.min.y - frame.bounds.max.y, Is.EqualTo(Gap).Within(1e-4f), "above the bar");
        }

        private EffectAsset CreateEffect(string key)
        {
            var effect = Create<EffectAsset>(key);
            effect.Mark = _rig.CreateSprite(Color.red, new Vector2(0.5f, 0f));
            return effect;
        }

        private T Create<T>(string key) where T : ScriptableObject
        {
            var created = ScriptableObject.CreateInstance<T>();
            created.name = key;
            _created.Add(created);
            return created;
        }
    }
}
