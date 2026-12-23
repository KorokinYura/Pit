using NUnit.Framework;
using Pit.Presentation.Settings;

namespace Pit.Tests.Presentation
{
    public sealed class GameSettingsTests
    {
        [Test]
        public void Defaults_AutosaveFromConstructor_OffAlwaysAChoice()
        {
            var settings = new GameSettings(2, new[] { 1, 2, 5 });

            Assert.That(settings.ShowDamageNumbers, Is.True);
            Assert.That(settings.ShowHealNumbers, Is.True);
            Assert.That(settings.ShowRegenNumbers, Is.False);
            Assert.That(settings.Paths, Is.EqualTo(PathDisplay.Selected));
            Assert.That(settings.HealthBars, Is.EqualTo(HealthBarDisplay.Wounded));
            Assert.That(settings.ShowHelmets, Is.True);
            Assert.That(settings.ShakeOnCrit, Is.False);
            Assert.That(settings.Wind, Is.EqualTo(WindChoice.Changing));
            Assert.That(settings.Window, Is.EqualTo(WindowMode.Fullscreen));
            Assert.That(settings.AutosaveMinutes, Is.EqualTo(2), "the default the constructor was given");
            Assert.That(settings.AutosaveChoices, Is.EqualTo(new[] { 1, 2, 5 }));
            Assert.That(settings.IsAutosaveChoice(0), Is.True, "Off is always a choice");
            Assert.That(settings.IsAutosaveChoice(5), Is.True);
            Assert.That(settings.IsAutosaveChoice(3), Is.False);
            Assert.That(settings.IsAutosaveChoice(-1), Is.False);
        }

        [Test]
        public void Constructor_DefaultNotAChoice_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => new GameSettings(3, new[] { 1, 2, 5 }));
            Assert.That(new GameSettings(0, new[] { 1 }).AutosaveMinutes, Is.EqualTo(0), "Off may be the default");
        }

        [Test]
        public void EnumValues_OnlyAppended()
        {
            // Saved as numbers in settings.json: a renumbered value would load as another choice.
            Assert.That((int)PathDisplay.Selected, Is.EqualTo(0));
            Assert.That((int)PathDisplay.All, Is.EqualTo(1));
            Assert.That((int)PathDisplay.Off, Is.EqualTo(2));
            Assert.That((int)HealthBarDisplay.Wounded, Is.EqualTo(0));
            Assert.That((int)HealthBarDisplay.Always, Is.EqualTo(1));
            Assert.That((int)HealthBarDisplay.KeyOnly, Is.EqualTo(2));
            Assert.That((int)WindChoice.Changing, Is.EqualTo(0));
            Assert.That((int)WindChoice.Calm, Is.EqualTo(1));
            Assert.That((int)WindChoice.Light, Is.EqualTo(2));
            Assert.That((int)WindChoice.Strong, Is.EqualTo(3));
            Assert.That((int)WindowMode.Fullscreen, Is.EqualTo(0));
            Assert.That((int)WindowMode.Windowed, Is.EqualTo(1));
        }

        [Test]
        public void AutosaveMinutes_NotAChoice_Ignored()
        {
            var settings = new GameSettings(2, new[] { 1, 2, 5 });

            settings.AutosaveMinutes = 3;
            Assert.That(settings.AutosaveMinutes, Is.EqualTo(2), "a value not offered is ignored");
            settings.AutosaveMinutes = -1;
            Assert.That(settings.AutosaveMinutes, Is.EqualTo(2));

            settings.AutosaveMinutes = 5;
            Assert.That(settings.AutosaveMinutes, Is.EqualTo(5));
            settings.AutosaveMinutes = 0;
            Assert.That(settings.AutosaveMinutes, Is.EqualTo(0), "Off");
        }
    }
}
