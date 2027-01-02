using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Locations
{
    /// <summary>
    /// A group goes through a passage whole, the living and the dead, as it is: no healing and no raising, but for the road to
    /// the hub, which is a recall. The tests' group goes from the arena to the cellar, whose entry is (1.5, 1.5).
    /// </summary>
    public sealed class UsePassageTests
    {
        private const string Arena = PassageContent.Arena;
        private const string Cellar = PassageContent.Cellar;
        private const string Hub = PassageContent.Hub;
        private static readonly float2 Entry = new float2(1.5f, 1.5f);

        private readonly PassageContent _passages = new PassageContent();
        private readonly NpcContent _crews = new NpcContent();

        [Test]
        public void OneWalksUp_TheWholeGroupGoes_TheDeadStayDead()
        {
            using var sim = NewSim(decisions: true);
            var crew = _crews.Crew(sim, 4);
            Kill(sim, crew[3]);
            uint fallTick = sim.EntityManager.GetComponentData<Fallen>(crew[3]).Tick;

            sim.OrderManualApproach(crew[1], _passages.Find(sim, Cellar));
            for (int i = 0; i < 120 && PlaceOf(sim, crew[0]) != sim.GetLocation(Cellar); i++)
            {
                sim.Tick();
            }

            Assert.That(PlaceOf(sim, crew[0]), Is.EqualTo(sim.GetLocation(Cellar)));
            Assert.That(sim.RejectionReasons(), Is.Empty);
            var index = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Cellar)).Index;
            var living = crew.Take(3).ToArray();
            Assert.That(living.Select(hero => sim.EntityManager.GetSharedComponent<LocationId>(hero).Index), Has.All.EqualTo(index));
            Assert.That(math.distance(sim.LocalPosition(crew[0]), Entry), Is.LessThan(0.05f), "the first in the group's order on the entry itself");
            Assert.That(living.Select(hero => sim.EntityManager.GetComponentData<HomePosition>(hero).Value), Has.All.EqualTo(sim.ToWorld(Cellar, Entry)));
            for (int i = 0; i < living.Length; i++)
            {
                for (int j = i + 1; j < living.Length; j++)
                {
                    Assert.That(math.distance(sim.LocalPosition(living[i]), sim.LocalPosition(living[j])), Is.GreaterThan(0.6f), $"{i} and {j} don't overlap");
                }
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(crew[3]), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(crew[3]).Tick, Is.EqualTo(fallTick));
            var body = sim.EntityManager.GetComponentData<Fallen>(crew[3]).Body;
            Assert.That(math.distance(sim.LocalPosition(body), Entry), Is.InRange(0.6f, 3f), "its body lies beside them");
            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void HealthManaEffectsAndCooldowns_AreKept()
        {
            using var sim = NewSim();
            var hero = _crews.Crew(sim).Single();
            var entities = sim.EntityManager;
            sim.RequestDamage(hero, 40);
            sim.LandEffect(hero, "battle_cry_fx");
            entities.SetComponentData(hero, new Mana { Current = 7 });
            entities.GetBuffer<SkillCooldown>(hero).Add(new SkillCooldown { SkillId = new ContentId("battle_cry"), ReadyTick = 5000 });
            int health = entities.HealthInHundredths(hero);
            int effects = entities.GetBuffer<ActiveEffect>(hero).Length;
            int modifiers = entities.GetBuffer<StatModifier>(hero).Length;
            Assert.That((health < entities.GetComponentData<FinalStats>(hero).Value.MaxHp, effects), Is.EqualTo((true, 1)), "precondition");

            Use(sim, hero, Cellar);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Cellar)), "precondition");
            Assert.That((entities.HealthInHundredths(hero), entities.GetComponentData<Mana>(hero).Current), Is.EqualTo((health, 7)));
            Assert.That((entities.GetBuffer<ActiveEffect>(hero).Length, entities.GetBuffer<StatModifier>(hero).Length), Is.EqualTo((effects, modifiers)));
            Assert.That(entities.GetBuffer<SkillCooldown>(hero).AsNativeArray().ToArray().Any(cooldown => cooldown.ReadyTick == 5000), Is.True);
        }

        /// <summary>Whatever it was doing named somebody or some place that stayed behind.</summary>
        [Test]
        public void WhatItWasDoing_StaysBehind()
        {
            using var sim = NewSim();
            var hero = _crews.Crew(sim).Single();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 5.5f));
            var entities = sim.EntityManager;
            entities.SetComponentData(hero, new Swing { SkillId = new ContentId("battle_cry"), Target = rat, StartTick = sim.CurrentTick });
            entities.SetComponentEnabled<Swing>(hero, true);
            entities.SetComponentData(hero, new Charge { Target = rat, EndTick = sim.CurrentTick + 100 });
            entities.SetComponentEnabled<Charge>(hero, true);
            entities.SetComponentData(hero, new Push { Velocity = new float2(1f, 0f), EndTick = sim.CurrentTick + 100 });
            entities.SetComponentEnabled<Push>(hero, true);
            entities.SetComponentData(hero, new ActionIntent { SkillId = new ContentId("battle_cry"), Target = rat });
            entities.SetComponentEnabled<ActionIntent>(hero, true);
            entities.SetComponentData(hero, new Counter { Target = rat, StartTick = sim.CurrentTick + 100 });
            entities.SetComponentEnabled<Counter>(hero, true);
            sim.OrderMove(hero, new float2(8.5f, 8.5f));
            entities.GetBuffer<PathWaypoint>(hero).Add(default);
            entities.SetComponentData(hero, new ManualOrder { Kind = ManualOrderKind.Attack, Target = rat, UseSkillId = new ContentId("battle_cry"), AutoTarget = rat, IsHoldingPlace = true });
            entities.SetComponentData(hero, new ChasedTarget { Unit = rat, WalkLeft = 5f });
            entities.SetComponentData(hero, new ChosenStand { Target = rat });
            entities.SetComponentData(hero, new LastDamagedBy { Source = rat });
            entities.SetComponentData(hero, new LastBlow { Tick = sim.CurrentTick });
            entities.SetComponentData(hero, new PhysicsVelocity { Linear = new float3(3f, 0f, 0f) });

            Use(sim, hero, Cellar);

            foreach (var (isOn, name) in new[]
            {
                (entities.IsComponentEnabled<Swing>(hero), "swing"),
                (entities.IsComponentEnabled<Charge>(hero), "charge"),
                (entities.IsComponentEnabled<Push>(hero), "push"),
                (entities.IsComponentEnabled<ActionIntent>(hero), "action"),
                (entities.IsComponentEnabled<Counter>(hero), "counter"),
                (entities.IsComponentEnabled<MoveIntent>(hero), "walk"),
            })
            {
                Assert.That(isOn, Is.False, name);
            }

            Assert.That(entities.GetBuffer<PathWaypoint>(hero).Length, Is.Zero);
            var order = entities.GetComponentData<ManualOrder>(hero);
            Assert.That((order.Kind, order.Target, order.HasUse, order.AutoTarget, order.IsHoldingPlace), Is.EqualTo((ManualOrderKind.None, Entity.Null, false, Entity.Null, false)));
            Assert.That(entities.GetComponentData<ChasedTarget>(hero).Unit, Is.EqualTo(Entity.Null));
            Assert.That(entities.GetComponentData<ChosenStand>(hero).Target, Is.EqualTo(Entity.Null));
            Assert.That(entities.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(Entity.Null));
            Assert.That(entities.GetComponentData<LastBlow>(hero).Tick, Is.Zero);
            Assert.That(math.distance(sim.LocalPosition(hero), Entry), Is.LessThan(0.01f));
        }

        /// <summary>A charge is ended by its own system, which gives the usual collider back: who arrives doesn't walk through units.</summary>
        [Test]
        public void ChargeUnderWay_EndsWithTheUsualCollider()
        {
            using var sim = new SimTestWorld(new ChargeContent().Add(new StunContent().Add(_passages.Create())), decisions: false);
            var hero = _crews.Crew(sim).Single();
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            var rat = sim.SpawnEnemy("rat", Arena, new float2(7.5f, 5.5f));
            var usual = sim.EntityManager.GetComponentData<PhysicsCollider>(hero).Value;
            sim.OrderSkill(hero, ChargeContent.Charge, rat);
            sim.Tick(2);
            Assert.That(sim.EntityManager.IsComponentEnabled<Charge>(hero), Is.True, "precondition: it charges");
            Assert.That(sim.EntityManager.GetComponentData<PhysicsCollider>(hero).Value == usual, Is.False, "precondition: through units");

            Use(sim, hero, Cellar);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Cellar)), "precondition");
            Assert.That(sim.EntityManager.IsComponentEnabled<Charge>(hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<PhysicsCollider>(hero).Value == usual, Is.True);
            sim.Tick();
            Assert.That(math.distance(sim.LocalPosition(hero), Entry), Is.LessThan(0.01f), "it stands");
        }

        [Test]
        public void Stun_IsKept_AndEndsInTime()
        {
            using var sim = new SimTestWorld(new StunContent().Add(_passages.Create()), decisions: false);
            var hero = _crews.Crew(sim).Single();
            sim.LandEffect(hero, StunContent.Stunned);
            Assert.That(sim.EntityManager.IsComponentEnabled<Stunned>(hero), Is.True, "precondition");

            Use(sim, hero, Cellar);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Cellar)), "precondition");
            Assert.That(sim.EntityManager.IsComponentEnabled<Stunned>(hero), Is.True);
            sim.Tick(StunContent.StunnedTicks);
            Assert.That(sim.EntityManager.IsComponentEnabled<Stunned>(hero), Is.False);
        }

        /// <summary>As it is: one that works goes on, one asleep for want of mana isn't woken.</summary>
        [Test]
        public void Toggle_IsKept([Values] bool isAsleep)
        {
            using var sim = new SimTestWorld(_passages.Add(new ToggleContent().Create()), decisions: false);
            var hero = _crews.Crew(sim).Single();
            var entities = sim.EntityManager;
            sim.SetKnownLevel(hero, ToggleContent.Berserker, 1);
            sim.PutOnBar(hero, 10, ToggleContent.Berserker);
            sim.SwitchToggle(hero, ToggleContent.Berserker, true);
            if (isAsleep)
            {
                sim.SetMana(hero, 0);
                sim.Tick(10);
            }

            int effects = isAsleep ? 0 : 1;
            Assert.That(Toggle(), Is.EqualTo((new ContentId(ToggleContent.Berserker), isAsleep, effects)), "precondition");

            Use(sim, hero, Cellar);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Cellar)), "precondition");
            Assert.That(Toggle(), Is.EqualTo((new ContentId(ToggleContent.Berserker), isAsleep, effects)));

            (ContentId Skill, bool IsAsleep, int Effects) Toggle()
            {
                var toggle = entities.GetBuffer<ActiveToggle>(hero).AsNativeArray().ToArray().Single();
                return (toggle.SkillId, toggle.IsAsleep, entities.GetBuffer<ActiveEffect>(hero).Length);
            }
        }

        [Test]
        public void ShotInFlight_MissesWhoLeft()
        {
            using var sim = new SimTestWorld(new ShootContent().Add(_passages.Create()), decisions: false);
            var hero = _crews.Crew(sim).Single();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(7.5f, 1.5f));
            sim.OrderSkill(rat, ShootContent.Shoot, hero);
            sim.Tick(2);
            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.EqualTo(1), "precondition: in the air");
            int health = sim.EntityManager.HealthInHundredths(hero);

            Use(sim, hero, Cellar);
            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.EqualTo(1), "precondition: still in the air");
            sim.Tick(20);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Cellar)), "precondition");
            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.Zero);
            Assert.That(sim.EntityManager.HealthInHundredths(hero), Is.EqualTo(health));
        }

        /// <summary>The rat's bite is on its way when its victim leaves.</summary>
        [Test]
        public void EnemysBlow_MissesWhoLeft()
        {
            var content = _passages.Create();
            content.Skills.Find(skill => skill.Key == "bite").ImpactTicks = 15;
            using var sim = new SimTestWorld(content, decisions: false, enemyDecisions: false);
            var hero = _crews.Crew(sim).Single();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.3f, 1.5f));
            sim.OrderSkill(rat, "bite", hero);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(rat), Is.True, "precondition");
            int health = sim.EntityManager.HealthInHundredths(hero);

            Use(sim, hero, Cellar);
            sim.Tick(20);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Cellar)), "precondition");
            Assert.That(sim.EntityManager.HealthInHundredths(hero), Is.EqualTo(health));
        }

        /// <summary>Raised by a skill just before: it stands up where its body lies now.</summary>
        [Test]
        public void GettingUp_EndsInTheNewPlace()
        {
            using var sim = NewSim();
            var crew = _crews.Crew(sim, 2);
            Kill(sim, crew[1]);
            var body = sim.EntityManager.GetComponentData<Fallen>(crew[1]).Body;
            sim.EntityManager.SetComponentData(body, new FallenBody { Character = crew[1], RiseTick = sim.CurrentTick + 5, RisePercent = 50 });

            Use(sim, crew[0], Cellar);
            sim.Tick(5);

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(crew[1]), Is.False);
            Assert.That(math.distance(sim.LocalPosition(crew[1]), Entry), Is.InRange(0.6f, 3f));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(crew[1]), Is.EqualTo(sim.EntityManager.GetSharedComponent<LocationId>(crew[0])));
        }

        [Test]
        public void TwoArriveTogether_OneMove_NoRefusal()
        {
            using var sim = NewSim(decisions: true);
            var crew = _crews.Crew(sim, 2);
            var door = _passages.Find(sim, Cellar);
            sim.Teleport(crew[0], new float2(6.5f, 2.5f));
            sim.Teleport(crew[1], new float2(5.5f, 1.5f));
            foreach (var hero in crew)
            {
                sim.Queue(new ManualApproachRequest { Character = hero, Target = door });
            }

            sim.Tick();
            Assert.That(sim.CountEntitiesWith<UsePassageRequest>(), Is.EqualTo(1));
            sim.Tick();

            Assert.That(PlaceOf(sim, crew[0]), Is.EqualTo(sim.GetLocation(Cellar)));
            Assert.That((sim.RejectionReasons().Length, sim.CountEntitiesWith<UsePassageRequest>()), Is.EqualTo((0, 0)));
            Assert.That(sim.CountEntitiesWith<TalkedEvent>(), Is.Zero, "nobody was talked to");
        }

        [Test]
        public void TwoGroupsInOneTick_BothGo()
        {
            using var sim = NewSim();
            var first = _crews.Crew(sim).Single();
            var second = _crews.Crew(sim, name: "second").Single();
            QueueUse(sim, first, Cellar);

            Use(sim, second, Cellar);

            Assert.That(new[] { PlaceOf(sim, first), PlaceOf(sim, second) }, Has.All.EqualTo(sim.GetLocation(Cellar)));
        }

        [Test]
        public void RecalledInTheSameTick_IsInTheHub()
        {
            using var sim = NewSim();
            var hero = _crews.Crew(sim).Single();
            QueueUse(sim, hero, Cellar);

            sim.Recall(GroupOf(sim, hero));

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.False);
            Assert.That((sim.RejectionReasons().Length, sim.CountEntitiesWith<UsePassageRequest>()), Is.EqualTo((0, 0)));
        }

        [Test]
        public void RejoinInTheSameTick_RisesAtTheNewEntry()
        {
            using var sim = NewSim();
            var crew = _crews.Crew(sim, 2);
            Kill(sim, crew[1]);
            QueueUse(sim, crew[0], Cellar);

            sim.Rejoin(GroupOf(sim, crew[0]));

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(crew[1]), Is.False);
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(crew[1]).Index, Is.EqualTo(sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Cellar)).Index));
        }

        /// <summary>Whoever arrived died in the same tick, and nobody else lives.</summary>
        [Test]
        public void WipedGroup_LiesWhereItFell()
        {
            using var sim = NewSim();
            var hero = _crews.Crew(sim).Single();
            Kill(sim, hero);

            Use(sim, hero, Cellar);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Arena)));
            Assert.That(sim.RejectionReasons(), Is.Empty);
            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void RoadToTheHub_IsARecall()
        {
            using var sim = NewSim(decisions: true);
            var crew = _crews.Crew(sim, 2);
            Kill(sim, crew[1]);
            sim.Teleport(crew[0], PassageContent.Road);

            sim.OrderManualApproach(crew[0], _passages.Find(sim, Hub));
            sim.Tick();

            Assert.That(PlaceOf(sim, crew[0]), Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(crew[1]), Is.False, "back in the hub nobody is dead");
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        [Test]
        public void TheStairs_LeadBack()
        {
            using var sim = NewSim(decisions: true);
            var hero = _crews.Crew(sim).Single();
            Use(sim, hero, Cellar);
            sim.Teleport(hero, PassageContent.Stairs);

            sim.OrderManualApproach(hero, _passages.Find(sim, Arena));
            sim.Tick();

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Arena)));
        }

        /// <summary>Only an order leads through a passage.</summary>
        [Test]
        public void Autobattle_NeverGoesThrough()
        {
            using var sim = NewSim(decisions: true);
            var hero = _crews.Crew(sim).Single();
            sim.SetControlMode(hero, ControlMode.Auto);
            sim.Teleport(hero, PassageContent.Door);
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            sim.Tick(300);

            Assert.That(PlaceOf(sim, hero), Is.EqualTo(sim.GetLocation(Arena)));
        }

        private SimTestWorld NewSim(bool decisions = false)
        {
            return new SimTestWorld(_passages.Create(), decisions: decisions, enemyDecisions: false);
        }

        private void QueueUse(SimTestWorld sim, Entity character, string target)
        {
            sim.Queue(new UsePassageRequest { Group = GroupOf(sim, character), Passage = _passages.Find(sim, target) });
        }

        private void Use(SimTestWorld sim, Entity character, string target)
        {
            QueueUse(sim, character, target);
            sim.Tick();
        }

        private void Kill(SimTestWorld sim, Entity character)
        {
            sim.RequestDamage(character, 100_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.True, "precondition: dead");
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private Entity PlaceOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<Group>(GroupOf(sim, character)).Location;
        }
    }
}
