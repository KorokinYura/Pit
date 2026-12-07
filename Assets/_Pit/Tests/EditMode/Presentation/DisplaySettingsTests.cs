using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Settings;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using TMPro;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class DisplaySettingsTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private DisplaySettings _settings = null!;
        private HitNumbers _numbers = null!;
        private Entity _hero;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _settings = new DisplaySettings();
            _numbers = new HitNumbers(_sim.World, _frame.Watched, _frame.Clock, _frame.Units, _frame.Projection, _rig.Scene, _rig.Config, _settings);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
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
        public void Defaults_BothOn()
        {
            var settings = new DisplaySettings();

            Assert.That(settings.ShowDamageNumbers, Is.True);
            Assert.That(settings.ShowHealNumbers, Is.True);
        }

        [Test]
        public void DamageNumbersOff_HitShowsNoNumber()
        {
            _settings.ShowDamageNumbers = false;
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();

            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(Texts(), Is.Empty);
        }

        [Test]
        public void HealNumbersOff_HealShowsNoNumber_DamageStillShown()
        {
            _settings.ShowHealNumbers = false;
            _sim.EntityManager.SetComponentData(_hero, new Health { Current = 50 });
            _sim.RequestHeal(_hero, 10);
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();

            Assert.That(Texts(), Is.EqualTo(new[] { "4" }));
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void SwitchingOff_ReleasesActiveNumbersOfThatKind()
        {
            _sim.EntityManager.SetComponentData(_hero, new Health { Current = 50 });
            _sim.RequestHeal(_hero, 10);
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(_hero, 7, isCritical: true);
            _sim.Tick();
            Draw();
            Assert.That(Texts(), Is.EquivalentTo(new[] { "4", "7", "+10" }), "precondition: both kinds shown, a crit too");

            _settings.ShowDamageNumbers = false;
            Draw(0.01f);
            Assert.That(Texts(), Is.EqualTo(new[] { "+10" }), "damage numbers (the crit too) released, heal stays");
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));

            _settings.ShowHealNumbers = false;
            Draw(0.01f);
            Assert.That(Texts(), Is.Empty);
            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void SwitchedBackOn_NextHitShown()
        {
            _settings.ShowDamageNumbers = false;
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();

            _settings.ShowDamageNumbers = true;
            _sim.RequestDamage(_hero, 5);
            _sim.Tick();
            Draw(0.01f);

            Assert.That(Texts(), Is.EqualTo(new[] { "5" }));
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        private void Draw(float seconds = 1f)
        {
            _now += seconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
            _numbers.Sync(_now);
        }

        /// <summary>The texts of the active number objects under the view root.</summary>
        private List<string> Texts()
        {
            var texts = new List<string>();
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent<TextMeshPro>(out var text))
                {
                    texts.Add(text.text);
                }
            }

            return texts;
        }
    }
}
