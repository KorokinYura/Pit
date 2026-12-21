using System.Text;
using Pit.Sim.Content;

namespace Pit.UI.Common
{
    /// <summary>
    /// Weapon and armor types as the interface names them, lower case, apart by ", ": a family whose one- and two-handed
    /// types are both there is named once ("sword", "axe", "staff"), any other type by its full name ("one-handed sword",
    /// "spear", "magic bow", "wand"), in the enums' order. A weapon's family alone ("sword", "bow") is what an item's hover
    /// tooltip says at its name's right; one type's full name starts the card's kind line. <c>default(GearNames)</c> is enough to call it.
    /// </summary>
    public readonly struct GearNames
    {
        private const string Sword = "sword";
        private const string Axe = "axe";
        private const string Spear = "spear";
        private const string Shield = "shield";
        private const string Bow = "bow";
        private const string Staff = "staff";
        private const string Wand = "wand";

        public StringBuilder AppendWeapons(StringBuilder text, WeaponType weapons)
        {
            int start = text.Length;
            AppendPair(text, start, weapons, WeaponType.OneHandedSword, WeaponType.TwoHandedSword, Sword, "one-handed sword", "two-handed sword");
            AppendPair(text, start, weapons, WeaponType.OneHandedAxe, WeaponType.TwoHandedAxe, Axe, "one-handed axe", "two-handed axe");
            AppendType(text, start, weapons, WeaponType.Spear, Spear);
            AppendType(text, start, weapons, WeaponType.Shield, Shield);
            AppendType(text, start, weapons, WeaponType.PhysicalBow, "physical bow");
            AppendType(text, start, weapons, WeaponType.MagicBow, "magic bow");
            AppendPair(text, start, weapons, WeaponType.OneHandedStaff, WeaponType.TwoHandedStaff, Staff, "one-handed staff", "two-handed staff");
            AppendType(text, start, weapons, WeaponType.Wand, Wand);
            return text;
        }

        /// <summary>One weapon type's full name ("one-handed sword", "spear", "magic bow"); nothing for none.</summary>
        public StringBuilder AppendWeapon(StringBuilder text, WeaponType weapon)
        {
            return AppendWeapons(text, weapon);
        }

        /// <summary>The family of a weapon of one type ("sword" for either sword, "bow" for either bow); nothing for none.</summary>
        public StringBuilder AppendFamily(StringBuilder text, WeaponType weapon)
        {
            return weapon switch
            {
                WeaponType.OneHandedSword or WeaponType.TwoHandedSword => text.Append(Sword),
                WeaponType.OneHandedAxe or WeaponType.TwoHandedAxe => text.Append(Axe),
                WeaponType.Spear => text.Append(Spear),
                WeaponType.Shield => text.Append(Shield),
                WeaponType.PhysicalBow or WeaponType.MagicBow => text.Append(Bow),
                WeaponType.OneHandedStaff or WeaponType.TwoHandedStaff => text.Append(Staff),
                WeaponType.Wand => text.Append(Wand),
                _ => text,
            };
        }

        public StringBuilder AppendArmors(StringBuilder text, ArmorType armors)
        {
            int start = text.Length;
            AppendName(text, start, (armors & ArmorType.Robe) != 0, "robe");
            AppendName(text, start, (armors & ArmorType.Light) != 0, "light");
            AppendName(text, start, (armors & ArmorType.Heavy) != 0, "heavy");
            return text;
        }

        private void AppendPair(StringBuilder text, int start, WeaponType weapons, WeaponType oneHanded, WeaponType twoHanded, string family, string oneHandedName, string twoHandedName)
        {
            bool hasOne = (weapons & oneHanded) != 0;
            bool hasTwo = (weapons & twoHanded) != 0;
            AppendName(text, start, hasOne && hasTwo, family);
            AppendName(text, start, hasOne && !hasTwo, oneHandedName);
            AppendName(text, start, hasTwo && !hasOne, twoHandedName);
        }

        private void AppendType(StringBuilder text, int start, WeaponType weapons, WeaponType type, string name)
        {
            AppendName(text, start, (weapons & type) != 0, name);
        }

        private void AppendName(StringBuilder text, int start, bool isNamed, string name)
        {
            if (!isNamed)
            {
                return;
            }

            if (text.Length > start)
            {
                text.Append(", ");
            }

            text.Append(name);
        }
    }
}
