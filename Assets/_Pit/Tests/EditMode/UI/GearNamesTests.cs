using System;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.Tests.UI
{
    /// <summary>Every weapon and armor type has a name of its own, so a type added later without one fails here.</summary>
    public sealed class GearNamesTests
    {
        [Test]
        public void EveryWeaponType_HasItsOwnName()
        {
            var types = Enum.GetValues(typeof(WeaponType)).Cast<WeaponType>().Where(type => type != WeaponType.None).ToList();
            var names = types.Select(type => default(GearNames).AppendWeapons(new StringBuilder(), type).ToString()).ToList();

            Assert.That(names, Has.All.Not.Empty);
            Assert.That(names, Is.Unique);
            Assert.That(names, Has.None.Contains(","), "one name each");
        }

        [Test]
        public void EveryArmorType_HasItsOwnName()
        {
            var types = Enum.GetValues(typeof(ArmorType)).Cast<ArmorType>().Where(type => type != ArmorType.None).ToList();
            var names = types.Select(type => default(GearNames).AppendArmors(new StringBuilder(), type).ToString()).ToList();

            Assert.That(names, Has.All.Not.Empty);
            Assert.That(names, Is.Unique);
            Assert.That(names, Has.None.Contains(","), "one name each");
        }

        /// <summary>The item card's type at the right (Plan 06 M2 Task 6): every weapon type's family, the one- and two-handed alike.</summary>
        [Test]
        public void EveryWeaponType_HasAFamily()
        {
            var families = Enum.GetValues(typeof(WeaponType)).Cast<WeaponType>().Where(type => type != WeaponType.None)
                .Select(type => (type, default(GearNames).AppendFamily(new StringBuilder(), type).ToString())).ToList();

            Assert.That(families, Is.EquivalentTo(new[]
            {
                (WeaponType.OneHandedSword, "sword"), (WeaponType.TwoHandedSword, "sword"), (WeaponType.OneHandedAxe, "axe"),
                (WeaponType.TwoHandedAxe, "axe"), (WeaponType.Spear, "spear"), (WeaponType.Shield, "shield"),
                (WeaponType.PhysicalBow, "bow"), (WeaponType.MagicBow, "bow"), (WeaponType.OneHandedStaff, "staff"),
                (WeaponType.TwoHandedStaff, "staff"), (WeaponType.Wand, "wand"),
            }));
        }

        [Test]
        public void None_WritesNothing()
        {
            Assert.That(default(GearNames).AppendFamily(new StringBuilder(), WeaponType.None).ToString(), Is.Empty);
            Assert.That(default(GearNames).AppendWeapons(new StringBuilder(), WeaponType.None).ToString(), Is.Empty);
            Assert.That(default(GearNames).AppendArmors(new StringBuilder(), ArmorType.None).ToString(), Is.Empty);
        }
    }
}
