using System;
using NUnit.Framework;
using Pit.UI.Settings;

namespace Pit.Tests.UI.Settings
{
    /// <summary>Decision 63: Reset to defaults and its "already at defaults" read skip a line that is off (the window mode in the editor).</summary>
    public sealed class SettingsCategoryTests
    {
        [Test]
        public void DisabledLine_NotInIsDefault_NotReset()
        {
            int enabled = 0;
            int disabled = 1;
            int disabledWrites = 0;
            var on = new SettingsLine(SettingsLineKind.Switch, "On", "", Array.Empty<string>(), () => enabled, value => enabled = value, 0);
            var off = new SettingsLine(SettingsLineKind.Switch, "Off", "Only in the built game.", Array.Empty<string>(), () => disabled, value => { disabled = value; disabledWrites++; }, 0, isEnabled: false);
            var category = new SettingsCategory("Screen", new[] { new SettingsSection("Window", new[] { on, off }) });

            Assert.That(category.IsDefault, Is.True, "a line that is off doesn't count");

            enabled = 1;
            Assert.That(category.IsDefault, Is.False);
            category.Reset();

            Assert.That((enabled, disabled, disabledWrites), Is.EqualTo((0, 1, 0)), "only the line the player may change is reset");
            Assert.That(category.IsDefault, Is.True);
        }
    }
}
