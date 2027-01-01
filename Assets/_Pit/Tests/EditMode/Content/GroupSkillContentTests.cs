using System;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Tests.Support;

namespace Pit.Tests.Content
{
    /// <summary>A Group skill reaches the members within its Range (combat.md), so a bake refuses one without a radius.</summary>
    public sealed class GroupSkillContentTests
    {
        [Test]
        public void Content_GroupSkillWithZeroRange_Refused()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Find(skill => skill.Key == "battle_cry").Range = 0f;

            Assert.That(() => new ContentBlobBuilder().Build(definitions),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("Skill 'battle_cry': a Group skill needs Range > 0, the radius it reaches."));
        }

        [Test]
        public void Content_ShippedContent_Bakes()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;

            using var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));

            int groupSkills = 0;
            for (int i = 0; i < blob.Value.Skills.Length; i++)
            {
                ref var skill = ref blob.Value.Skills[i];
                if (skill.Target == SkillTarget.Group)
                {
                    groupSkills++;
                    Assert.That(skill.AtLevel(1).Range, Is.GreaterThan(0f), $"skill {i} has a radius");
                }
            }

            Assert.That(groupSkills, Is.GreaterThan(0), "precondition: battle_cry is a Group skill");
        }

        /// <summary>
        /// The Cleric's blessings (Plan 07 M3; every number a placeholder): five minutes for the whole group, any weapon in hand,
        /// a level making them stronger. Neither has an exclusive group, so they add up with Battle cry and each other.
        /// </summary>
        [Test]
        public void Blessings_ShippedValues()
        {
            using var blob = new ContentBlobBuilder().Build(new ShippedContent().Create());

            AssertBlessing(ref blob.Value, HealerContent.WarBlessing, HealerContent.WarBlessingEffect, new[] { (6, 400), (9, 1000) },
                new[] { (StatType.Attack, 0, 10), (StatType.MagicAttack, 0, 10), (StatType.AttackSpeed, 0, 10), (StatType.CastSpeed, 0, 10) });
            AssertBlessing(ref blob.Value, HealerContent.GuardBlessing, HealerContent.GuardBlessingEffect, new[] { (7, 400), (10, 1000) },
                new[] { (StatType.Defense, 0, 15), (StatType.MagicDefense, 0, 15) });
        }

        private void AssertBlessing(ref ContentBlob content, string key, string effectKey, (int Level, int Gold)[] raises, (StatType Stat, int Flat, int Percent)[] modifiers)
        {
            int index = content.FindSkill(new ContentId(key));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
            ref var skill = ref content.Skills[index];
            Assert.That((skill.Target, skill.Kind, skill.ImpactTicks, skill.Weapons, skill.EffectId, skill.EffectChancePermille, skill.MaxLevel), Is.EqualTo((SkillTarget.Group, SkillKind.Magic, 20, WeaponType.None, new ContentId(effectKey), 1000, 3)), key);
            for (int level = 1; level <= skill.MaxLevel; level++)
            {
                ref var values = ref skill.AtLevel(level);
                Assert.That((values.Range, values.CooldownTicks, values.ManaCost, values.EffectPowerPercent), Is.EqualTo((20f, 100, 15, 50 + 50 * level)), $"{key} level {level}");
                if (level > 1)
                {
                    Assert.That((values.Needs.Level, values.Needs.GoldCost, values.Needs.BookItemId.IsNone), Is.EqualTo((raises[level - 2].Level, raises[level - 2].Gold, true)), $"{key} level {level}");
                }
            }

            ref var effect = ref content.Effects[content.FindEffect(skill.EffectId)];
            Assert.That((effect.IsDebuff, effect.DurationTicks, effect.GroupId.IsNone, effect.HasHits), Is.EqualTo((false, 3000, true, false)), effectKey);
            Assert.That(effect.Modifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(modifiers), effectKey);
            Assert.That(new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(asset => asset.name == key).Category, Is.EqualTo(SkillCategory.Buff), key);
        }
    }
}
