using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Settings;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class HitNumbersTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private HitNumbers _numbers = null!;
        private Entity _hero;
        private Entity _group;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _numbers = new HitNumbers(_sim.World, _frame.Watched, _frame.Clock, _frame.Units, _frame.Projection, _rig.Scene, _rig.Config, new DisplaySettings());
            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _numbers?.Dispose();
            _frame?.Units.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _numbers = null!;
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void NewTick_ShowsNumberPerHitOfWatchedLocation()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();

            Assert.That(_numbers.ActiveCount, Is.EqualTo(2));
            Assert.That(Texts(), Is.EquivalentTo(new[] { "3", "4" }));
        }

        [Test]
        public void HitInOtherLocation_NoNumber()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "cellar");
            _sim.RequestDamage(other, 5);
            _sim.Tick();
            Assert.That(CountHitEvents(), Is.EqualTo(1), "precondition: the hit happened");

            Draw();

            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(ActiveNumbers(), Is.Empty);
        }

        [Test]
        public void HitOnEnemy_EnemyHitColor()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.Tick();

            Draw();

            var number = NumberWithText("3");
            Assert.That(number.color, Is.EqualTo(_rig.Config.EnemyHitColor));
            Assert.That(number.font, Is.EqualTo(_rig.Config.NumberFont));
            Assert.That(number.renderer.sortingLayerName, Is.EqualTo(_rig.Config.OverlayLayer));
            Assert.That(number.transform.localScale.x, Is.EqualTo(_rig.Config.NumberSize * _rig.Scene.Grid.cellSize.x).Within(1e-5f));
        }

        [Test]
        public void CritOnEnemy_BiggerAndEnemyCritColor()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.RequestDamage(rat, 7, isCritical: true);
            _sim.Tick();

            Draw();

            var normal = NumberWithText("3");
            var crit = NumberWithText("7");
            Assert.That(crit.color, Is.EqualTo(_rig.Config.EnemyCritColor));
            Assert.That(crit.transform.localScale.x, Is.EqualTo(_rig.Config.CritNumberScale * normal.transform.localScale.x).Within(1e-5f));
            Assert.That(crit.transform.localScale.y, Is.EqualTo(_rig.Config.CritNumberScale * normal.transform.localScale.y).Within(1e-5f));
        }

        [Test]
        public void HitOnCharacter_CharacterHitColor()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(_hero, 9, isCritical: true);
            _sim.Tick();

            Draw();

            var normal = NumberWithText("4");
            var crit = NumberWithText("9");
            Assert.That(normal.color, Is.EqualTo(_rig.Config.CharacterHitColor));
            Assert.That(crit.color, Is.EqualTo(_rig.Config.CharacterHitColor), "a crit on a character stays red");
            Assert.That(crit.transform.localScale.x, Is.EqualTo(_rig.Config.CritNumberScale * normal.transform.localScale.x).Within(1e-5f));
        }

        [Test]
        public void Heal_HealColor()
        {
            _sim.EntityManager.SetComponentData(_hero, new Health { Current = 50 });
            _sim.RequestHeal(_hero, 10);
            _sim.Tick();

            Draw();

            var number = NumberWithText("+10");
            Assert.That(number.color, Is.EqualTo(_rig.Config.HealColor));
            Assert.That(number.transform.localScale.x, Is.EqualTo(_rig.Config.NumberSize * _rig.Scene.Grid.cellSize.x).Within(1e-5f));
        }

        [Test]
        public void SameTickTwice_NoDuplicate()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();
            Draw(0.01f);

            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));
            Assert.That(ActiveNumbers().Count, Is.EqualTo(1));
        }

        [Test]
        public void SeveralTicksInOneFrame_OnlyNewestTickNumbers()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.Tick();
            _sim.RequestDamage(rat, 7);
            _sim.Tick();

            Draw();

            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));
            Assert.That(Texts(), Is.EqualTo(new[] { "7" }));
        }

        [Test]
        public void Number_RisesFadesAndIsReleasedAfterNumberSeconds()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            var number = NumberWithText("4");
            var start = number.transform.localPosition;
            float seconds = _rig.Config.NumberSeconds;
            float rise = _rig.Config.NumberRise * _rig.Scene.Grid.cellSize.x;

            Draw(seconds * 0.5f);
            Assert.That(number.transform.localPosition.y - start.y, Is.EqualTo(rise * 0.5f).Within(1e-4f));
            Assert.That(number.transform.localPosition.x, Is.EqualTo(start.x).Within(1e-5f));
            Assert.That(number.color.a, Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));

            Draw(seconds);
            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(number.gameObject.activeSelf, Is.False, "back in the pool");
        }

        [Test]
        public void Fade_ScalesTheColorsAlpha()
        {
            _rig.Config.CharacterHitColor = new Color(1f, 0f, 0f, 0.8f);
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();
            var number = NumberWithText("4");
            Assert.That(number.color.a, Is.EqualTo(0.8f).Within(1e-3f), "starts at the color's alpha");

            Draw(_rig.Config.NumberSeconds * 0.5f);
            Assert.That(number.color.a, Is.EqualTo(0.4f).Within(1e-3f));
        }

        [Test]
        public void LocationSwitch_ReleasesNumbers()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1), "precondition: a number in the field");

            _sim.Observe(otherGroup);
            Draw(0.01f);

            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(ActiveNumbers(), Is.Empty);
        }

        [Test]
        public void HubView_NoNumbers()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1), "precondition: a number in the field");

            _sim.Observe(Entity.Null);
            _sim.RequestDamage(_hero, 5);
            _sim.Tick();
            Assert.That(CountHitEvents(), Is.EqualTo(1), "precondition: the hit happened");
            Draw(0.01f);

            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(ActiveNumbers(), Is.Empty);
        }

        [Test]
        public void Number_StartsAtTargetsDrawnPosition()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            var ratPosition = _sim.LocalPosition(rat);
            Draw();
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.Exists(rat) && !_sim.EntityManager.IsComponentEnabled<Dead>(rat), Is.False, "precondition: the rat died");

            Draw(0.05f);

            var above = new Vector3(0f, _rig.Config.NumberStartHeight * _rig.Scene.Grid.cellSize.x, 0f);
            Assert.That(above.y, Is.GreaterThan(0f), "precondition: numbers start above the feet");
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out var heroView), Is.True);
            Assert.That(Vector3.Distance(NumberWithText("4").transform.localPosition, heroView + above), Is.LessThan(1e-4f), "above the hero's drawn position");
            var ratView = _frame.Projection.ToView(ratPosition);
            Assert.That(Vector3.Distance(NumberWithText("1000").transform.localPosition, ratView + above), Is.LessThan(1e-3f), "no view: above the hit's position");
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        private void Draw(float seconds = 1f)
        {
            _now += seconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
            _numbers.Sync(_now);
        }

        private int CountHitEvents()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            return query.CalculateEntityCount();
        }

        /// <summary>The active number objects under the view root.</summary>
        private List<TextMeshPro> ActiveNumbers()
        {
            var numbers = new List<TextMeshPro>();
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent<TextMeshPro>(out var text))
                {
                    numbers.Add(text);
                }
            }

            return numbers;
        }

        private List<string> Texts()
        {
            var texts = new List<string>();
            foreach (var number in ActiveNumbers())
            {
                texts.Add(number.text);
            }

            return texts;
        }

        private TextMeshPro NumberWithText(string text)
        {
            foreach (var number in ActiveNumbers())
            {
                if (number.text == text)
                {
                    return number;
                }
            }

            throw new AssertionException($"No active number \"{text}\"; shown: {string.Join(", ", Texts())}.");
        }
    }
}
