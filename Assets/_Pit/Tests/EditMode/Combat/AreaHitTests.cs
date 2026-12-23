using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// Area hits (Plan 06 M6): spin hits every enemy within 1 tile of its user's edge, blast every enemy within 1 tile of its
    /// target's center (AreaContent). The hero stands in the middle of the arena, bodies are 0.3 in radius, so spin reaches
    /// centers 1.6 away and blast's area centers 1.3 away.
    /// </summary>
    public sealed class AreaHitTests
    {
        private const string Arena = "arena";
        private const string Spin = AreaContent.Spin;
        private const string Blast = AreaContent.Blast;
        /// <summary>12 attack against no defense.</summary>
        private const int Damage = 12;
        private static readonly float2 Center = new float2(5.5f, 5.5f);

        [Test]
        public void Around_HitsEveryEnemyInRadius()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var near = Rats(sim, Center + new float2(1f, 0f), Center + new float2(-1.2f, 0f), Center + new float2(0f, 1.4f));
            var far = Rats(sim, Center + new float2(0f, -3f))[0];

            Use(sim, hero, Spin, near[0]);

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(near.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
            Assert.That(Lost(sim, far), Is.Zero);
        }

        /// <summary>A bigger body is reached from farther away: the distance is between the edges.</summary>
        [Test]
        public void Around_ReachIsEdgeToEdge()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var rats = Rats(sim, Center + new float2(1.55f, 0f), Center + new float2(-1.65f, 0f), Center + new float2(0f, 1.75f));
            sim.EntityManager.SetComponentData(rats[2], new BodyRadius { Value = 0.5f });

            Use(sim, hero, Spin, rats[0]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, 0, Damage }));
        }

        [Test]
        public void Around_NeverOwnSide()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var friend = sim.Hire("friend", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, friend), Arena);
            sim.Teleport(hero, Center);
            sim.Teleport(friend, Center + new float2(0f, 1f));
            var rat = Rats(sim, Center + new float2(1f, 0f))[0];

            Use(sim, hero, Spin, rat);

            Assert.That((Lost(sim, rat), Lost(sim, friend), Lost(sim, hero)), Is.EqualTo((Damage, 0, 0)));
        }

        /// <summary>A wall between two bodies stops no area: nothing flies there.</summary>
        [Test]
        public void Around_AcrossWall_Hits()
        {
            var content = AreaSkills();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(new[] { new int2(6, 4), new int2(6, 5), new int2(6, 6) });
            Skill(content, Spin).Range = 1.5f;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            sim.Teleport(hero, new float2(5.6f, 5.5f));
            var rat = Rats(sim, new float2(7.4f, 5.5f))[0];

            Use(sim, hero, Spin, rat);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>The chosen target only turns the user: the hit asks who is around, not for it.</summary>
        [Test]
        public void Around_OtherChosenTarget_StillHitsAll()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var near = Rats(sim, Center + new float2(1f, 0f), Center + new float2(-1f, 0f));
            var far = Rats(sim, Center + new float2(0f, -4f))[0];

            Use(sim, hero, Spin, far);

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(near.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
            Assert.That(Lost(sim, far), Is.Zero);
        }

        [Test]
        public void NobodyInRadius_Refused_NothingSpent()
        {
            var content = AreaSkills();
            Skill(content, Spin).ManaCost = 8;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var far = Rats(sim, Center + new float2(3f, 0f))[0];
            int mana = sim.EntityManager.GetComponentData<Mana>(hero).Current;

            Use(sim, hero, Spin, far);

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange));
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(mana));
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(hero).AsNativeArray().ToArray().Any(cooldown => cooldown.SkillId == new ContentId(Spin)), Is.False, "no cooldown");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
            Assert.That(Areas(sim), Is.Empty);
        }

        /// <summary>Everybody walked away before the impact: the swing lands on nobody and stays spent.</summary>
        [Test]
        public void NobodyLeftAtImpact_Wasted()
        {
            var content = AreaSkills();
            Skill(content, Spin).ImpactTicks = 3;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, Center + new float2(1f, 0f))[0];

            Use(sim, hero, Spin, rat);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it swings");
            Assert.That(Areas(sim), Is.Empty, "nothing landed yet");
            sim.Teleport(rat, Center + new float2(4f, 0f));
            sim.Tick(3);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "landed");
            Assert.That(Lost(sim, rat), Is.Zero);
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(hero).AsNativeArray().ToArray().Any(cooldown => cooldown.SkillId == new ContentId(Spin)), Is.True, "the cooldown stays spent");
            Assert.That(Areas(sim), Has.Length.EqualTo(1), "it is still seen");
        }

        [Test]
        public void AroundTarget_HitsTargetAndNeighbours()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var target = Center + new float2(2.5f, 0f);
            var rats = Rats(sim, target, target + new float2(0f, 1.2f), target + new float2(0f, -1.4f));

            Use(sim, hero, Blast, rats[0]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage, 0 }));
        }

        /// <summary>The user's range is asked of the target alone; its neighbours may stand beyond it.</summary>
        [Test]
        public void AroundTarget_FarFromUser_StillHit()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            var rats = Rats(sim, new float2(5f, 5.5f), new float2(6.2f, 5.5f));

            Use(sim, hero, Blast, rats[1]);
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange), "precondition: the neighbour is out of range");
            Use(sim, hero, Blast, rats[0]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
        }

        [Test]
        public void EachTarget_RollsOwnDamageAndCrit()
        {
            var content = AreaSkills();
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.BaseStats.PhysicalCritChance, warrior.BaseStats.PhysicalCritPower) = (500, 200);
            using var sim = NewSim(content);
            var rules = sim.GetSingleton<CombatRules>();
            rules.DamageSpreadPercent = 50;
            sim.SetSingleton(rules);
            var hero = Hero(sim);
            Ring(sim, 8);

            Use(sim, hero, Spin, Entity.Null);

            var hits = Hits(sim);
            Assert.That(hits, Has.Length.EqualTo(8));
            Assert.That(hits.Select(hit => hit.IsCritical).Distinct().Count(), Is.EqualTo(2), "some crit, some don't");
            Assert.That(hits.Where(hit => !hit.IsCritical).Select(hit => hit.Amount).Distinct().Count(), Is.GreaterThan(1), "each draws its own spread");
        }

        [Test]
        public void EachTarget_RollsOwnEffect()
        {
            var content = AreaSkills();
            var spin = Skill(content, Spin);
            (spin.Effect, spin.EffectChancePermille) = ("poison", 500);
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rats = Ring(sim, 8);

            Use(sim, hero, Spin, Entity.Null);

            int poisoned = rats.Count(rat => sim.EntityManager.GetBuffer<ActiveEffect>(rat).Length > 0);
            Assert.That(poisoned, Is.InRange(1, 7));
        }

        /// <summary>Around the user the nearest; around a target the target itself first, then the nearest to it.</summary>
        [Test]
        public void MaxTargets_KeepsNearest()
        {
            var content = AreaSkills();
            Skill(content, Spin).MaxTargets = 2;
            Skill(content, Blast).MaxTargets = 2;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rats = Rats(sim, Center + new float2(1.5f, 0f), Center + new float2(-1f, 0f), Center + new float2(0f, 1.2f));

            Use(sim, hero, Spin, rats[0]);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage, Damage }), "around the user");

            var target = new float2(8f, 2.5f);
            var around = Rats(sim, target + new float2(-1.2f, 0f), target + new float2(0f, 0.9f), target);
            sim.Teleport(hero, new float2(6.5f, 4f));
            Use(sim, hero, Blast, around[2]);
            Assert.That(around.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage, Damage }), "around the target");
        }

        /// <summary>A big body whose edge lies over the target's center measures nearer than the target itself.</summary>
        [Test]
        public void MaxTargets_KeepsTheTargetItself()
        {
            var content = AreaSkills();
            Skill(content, Blast).MaxTargets = 1;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var target = Center + new float2(2f, 0f);
            var rats = Rats(sim, target + new float2(0f, 1f), target);
            sim.EntityManager.SetComponentData(rats[0], new BodyRadius { Value = 2f });

            Use(sim, hero, Blast, rats[1]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage }));
        }

        [Test]
        public void Kills_AllCredited()
        {
            using var sim = NewSim(AreaSkills(ratHealth: Damage));
            var hero = Hero(sim);
            Ring(sim, 3);

            Use(sim, hero, Spin, Entity.Null);

            var deaths = Events<UnitDiedEvent>(sim);
            Assert.That(deaths, Has.Length.EqualTo(3));
            Assert.That(deaths.Select(death => death.Killer), Is.All.EqualTo(hero));
        }

        /// <summary>One event for an area, however many it hurts; none for a blow at one enemy.</summary>
        [Test]
        public void AreaEvent_OncePerArea()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var rats = Rats(sim, Center + new float2(1f, 0f), Center + new float2(-1f, 0f), Center + new float2(0f, 1f));

            Use(sim, hero, "slash", rats[0]);
            Assert.That(Lost(sim, rats[0]), Is.EqualTo(Damage), "precondition: the blow landed");
            Assert.That(Areas(sim), Is.Empty, "a blow");

            Use(sim, hero, Spin, rats[0]);
            AssertArea(sim, hero, Spin, hero);

            sim.Tick();
            Assert.That(Areas(sim), Is.Empty, "gone the next tick");

            Use(sim, hero, Blast, rats[1]);
            AssertArea(sim, hero, Blast, rats[1]);
        }

        [Test]
        public void EnemyAreaSkill_HitsCharacters()
        {
            using var sim = NewSim();
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");
            sim.SendGroup(sim.CreateGroup(first, second), Arena);
            var rats = Rats(sim, Center, Center + new float2(0f, 1f));
            sim.Teleport(first, Center + new float2(1f, 0f));
            sim.Teleport(second, Center + new float2(-1f, 0f));

            Use(sim, rats[0], Spin, first);

            Assert.That((Lost(sim, first), Lost(sim, second)), Is.EqualTo((2, 2)), "attack 6 - defense 4");
            Assert.That(Lost(sim, rats[1]), Is.Zero, "its own side");
        }

        /// <summary>A fallen character's body lies in the location; an area passes over it.</summary>
        [Test]
        public void DeadInRadius_Skipped()
        {
            using var sim = NewSim();
            sim.DisableSystem<CharacterDeathSystem>();
            var living = sim.Hire("living", "warrior");
            var dead = sim.Hire("dead", "warrior");
            sim.SendGroup(sim.CreateGroup(living, dead), Arena);
            var rat = Rats(sim, Center)[0];
            sim.Teleport(living, Center + new float2(1f, 0f));
            sim.Teleport(dead, Center + new float2(-1f, 0f));
            sim.EntityManager.SetComponentEnabled<Dead>(dead, true);

            Use(sim, rat, Spin, living);

            Assert.That(Hits(sim).Select(hit => hit.Target), Is.EqualTo(new[] { living }));
        }

        /// <summary>The area alone, for a hit that lands at a point without its user: the team's opponents around it, nearest first.</summary>
        [Test]
        public void CollectArea_OpponentsAroundPoint_NearestFirst()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var rats = Rats(sim, Center + new float2(1.2f, 0f), Center + new float2(-0.9f, 0f), Center + new float2(0f, 1.4f));
            sim.Tick();

            Assert.That(Collect(sim, TeamKind.Players, 1f, maxTargets: 0), Is.EqualTo(new[] { rats[1], rats[0] }), "1.4 is 1.1 to the edge");
            Assert.That(Collect(sim, TeamKind.Players, 1f, maxTargets: 1), Is.EqualTo(new[] { rats[1] }), "capped");
            Assert.That(Collect(sim, TeamKind.Enemies, 1f, maxTargets: 0), Is.EqualTo(new[] { hero }), "the other team's");
            Assert.That(Collect(sim, TeamKind.Players, 0.1f, maxTargets: 0), Is.Empty, "what the list held is gone");
        }

        [Test]
        public void SameSeed_SameResult()
        {
            Assert.That(Fight(), Is.EqualTo(Fight()));
        }

        /// <summary>CollectArea around the middle of the arena, into a list that holds something already.</summary>
        private Entity[] Collect(SimTestWorld sim, TeamKind userTeam, float radius, int maxTargets)
        {
            ref var state = ref sim.World.Unmanaged.ResolveSystemStateRef(sim.World.GetExistingSystem<LookupSourceSystem>());
            var hits = new SkillHits(ref state);
            hits.Update(ref state);
            var sensor = new UnitSensor(
                sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld,
                sim.GetSingleton<MovementRules>().SensorMargin,
                sim.GetLookup<PersistentId>(),
                sim.GetLookup<Dead>(),
                sim.GetLookup<BodyRadius>(),
                sim.GetLookup<LocalTransform>());
            var targets = new NativeList<Entity>(Allocator.Temp);
            targets.Add(Entity.Null);
            hits.CollectArea(sim.ToWorld(Arena, Center), userTeam, radius, maxTargets, sensor, ref targets);
            var found = targets.AsArray().ToArray();
            targets.Dispose();
            return found;
        }

        /// <summary>The damage of three spins among eight rats, in the order it landed.</summary>
        private (int Amount, bool IsCritical, float2 Position)[] Fight()
        {
            var content = AreaSkills();
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.BaseStats.PhysicalCritChance, warrior.BaseStats.PhysicalCritPower) = (500, 200);
            using var sim = NewSim(content);
            var rules = sim.GetSingleton<CombatRules>();
            rules.DamageSpreadPercent = 50;
            sim.SetSingleton(rules);
            var hero = Hero(sim);
            Ring(sim, 8);
            var landed = new List<(int, bool, float2)>();
            for (int use = 0; use < 3; use++)
            {
                Use(sim, hero, Spin, Entity.Null);
                landed.AddRange(Hits(sim).Select(hit => (hit.Amount, hit.IsCritical, hit.Position)));
                sim.Tick(10);
            }

            Assert.That(landed, Has.Count.EqualTo(24), "precondition: every spin hit all of them");
            return landed.ToArray();
        }

        /// <summary>The test content with the area skills and rats no test kills but the one that says so.</summary>
        private ContentDefinitions AreaSkills(int ratHealth = 100_000)
        {
            var content = new AreaContent().Add(new TestContent().Create());
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = ratHealth;
            return content;
        }

        private SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }

        /// <summary>A world where nobody decides: only the tests' orders are carried out.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? AreaSkills(), decisions: false);
        }

        /// <summary>A warrior alone in the middle of the arena.</summary>
        private Entity Hero(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            sim.Teleport(hero, Center);
            return hero;
        }

        private Entity[] Rats(SimTestWorld sim, params float2[] positions)
        {
            return positions.Select(position => sim.SpawnEnemy("rat", Arena, position)).ToArray();
        }

        /// <summary>Rats in a circle around the middle, all in spin's reach and none touching another.</summary>
        private Entity[] Ring(SimTestWorld sim, int count)
        {
            return Rats(sim, Enumerable.Range(0, count).Select(i => Center + 1.3f * new float2(math.cos(i * 2f * math.PI / count), math.sin(i * 2f * math.PI / count))).ToArray());
        }

        /// <summary>
        /// Orders the skill and runs the tick that starts it, in which one without ImpactTicks lands. A tick goes first: the
        /// sensor reads the last physics step, which knows no body made or moved since.
        /// </summary>
        private void Use(SimTestWorld sim, Entity user, string skill, Entity target)
        {
            sim.Tick();
            sim.OrderSkill(user, skill, target);
            sim.Tick();
        }

        private SkillUseResult Result(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        private int Lost(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp - sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        private T[] Events<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var events = query.ToComponentDataArray<T>(Allocator.Temp);
            return events.ToArray();
        }

        private HitEvent[] Hits(SimTestWorld sim)
        {
            return Events<HitEvent>(sim);
        }

        private AreaHitEvent[] Areas(SimTestWorld sim)
        {
            return Events<AreaHitEvent>(sim);
        }

        private void AssertArea(SimTestWorld sim, Entity source, string skill, Entity middle)
        {
            var areas = Areas(sim);
            Assert.That(areas, Has.Length.EqualTo(1), skill);
            int arena = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Arena)).Index;
            Assert.That((areas[0].Source, areas[0].SkillId, areas[0].LocationIndex), Is.EqualTo((source, new ContentId(skill), arena)));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, sim.LocalPosition(middle))), Is.LessThan(0.01f), "its middle");
            Assert.That(areas[0].Direction, Is.EqualTo(float2.zero), "round");
        }
    }
}
