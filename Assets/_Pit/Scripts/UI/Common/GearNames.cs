using System.Text;
using Pit.Sim.Content;

namespace Pit.UI.Common
{
    /// <summary>
    /// Weapon and armor types as the interface names them, lower case, apart by ", ": a family whose one- and two-handed
    /// types are both there is named once ("sword", "axe", "staff"), any other type by its full name ("one-handed sword",
    /// "spear", "magic bow", "wand"), in the enums' order. <c>default(GearNames)</c> is enough to call it.
    /// </summary>
    public readonly struct GearNames
    {
        public StringBuilder AppendWeapons(StringBuilder text, WeaponType weapons)
        {
            int start = text.Length;
            AppendFamily(text, start, weapons, WeaponType.OneHandedSword, WeaponType.TwoHandedSword, "sword", "one-handed sword", "two-handed sword");
            AppendFamily(text, start, weapons, WeaponType.OneHandedAxe, WeaponType.TwoHandedAxe, "axe", "one-handed axe", "two-handed axe");
            AppendType(text, start, weapons, WeaponType.Spear, "spear");
            AppendType(text, start, weapons, WeaponType.Shield, "shield");
            AppendType(text, start, weapons, WeaponType.PhysicalBow, "physical bow");
            AppendType(text, start, weapons, WeaponType.MagicBow, "magic bow");
            AppendFamily(text, start, weapons, WeaponType.OneHandedStaff, WeaponType.TwoHandedStaff, "staff", "one-handed staff", "two-handed staff");
            AppendType(text, start, weapons, WeaponType.Wand, "wand");
            return text;
        }

        public StringBuilder AppendArmors(StringBuilder text, ArmorType armors)
        {
            int start = text.Length;
            AppendName(text, start, (armors & ArmorType.Robe) != 0, "robe");
            AppendName(text, start, (armors & ArmorType.Light) != 0, "light");
            AppendName(text, start, (armors & ArmorType.Heavy) != 0, "heavy");
            return text;
        }

        private void AppendFamily(StringBuilder text, int start, WeaponType weapons, WeaponType oneHanded, WeaponType twoHanded, string family, string oneHandedName, string twoHandedName)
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
