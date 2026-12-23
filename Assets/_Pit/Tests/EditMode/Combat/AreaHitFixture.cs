using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// What the tests of area hits share (Plan 06 M6): a hero in the middle of the arena among rats that nobody decides for,
    /// the area skills of AreaContent, and what landed. Every body is 0.3 in radius.
    /// </summary>
    public abstract class AreaHitFixture
    {
        protected const string Arena = "arena";
        /// <summary>12 attack against no defense.</summary>
        protected const int Damage = 12;
        protected static readonly float2 Center = new float2(5.5f, 5.5f);

        /// <summary>The test content with the area skills and rats no test kills but the one that says so.</summary>
        protected ContentDefinitions AreaSkills(int ratHealth = 100_000)
        {
            var content = new AreaContent().Add(new TestContent().Create());
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = ratHealth;
            return content;
        }

        protected SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }

        /// <summary>A world where nobody decides: only the tests' orders are carried out.</summary>
        protected SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? AreaSkills(), decisions: false);
        }

        /// <summary>The same with hits that roll: a warrior's crits half the time, and every damage is spread.</summary>
        protected SimTestWorld NewRollingSim(ContentDefinitions? content = null)
        {
            content ??= AreaSkills();
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.BaseStats.PhysicalCritChance, warrior.BaseStats.PhysicalCritPower) = (500, 200);
            var sim = NewSim(content);
            try
            {
                var rules = sim.GetSingleton<CombatRules>();
                rules.DamageSpreadPercent = 50;
                sim.SetSingleton(rules);
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>A warrior alone in the middle of the arena.</summary>
        protected Entity Hero(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            sim.Teleport(hero, Center);
            return hero;
        }

        protected Entity[] Rats(SimTestWorld sim, params float2[] positions)
        {
            return positions.Select(position => sim.SpawnEnemy("rat", Arena, position)).ToArray();
        }

        /// <summary>Rats in a circle around the middle, the first to its right, all in spin's reach and none touching another.</summary>
        protected Entity[] Ring(SimTestWorld sim, int count)
        {
            return Rats(sim, Enumerable.Range(0, count).Select(i => At(i * 360f / count, 1.3f)).ToArray());
        }

        /// <summary>The point this far from the middle of the arena, at an angle counted from the x axis toward the y axis.</summary>
        protected float2 At(float degrees, float distance)
        {
            float angle = math.radians(degrees);
            return Center + distance * new float2(math.cos(angle), math.sin(angle));
        }

        /// <summary>
        /// Orders the skill and runs the tick that starts it, in which one without ImpactTicks lands. A tick goes first: the
        /// sensor reads the last physics step, which knows no body made or moved since.
        /// </summary>
        protected void Use(SimTestWorld sim, Entity user, string skill, Entity target)
        {
            sim.Tick();
            sim.OrderSkill(user, skill, target);
            sim.Tick();
        }

        /// <summary>What three uses of the skill among eight rats dealt, in the order it landed; each rolls its hits.</summary>
        protected (int Amount, bool IsCritical, float2 Position)[] Fight(string skill, int hits)
        {
            using var sim = NewRollingSim();
            var hero = Hero(sim);
            var rats = Ring(sim, 8);
            var landed = new List<(int, bool, float2)>();
            for (int use = 0; use < 3; use++)
            {
                Use(sim, hero, skill, rats[0]);
                landed.AddRange(Hits(sim).Select(hit => (hit.Amount, hit.IsCritical, hit.Position)));
                sim.Tick(10);
            }

            Assert.That(landed, Has.Count.EqualTo(hits), "precondition: every use hit all it reaches");
            return landed.ToArray();
        }

        protected SkillUseResult Result(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        protected int Lost(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp - sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        protected bool IsCoolingDown(SimTestWorld sim, Entity unit, string skill)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(unit).AsNativeArray().ToArray().Any(cooldown => cooldown.SkillId == new ContentId(skill));
        }

        protected T[] Events<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var events = query.ToComponentDataArray<T>(Allocator.Temp);
            return events.ToArray();
        }

        protected HitEvent[] Hits(SimTestWorld sim)
        {
            return Events<HitEvent>(sim);
        }

        protected AreaHitEvent[] Areas(SimTestWorld sim)
        {
            return Events<AreaHitEvent>(sim);
        }

        /// <summary>One area landed in this tick: the skill's, with this unit in its middle, pointing this way (zero for a round one).</summary>
        protected void AssertArea(SimTestWorld sim, Entity source, string skill, Entity middle, float2 direction = default)
        {
            var areas = Areas(sim);
            Assert.That(areas, Has.Length.EqualTo(1), skill);
            int arena = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Arena)).Index;
            Assert.That((areas[0].Source, areas[0].SkillId, areas[0].LocationIndex), Is.EqualTo((source, new ContentId(skill), arena)));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, sim.LocalPosition(middle))), Is.LessThan(0.01f), "its middle");
            Assert.That(math.distance(areas[0].Direction, direction), Is.LessThan(0.001f), $"its way: {areas[0].Direction}");
            Assert.That(areas[0].IsShot, Is.EqualTo(skill == ShootContent.Shoot), "a projectile's burst");
        }
    }
}
