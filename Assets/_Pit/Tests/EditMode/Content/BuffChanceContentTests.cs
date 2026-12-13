using System;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Content;
using Pit.Tests.Support;

namespace Pit.Tests.Content
{
    /// <summary>
    /// A buff always lands (combat.md, Yura 2026-12-12), so a bake refuses a skill whose effect is not a debuff with an
    /// effect chance below 100%.
    /// </summary>
    public sealed class BuffChanceContentTests
    {
        [Test]
        public void Content_BuffBelowFullChance_Refused()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Find(skill => skill.Key == "battle_cry").EffectChancePermille = 999;

            Assert.That(() => new ContentBlobBuilder().Build(definitions),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("Skill 'battle_cry': a buff's effect always applies; EffectChancePermille must be 1000."));
        }

        [Test]
        public void Content_DebuffBelowFullChance_Builds()
        {
            var definitions = new TestContent().Create();
            var bite = definitions.Skills.Find(skill => skill.Key == "poison_bite");
            Assert.That(bite.EffectChancePermille, Is.LessThan(1000), "precondition: poison_bite's debuff may miss");

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.Value.Skills.Length, Is.EqualTo(definitions.Skills.Count));
        }

        [Test]
        public void Content_BuffAtFullChance_Builds()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Find(skill => skill.Key == "battle_cry").EffectChancePermille = 1000;

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.Value.Skills.Length, Is.EqualTo(definitions.Skills.Count));
        }
    }
}
