using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// What the tests of an enemy's territory share: the rat of <see cref="ChaseFixture"/> with a leash of 8 tiles, which the hero far
    /// across the wall or the stream is out of, and everybody too sturdy to die.
    /// </summary>
    public abstract class TerritoryFixture : ChaseFixture
    {
        protected const string Rat = "rat";
        protected const float LeashRange = 8f;
        protected const int SturdyHp = 100_000;
        /// <summary>In the rat's aggro range from its home, and well inside.</summary>
        protected static readonly float2 Inside = Home + new float2(5f, 0f);
        /// <summary>In the aggro range of a rat that has walked some tiles this way.</summary>
        protected static readonly float2 JustOutside = Home + new float2(LeashRange + 0.1f, 0f);
        protected static readonly float2 JustInside = Home + new float2(LeashRange - 0.1f, 0f);

        protected ContentDefinitions WithShortLeash(ContentDefinitions content)
        {
            var rat = RatOf(content);
            (rat.LeashRange, rat.Stats.MaxHp) = (LeashRange, SturdyHp);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = SturdyHp;
            return content;
        }

        protected EnemyDefinition RatOf(ContentDefinitions content)
        {
            return content.Enemies.Find(enemy => enemy.Key == Rat);
        }

        /// <summary>The rat walks after the hero until it is 3 tiles from its home and more.</summary>
        protected void LureOut(SimTestWorld sim, Entity rat, Entity hero)
        {
            for (int tick = 0; tick < 20 && math.distance(sim.LocalPosition(rat), Home) <= 3f; tick++)
            {
                sim.Tick();
            }

            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.GreaterThan(3f), "precondition: it left its home");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: after the hero");
        }

        /// <summary>Warriors of one group in the field, one at each local position.</summary>
        protected Entity[] Send(SimTestWorld sim, params float2[] positions)
        {
            var heroes = positions.Select((_, i) => sim.Hire($"hero{i}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Field);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], positions[i]);
            }

            return heroes;
        }
    }
}
