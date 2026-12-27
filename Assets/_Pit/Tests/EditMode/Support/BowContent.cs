using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Test content with bows (Plan 06 M5): bow_shot, an arrow of 250% physical that reaches 6 tiles, leaves 4 ticks into
    /// the swing, flies 1.2 tiles a tick (slower than the shipped arrows, so the crowds keep more in the air) and cools
    /// down 30 ticks; short_bow (physical, 15 attack) and rune_bow (magic, 16 attack and 8 magic attack), both two-handed
    /// with that shot and as fast as their holder.
    /// </summary>
    public sealed class BowContent
    {
        public const string Shot = "bow_shot";
        public const string ShortBow = "short_bow";
        public const string RuneBow = "rune_bow";

        public ContentDefinitions Create()
        {
            return Add(new TestContent().Create());
        }

        /// <summary>Adds the shot and the bows to any content.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition { Key = Shot, Target = SkillTarget.Enemy, Range = 6f, CooldownTicks = 30, ImpactTicks = 4, DamagePercent = 250, ProjectileSpeed = 12f });
            content.Items.Add(Bow(ShortBow, WeaponType.PhysicalBow, new StatModifier { Stat = StatType.Attack, Flat = 15 }, new StatModifier { Stat = StatType.MagicAttack, Flat = 1 }));
            content.Items.Add(Bow(RuneBow, WeaponType.MagicBow, new StatModifier { Stat = StatType.Attack, Flat = 16 }, new StatModifier { Stat = StatType.MagicAttack, Flat = 8 }));
            return content;
        }

        private ItemDefinition Bow(string key, WeaponType type, params StatModifier[] modifiers)
        {
            var bow = new ItemDefinition { Key = key, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.TwoHandedWeapon, Weapon = type, AttackSpeed = 100, Price = 300, BasicAttackSkill = Shot };
            bow.Modifiers.AddRange(modifiers);
            return bow;
        }
    }
}
