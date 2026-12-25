#nullable enable
using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// What the tests of a stand share (Stands): the field with a stream three tiles wide (the columns 7 to 9) and a ford in the lowest
    /// row, so the way round from <see cref="Bank"/> to <see cref="Across"/> is about 24 tiles, and what a hero does there.
    /// </summary>
    public abstract class StandFixture
    {
        protected const string Field = "field";
        protected const string Rain = "rain";
        protected const string Mend = "mend";
        protected const string Longshot = "longshot";
        protected const float LongRange = 9f;
        /// <summary>The first column of the far bank.</summary>
        protected const float FarBank = 10f;
        protected static readonly float2 Bank = new float2(2.5f, 10.5f);
        protected static readonly float2 Across = new float2(12.5f, 10.5f);
        /// <summary>The cell on the own shore nearest to <see cref="Bank"/> that has <see cref="Across"/> in range.</summary>
        protected static readonly float2 Shore = new float2(6.5f, 10.5f);

        /// <summary>Ticks until the hero uses the skill, which may take the way round; returns how far it walked.</summary>
        protected float WalkUntilUsed(SimTestWorld sim, Entity hero, string skill, Action? eachTick = null)
        {
            float walked = 0f;
            uint before = SwingOf(sim, hero).StartTick;
            for (int tick = 0; tick < 300; tick++)
            {
                var place = sim.LocalPosition(hero);
                sim.Tick();
                eachTick?.Invoke();
                walked += math.distance(place, sim.LocalPosition(hero));
                if (SwingOf(sim, hero).StartTick != before)
                {
                    Assert.That(SwingOf(sim, hero).SkillId, Is.EqualTo(new ContentId(skill)));
                    return walked;
                }

                Assert.That(sim.RejectionReasons(), Is.Empty, $"tick {tick}");
            }

            Assert.Fail($"never used; the hero is at {sim.LocalPosition(hero)} after {walked} tiles, its stand {StandOf(sim, hero).Answer} {StandPlace(sim, hero)}");
            return walked;
        }

        protected void AssertStand(SimTestWorld sim, Entity hero, float2 stand)
        {
            Assert.That((StandOf(sim, hero).Answer, StandPlace(sim, hero), IsWalking(sim, hero)), Is.EqualTo((StandAnswer.Stand, stand, true)));
        }

        /// <summary>How many searches for a stand these ticks made; ends before when asked to.</summary>
        protected int CountSearches(SimTestWorld sim, int ticks, Action eachTick, Func<bool>? isOver = null)
        {
            int searches = 0;
            for (int tick = 0; tick < ticks && !(isOver?.Invoke() ?? false); tick++)
            {
                sim.Tick();
                searches += SearchesOf(sim);
                eachTick();
            }

            return searches;
        }

        protected int SearchesOf(SimTestWorld sim)
        {
            return CountsOf(sim).Searches;
        }

        protected StandSearchCounts CountsOf(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<CharacterDecisionSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<CharacterDecisionSystem>(handle).LastStandSearches;
        }

        protected void SetStandBudget(SimTestWorld sim, int cells)
        {
            var rules = sim.GetSingleton<DecisionRules>();
            rules.StandSearchCells = cells;
            sim.SetSingleton(rules);
        }

        protected ChosenStand StandOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<ChosenStand>(hero);
        }

        /// <summary>In the field's own coordinates.</summary>
        protected float2 StandPlace(SimTestWorld sim, Entity hero)
        {
            return StandOf(sim, hero).Place - sim.ToWorld(Field, float2.zero);
        }

        protected Swing SwingOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Swing>(hero);
        }

        protected bool IsWalking(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
        }

        protected Entity Rat(SimTestWorld sim, float2 place)
        {
            var rat = sim.SpawnEnemy("rat", Field, place);
            sim.Tick();
            return rat;
        }

        protected ContentDefinitions WithStream()
        {
            return WithWater(new int2(7, 1), new int2(9, 19));
        }

        /// <summary>A square field with deep water on every cell between these two, both among them.</summary>
        protected ContentDefinitions WithWater(int2 from, int2 to, int size = 20)
        {
            var content = Open(size);
            var span = to - from + 1;
            new TestContent().AddDeepWater(FieldOf(content), Enumerable.Range(0, span.x * span.y).Select(i => from + new int2(i % span.x, i / span.x)).ToArray());
            return content;
        }

        /// <summary>An empty field, and everything the heroes use.</summary>
        protected ContentDefinitions Open(int size = 20)
        {
            var content = new BowContent().Add(new ShootContent().Add(new TestContent().Create(), range: 6f));
            content = new ReviveContent().Add(new ChargeContent().Add(new StunContent().Add(content)));
            content.Skills.Add(new SkillDefinition { Key = Mend, Target = SkillTarget.Ally, Range = 6f, CooldownTicks = 10, HealAmount = 1 });
            content.Skills.Add(new SkillDefinition { Key = Rain, Target = SkillTarget.Enemy, Range = 6f, AreaRadius = 1f, CooldownTicks = 10, DamagePercent = 1 });
            content.Skills.Add(new SkillDefinition { Key = Longshot, Target = SkillTarget.Enemy, Range = LongRange, CooldownTicks = 100, DamagePercent = 1, ProjectileSpeed = 12f });
            FieldOf(content).Size = new int2(size, size);
            FieldOf(content).SpawnZones.Clear();
            return content;
        }

        protected LocationDefinition FieldOf(ContentDefinitions content)
        {
            return content.Locations.Find(location => location.Key == Field);
        }
    }
}
