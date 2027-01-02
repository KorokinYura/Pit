using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Settings;
using Pit.Sim.Combat;
using Pit.Sim.Content;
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

        /// <summary>The word is a hit's: switched off as one is shown, it goes too, and the next has none.</summary>
        [Test]
        public void DamageNumbersOff_NoBlockEither([Values] bool isCritical)
        {
            _sim.RequestDamage(_hero, 4, isCritical, isBlocked: true);
            _sim.Tick();
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { "Block 4" }), "precondition: shown");

            _settings.ShowDamageNumbers = false;
            Draw(0.01f);
            Assert.That(_numbers.ActiveCount, Is.Zero);

            _sim.RequestDamage(_hero, 4, isCritical, isBlocked: true);
            _sim.Tick();
            Draw();
            Assert.That(_numbers.ActiveCount, Is.Zero);
        }

        /// <summary>As the word of a block, though no number stands beside it.</summary>
        [Test]
        public void DamageNumbersOff_NoParryEither()
        {
            _sim.RequestDamage(_hero, 0, isParried: true);
            _sim.Tick();
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { "Parry" }), "precondition: shown");

            _settings.ShowDamageNumbers = false;
            Draw(0.01f);

            Assert.That(_numbers.ActiveCount, Is.Zero);
        }

        [Test]
        public void HealNumbersOff_HealShowsNoNumber_DamageStillShown()
        {
            _settings.ShowHealNumbers = false;
            _sim.EntityManager.SetHealth(_hero, 50);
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
            _sim.EntityManager.SetHealth(_hero, 50);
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

        /// <summary>An effect's healing over time is a heal: its number goes by the heals' switch, in their color.</summary>
        [Test]
        public void HealOverTime_ByTheHealSwitch([Values] bool showsHeals, [Values] bool showsRegen)
        {
            _settings.ShowHealNumbers = showsHeals;
            _settings.ShowRegenNumbers = showsRegen;
            _sim.EntityManager.SetHealth(_hero, 50);
            _sim.RequestHeal(_hero, 7, new ContentId("renewal_fx"));
            _sim.Tick();

            Draw();

            Assert.That(Texts(), Is.EqualTo(showsHeals ? new[] { "+7" } : new string[0]));
            Assert.That(_stage.ActiveNumbers().Select(number => number.color), Is.All.EqualTo(_stage.Rig.Config.HealColor));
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

        /// <summary>Regained mana follows the regeneration numbers' switch alone, whatever the heal numbers' says.</summary>
        [Test]
        public void ManaRegeneration_OnlyWithItsSwitch([Values] bool showsHeals)
        {
            _settings.ShowHealNumbers = showsHeals;
            RegenerateMana();
            Draw();
            Assert.That(Texts(), Is.Empty, "off at first");

            _settings.ShowRegenNumbers = true;
            RegenerateMana();
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { "+2" }));
            Assert.That(_stage.ActiveNumbers()[0].color, Is.EqualTo(_stage.Rig.Config.ManaColor));

            _settings.ShowRegenNumbers = false;
            Draw(0.01f);
            Assert.That(Texts(), Is.Empty, "released");
        }

        /// <summary>Restored mana follows the heal numbers' switch alone.</summary>
        [Test]
        public void ManaRestore_WithTheHealNumbersSwitch([Values] bool showsRegen)
        {
            _settings.ShowRegenNumbers = showsRegen;
            RestoreMana();
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { "+40" }));

            _settings.ShowHealNumbers = false;
            Draw(0.01f);
            Assert.That(Texts(), Is.Empty, "released");

            RestoreMana();
            Draw();
            Assert.That(Texts(), Is.Empty);
        }

        private void RestoreMana()
        {
            _sim.SetMana(_hero, 10);
            _sim.RequestMana(_hero, 40);
            _sim.Tick();
        }

        /// <summary>The hero regains 2 mana, and no health, in the newest tick.</summary>
        private void RegenerateMana()
        {
            var regen = _sim.GetSingleton<RegenRules>();
            regen.IntervalTicks = 1;
            _sim.SetSingleton(regen);
            _sim.SetMana(_hero, 10);
            var stats = _sim.EntityManager.GetComponentData<FinalStats>(_hero);
            stats.Value.ManaRegen = 200;
            _sim.EntityManager.SetComponentData(_hero, stats);
            _sim.Tick();
        }

        /// <summary>The hero, hurt, regains 1 health in the newest tick, the one the heals asked before it land in.</summary>
        private void Regenerate()
        {
            var regen = _sim.GetSingleton<RegenRules>();
            // Every tick, so nothing asked before is handled in an earlier one.
            regen.IntervalTicks = 1;
            _sim.SetSingleton(regen);
            _sim.EntityManager.SetHealth(_hero, 50);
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
