using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Settings;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    public sealed class DisplaySettingsTests
    {
        private HitNumbersStage _stage = null!;
        private SimTestWorld _sim = null!;
        private DisplaySettings _settings = null!;
        private HitNumbers _numbers = null!;
        private Entity _hero;

        [SetUp]
        public void CreateWorld()
        {
            _stage = new HitNumbersStage();
            _sim = _stage.Sim;
            _settings = _stage.Settings;
            _numbers = _stage.Numbers;
            _hero = _stage.Hero;
        }

        [TearDown]
        public void DisposeWorld()
        {
            _stage?.Dispose();
            _stage = null!;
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

        private void Draw(float seconds = 1f)
        {
            _stage.Draw(seconds);
        }

        private List<string> Texts()
        {
            return _stage.Texts();
        }
    }
}
