using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Combat;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Locations
{
    /// <summary>
    /// The NPCs of a location: no units, they stand on a cell that is blocked and low, so ways go round them, shots pass and nothing
    /// takes them for a target. The one of the tests stands on the cell (7, 5) of the arena, to the right of its middle.
    /// </summary>
    public sealed class NpcTests : AreaHitFixture
    {
        private readonly int2 _cell = new int2(7, 5);
        private readonly float2 _place = new float2(7.5f, 5.5f);
        private readonly float2 _behind = new float2(9.2f, 5.5f);

        [Test]
        public void EveryNpc_StandsOnItsCell()
        {
            using var sim = NewSim(Content());
            sim.Tick();
            using var query = sim.EntityManager.CreateEntityQuery(typeof(Npc), typeof(LocalTransform), typeof(LocationId));
            using var npcs = query.ToEntityArray(Allocator.Temp);

            var npc = npcs.ToArray().Single();
            var arena = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Arena));
            var held = sim.EntityManager.GetComponentData<Npc>(npc);
            Assert.That((held.DefinitionId, held.Faces), Is.EqualTo((new ContentId(DummyContent.Npc), new float2(-1f, 0f))));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(npc).Index, Is.EqualTo(arena.Index));
            Assert.That(sim.EntityManager.GetComponentData<LocalTransform>(npc).Position.xy, Is.EqualTo(arena.Origin + _place));
        }

        /// <summary>Without health, a team or a body of its own there is nothing to pick, hit or save.</summary>
        [Test]
        public void Npc_IsNoUnit()
        {
            using var sim = NewSim(Content());
            sim.Tick();
            using var query = sim.EntityManager.CreateEntityQuery(typeof(Npc));

            var npc = query.GetSingletonEntity();

            Assert.That(sim.EntityManager.HasComponent<Health>(npc), Is.False);
            Assert.That(sim.EntityManager.HasComponent<Team>(npc), Is.False);
            Assert.That(sim.EntityManager.HasComponent<PersistentId>(npc), Is.False);
            Assert.That(sim.EntityManager.HasComponent<PhysicsCollider>(npc), Is.False);
        }

        [Test]
        public void Walker_GoesRoundIt()
        {
            using var sim = NewSim(Content());
            var hero = Hero(sim);
            float nearest = float.MaxValue;
            sim.OrderMove(hero, _behind);

            for (int i = 0; i < 60; i++)
            {
                sim.Tick();
                nearest = math.min(nearest, math.distance(sim.LocalPosition(hero), _place));
            }

            Assert.That(math.distance(sim.LocalPosition(hero), _behind), Is.LessThan(0.3f), "it gets there");
            Assert.That(nearest, Is.GreaterThan(0.75f), "past the cell, not over it");
        }

        [Test]
        public void Shot_PassesIt()
        {
            using var sim = NewSim(new ShootContent().Add(Content()));
            var hero = Hero(sim);
            var rat = Rats(sim, _behind).Single();

            Use(sim, hero, ShootContent.Shoot, rat);
            for (int i = 0; i < 10 && Lost(sim, rat) == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>A character on autobattle beside it, with an area skill looped, has nobody to fight.</summary>
        [Test]
        public void NeverATarget()
        {
            using var sim = NewSim(Content());
            var hero = Hero(sim);
            sim.SetKnownLevel(hero, AreaContent.Spin, 1);
            sim.PutOnBar(hero, 0, AreaContent.Spin, isLooped: true);
            var place = new float2(6.6f, 5.5f);
            sim.Teleport(hero, place);
            sim.EnableSystem<CharacterDecisionSystem>();

            Assert.That(sim.SkillsSwung(hero, 60), Has.None.EqualTo(new ContentId(AreaContent.Spin)).And.None.EqualTo(new ContentId("slash")));
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f));
        }

        private ContentDefinitions Content()
        {
            var content = AreaSkills();
            new DummyContent().Stand(content.Locations.Find(location => location.Key == Arena), _cell);
            return content;
        }
    }
}
