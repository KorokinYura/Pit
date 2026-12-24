using System;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Content;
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
    }
}
