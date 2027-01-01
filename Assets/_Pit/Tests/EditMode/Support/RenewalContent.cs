using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Healing over time (Plan 07 M3): renewal heals an ally within 5 by 35% of its user's magic attack every 2 seconds for 12,
    /// at 120 and 140% strength on its levels 2 and 3; staff_heal heals at once by 150% of it; mending_staff is a passive that raises both by
    /// 20% with a one-handed staff. Staves to hold meanwhile, whose magic attack takes the place of the bare hands'.
    /// </summary>
    public sealed class RenewalContent
    {
        public const string Renewal = "renewal";
        public const string RenewalEffect = "renewal_fx";
        public const string StaffHeal = "staff_heal";
        public const string Mending = "mending_staff";
        /// <summary>One-handed, 20 magic attack.</summary>
        public const string LightStaff = "light_staff";
        /// <summary>One-handed, 40 magic attack.</summary>
        public const string HeavyStaff = "heavy_staff";
        /// <summary>Two-handed, 20 magic attack: Mending staff gives nothing with it.</summary>
        public const string LongStaff = "long_staff";
        public const int RenewalTicks = 120;
        public const int HitTicks = 20;
        public const int CastTicks = 4;
        public const int ManaCost = 5;

        /// <summary>Adds them to any content.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Effects.Add(new EffectDefinition { Key = RenewalEffect, DurationTicks = RenewalTicks, HitMagicAttackPercent = 35, HitIntervalTicks = HitTicks, HitsHeal = true });
            content.Skills.Add(new SkillDefinition
            {
                Key = Renewal,
                Target = SkillTarget.Ally,
                Kind = SkillKind.Magic,
                Range = 5f,
                ImpactTicks = CastTicks,
                CooldownTicks = 30,
                ManaCost = ManaCost,
                Effect = RenewalEffect,
                Raises = { Raise(120), Raise(140) },
            });
            content.Skills.Add(new SkillDefinition { Key = StaffHeal, Target = SkillTarget.Ally, Kind = SkillKind.Magic, Range = 5f, ImpactTicks = CastTicks, CooldownTicks = 30, HealMagicPercent = 150 });
            content.Skills.Add(new SkillDefinition { Key = Mending, IsPassive = true, Weapons = WeaponType.OneHandedStaff, PassiveModifiers = { new StatModifier { Stat = StatType.HealDealt, Flat = 20 } } });
            content.Items.Add(Staff(LightStaff, EquipmentType.OneHandedWeapon, WeaponType.OneHandedStaff, 20));
            content.Items.Add(Staff(HeavyStaff, EquipmentType.OneHandedWeapon, WeaponType.OneHandedStaff, 40));
            content.Items.Add(Staff(LongStaff, EquipmentType.TwoHandedWeapon, WeaponType.TwoHandedStaff, 20));
            return content;
        }

        private SkillLevelDefinition Raise(int powerPercent)
        {
            return new SkillLevelDefinition { Level = 1, CooldownTicks = 30, ManaCost = ManaCost, EffectPowerPercent = powerPercent };
        }

        private ItemDefinition Staff(string key, EquipmentType equipment, WeaponType weapon, int magicAttack)
        {
            return new ItemDefinition
            {
                Key = key,
                Kind = ItemKind.Equipment,
                MaxStack = 1,
                Equipment = equipment,
                Weapon = weapon,
                AttackSpeed = 100,
                Price = 300,
                Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Attack, Flat = 1 }, new StatModifier { Stat = StatType.MagicAttack, Flat = magicAttack } },
            };
        }
    }
}
