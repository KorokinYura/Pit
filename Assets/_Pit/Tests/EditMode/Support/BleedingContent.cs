using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Bleeding (Plan 07 M1): 40% of physical attack every second for six seconds, applied for sure by shoot
    /// (<see cref="ShootContent"/>), at 110 and 120% strength on its levels 2 and 3; <see cref="BowContent"/>'s bows and a
    /// heavier one to shoot with.
    /// </summary>
    public sealed class BleedingContent
    {
        public const string Bleeding = "bleeding";
        public const int BleedingTicks = 60;
        /// <summary>15 attack, as a warrior's sword.</summary>
        public const string LightBow = BowContent.ShortBow;
        /// <summary>25 attack.</summary>
        public const string HeavyBow = "heavy_bow";

        /// <summary>Adds them to any content.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Effects.Add(new EffectDefinition { Key = Bleeding, IsDebuff = true, DurationTicks = BleedingTicks, HitAttackPercent = 40, HitIntervalTicks = 10 });
            new ShootContent().Add(content);
            var shoot = content.Skills.Find(skill => skill.Key == ShootContent.Shoot);
            shoot.Effect = Bleeding;
            shoot.Raises.Add(new SkillLevelDefinition { Level = 1, CooldownTicks = 10, DamagePercent = 100, EffectPowerPercent = 110 });
            shoot.Raises.Add(new SkillLevelDefinition { Level = 1, CooldownTicks = 10, DamagePercent = 100, EffectPowerPercent = 120 });
            new BowContent().Add(content);
            content.Items.Add(new ItemDefinition
            {
                Key = HeavyBow,
                Kind = ItemKind.Equipment,
                MaxStack = 1,
                Equipment = EquipmentType.TwoHandedWeapon,
                Weapon = WeaponType.PhysicalBow,
                Price = 300,
                BasicAttackSkill = BowContent.Shot,
                AttackSpeed = 100,
                Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Attack, Flat = 25 }, new StatModifier { Stat = StatType.MagicAttack, Flat = 1 } },
            });
            return content;
        }
    }
}
