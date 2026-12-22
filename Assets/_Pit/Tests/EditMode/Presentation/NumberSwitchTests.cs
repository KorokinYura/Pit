using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Settings;
using Pit.Sim.Combat;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    /// <summary>The number switches of <see cref="GameSettings"/>, as the hit numbers read them.</summary>
    public sealed class NumberSwitchTests
    {
        private HitNumbersStage _stage = null!;
        private SimTestWorld _sim = null!;
        private GameSettings _settings = null!;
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

        [Test]
        public void Regeneration_SwitchOff_NoNumber()
        {
            Regenerate();

            Draw();

            Assert.That(Texts(), Is.Empty, "off at first");
            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
        }

        /// <summary>A heal's number, shown also with the heal numbers off.</summary>
        [Test]
        public void Regeneration_SwitchOn_Number([Values] bool showsHeals)
        {
            _settings.ShowRegenNumbers = true;
            _settings.ShowHealNumbers = showsHeals;
            Regenerate();

            Draw();

            Assert.That(Texts(), Is.EqualTo(new[] { "+1" }));
            Assert.That(_stage.ActiveNumbers()[0].color, Is.EqualTo(_stage.Rig.Config.HealColor));
        }

        /// <summary>Both in one tick: each follows its own switch.</summary>
        [Test]
        public void Heal_IgnoresRegenSwitch()
        {
            _sim.RequestHeal(_hero, 10);
            Regenerate();
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { "+10" }), "the regeneration's off");

            _settings.ShowRegenNumbers = true;
            _settings.ShowHealNumbers = false;
            Draw(0.01f);
            Assert.That(Texts(), Is.Empty, "the heal's released");
            _sim.RequestHeal(_hero, 10);
            Regenerate();
            Draw(0.01f);
            Assert.That(Texts(), Is.EqualTo(new[] { "+1" }));

            _settings.ShowHealNumbers = true;
            _settings.ShowRegenNumbers = false;
            Draw(0.01f);
            Assert.That(Texts(), Is.Empty, "the regeneration's released");
        }

        /// <summary>The hero, hurt, regains 1 health in the newest tick, the one the heals asked before it land in.</summary>
        private void Regenerate()
        {
            var regen = _sim.GetSingleton<RegenRules>();
            // Every tick, so nothing asked before is handled in an earlier one.
            regen.IntervalTicks = 1;
            _sim.SetSingleton(regen);
            _sim.EntityManager.SetComponentData(_hero, new Health { Current = 50 });
            var stats = _sim.EntityManager.GetComponentData<FinalStats>(_hero);
            // In hundredths of a point.
            stats.Value.HpRegen = 100;
            _sim.EntityManager.SetComponentData(_hero, stats);
            _sim.Tick();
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
