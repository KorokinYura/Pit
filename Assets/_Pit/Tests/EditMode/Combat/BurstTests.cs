using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// Shots that burst (Plan 06 M6): shoot (ShootContent) with an area of 1 tile hits every enemy whose center is within 1.3
    /// of the middle of its burst. It flies 1.2 tiles a tick, so from Start it lands at There, 4 tiles away, 4 ticks after it
    /// left.
    /// </summary>
    public sealed class BurstTests : AreaHitFixture
    {
        private const string Shoot = ShootContent.Shoot;
        private const float Radius = 1f;
        private const int FlightTicks = 4;
        private const int Lethal = 1_000_000;
        /// <summary>A rat's hit on a warrior: attack 6 against defense 300.</summary>
        private const int RatDamage = 2;
        private static readonly float2 Start = new float2(2.5f, 5.5f);
        private static readonly float2 There = new float2(6.5f, 5.5f);

        [Test]
        public void HitsEveryoneAroundTarget()
        {
            using var sim = NewSim(BurstingShots());
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f), There + new float2(0f, -1.4f), Start + new float2(2f, 0f));

            Use(sim, hero, Shoot, rats[0]);
            TickUntilBurst(sim);

            AssertArea(sim, hero, Shoot, rats[0]);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage, 0, 0 }), "the last one stands under its way");
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        [Test]
        public void NothingBeforeArrival()
        {
            using var sim = NewSim(BurstingShots());
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f), Start + new float2(0f, 1.2f));

            Use(sim, hero, Shoot, rats[0]);
            for (int i = 0; i < FlightTicks; i++)
            {
                Assert.That(Areas(sim), Is.Empty, $"{i} ticks after it left");
                Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.Zero, $"{i} ticks after it left");
                sim.Tick();
            }

            Assert.That(Areas(sim), Has.Length.EqualTo(1));
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage, 0 }));
        }

        /// <summary>The target moved after the launch: it is the last place it was seen at that counts, not the first.</summary>
        [Test]
        public void TargetDies_BurstsWhereItLastWas()
        {
            using var sim = NewSim(BurstingShots());
            var hero = Shooter(sim);
            var last = There + new float2(0f, 2f);
            var rats = Rats(sim, There, last + new float2(0f, 1.2f), There + new float2(0f, -1.2f));

            Use(sim, hero, Shoot, rats[0]);
            sim.Teleport(rats[0], last);
            sim.RequestDamage(rats[0], Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rats[0]), Is.False, "precondition: dead");
            TickUntilBurst(sim);

            AssertBurstAt(sim, hero, last);
            Assert.That((Lost(sim, rats[1]), Lost(sim, rats[2])), Is.EqualTo((Damage, 0)));
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        /// <summary>At 100 tiles a second the first step is the last one, and the target dies during it.</summary>
        [Test]
        public void TargetDiesDuringLastStep_BurstsWhereItLastWas()
        {
            var content = BurstingShots();
            Skill(content, Shoot).ProjectileSpeed = 100f;
            using var sim = NewSim(content);
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f));
            sim.Tick();

            sim.OrderSkill(hero, Shoot, rats[0]);
            sim.RequestDamage(rats[0], Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rats[0]), Is.False, "precondition: dead");
            Assert.That(Areas(sim), Is.Empty, "precondition: in the air");
            sim.Tick();

            AssertBurstAt(sim, hero, There);
            Assert.That(Lost(sim, rats[1]), Is.EqualTo(Damage));
        }

        /// <summary>Sent back while the shot still flies, the target is alive in the location again; the shot has let it go.</summary>
        [Test]
        public void TargetRecalled_BurstsWhereItLastWas()
        {
            using var sim = NewSim(BurstingShots());
            var target = sim.Hire("target", "warrior");
            var other = sim.Hire("other", "warrior");
            var group = sim.CreateGroup(target);
            sim.SendGroup(group, Arena);
            sim.SendGroup(sim.CreateGroup(other), Arena);
            sim.Teleport(target, There);
            sim.Teleport(other, There + new float2(0f, 1.2f));
            var rat = Rats(sim, Start)[0];

            Use(sim, rat, Shoot, target);
            sim.Recall(group);
            sim.SendGroup(group, Arena);
            Assert.That(Areas(sim), Is.Empty, "precondition: in the air");
            Assert.That(math.distance(sim.LocalPosition(target), There), Is.GreaterThan(3f), "precondition: back at the entry");
            TickUntilBurst(sim);

            AssertBurstAt(sim, rat, There);
            Assert.That((Lost(sim, target), Lost(sim, other)), Is.EqualTo((0, RatDamage)));
        }

        /// <summary>
        /// A lost target that stands at the place again is hurt as anyone there. It stands on the very middle of the burst, so
        /// there is no way from it: the hit goes the way of the flight.
        /// </summary>
        [Test]
        public void TargetBackAtThePlace_HitLikeAnyone()
        {
            using var sim = NewSim(BurstingShots());
            var target = sim.Hire("target", "warrior");
            var group = sim.CreateGroup(target);
            sim.SendGroup(group, Arena);
            sim.Teleport(target, There);
            var rat = Rats(sim, Start)[0];

            Use(sim, rat, Shoot, target);
            sim.Recall(group);
            sim.SendGroup(group, Arena);
            sim.Teleport(target, There);
            Assert.That(Areas(sim), Is.Empty, "precondition: in the air");
            Assert.That(sim.EntityManager.GetComponentData<Projectile>(sim.Projectiles().Single()).Target, Is.EqualTo(Entity.Null), "precondition: it is lost");
            TickUntilBurst(sim);

            Assert.That(Lost(sim, target), Is.EqualTo(RatDamage));
            AssertWay(Hits(sim), target, new float2(1f, 0f), "the flight's");
        }

        /// <summary>It falls and a Rejoin raises it before the flight looks again, so it is never seen dead.</summary>
        [Test]
        public void TargetRaisedSince_NotFollowed()
        {
            using var sim = NewSim(BurstingShots());
            var target = sim.Hire("target", "warrior");
            var other = sim.Hire("other", "warrior");
            var group = sim.CreateGroup(target, other);
            sim.SendGroup(group, Arena);
            sim.Teleport(target, There);
            sim.Teleport(other, There + new float2(0f, 1.2f));
            var rat = Rats(sim, Start)[0];

            Use(sim, rat, Shoot, target);
            sim.RequestDamage(target, Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(target), Is.True, "precondition: fell");
            sim.Rejoin(group);
            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(target), Is.False, "precondition: back in the tick after");
            Assert.That(math.distance(sim.LocalPosition(target), There), Is.GreaterThan(3f), "precondition: at the entry");
            TickUntilBurst(sim);

            AssertBurstAt(sim, rat, There);
            Assert.That((Lost(sim, target), Lost(sim, other)), Is.EqualTo((0, RatDamage)));
        }

        [Test]
        public void LostTarget_NobodyThere_NoHit_EventStill()
        {
            using var sim = NewSim(BurstingShots());
            var hero = Shooter(sim);
            var rat = Rats(sim, There)[0];

            Use(sim, hero, Shoot, rat);
            sim.RequestDamage(rat, Lethal);
            sim.Tick();
            TickUntilBurst(sim);

            AssertBurstAt(sim, hero, There);
            Assert.That(Hits(sim), Is.Empty);
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        [Test]
        public void NoArea_TargetDies_StillGone()
        {
            var content = BurstingShots();
            Skill(content, Shoot).AreaRadius = 0f;
            using var sim = NewSim(content);
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(0f, 1f));

            Use(sim, hero, Shoot, rats[0]);
            Assert.That(sim.Projectiles(), Has.Length.EqualTo(1), "precondition: in the air");
            sim.RequestDamage(rats[0], Lethal);
            sim.Tick(2);

            Assert.That(sim.Projectiles(), Is.Empty);
            for (int i = 0; i < FlightTicks; i++)
            {
                Assert.That(Areas(sim), Is.Empty);
                sim.Tick();
            }

            Assert.That(Lost(sim, rats[1]), Is.Zero);
        }

        [Test]
        public void ShooterAlive_EveryKillCredited()
        {
            using var sim = NewSim(BurstingShots(ratHealth: Damage));
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f));

            Use(sim, hero, Shoot, rats[0]);
            TickUntilBurst(sim);

            Assert.That(rats.Select(rat => sim.EntityManager.Exists(rat)), Is.All.False, "both died");
            Assert.That(Events<UnitDiedEvent>(sim).Select(death => death.Killer), Is.EqualTo(new[] { hero, hero }));
        }

        [Test]
        public void ShooterDead_StillHurtsEnemiesOnly_NoReward()
        {
            using var sim = NewSim(BurstingShots(ratHealth: Damage));
            var hero = sim.Hire("hero", "warrior");
            var friend = sim.Hire("friend", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, friend), Arena);
            sim.Teleport(hero, Start);
            sim.Teleport(friend, There + new float2(0f, 1.2f));
            var rats = Rats(sim, There, There + new float2(0f, -1.2f));

            Use(sim, hero, Shoot, rats[0]);
            sim.RequestDamage(hero, Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: the shooter fell");
            TickUntilBurst(sim);

            AssertBurstAt(sim, hero, There);
            Assert.That(rats.Select(rat => sim.EntityManager.Exists(rat)), Is.All.False, "both died");
            Assert.That(Lost(sim, friend), Is.Zero);
            Assert.That(sim.Gold, Is.Zero);
            Assert.That(new[] { hero, friend }.Select(character => sim.EntityManager.GetComponentData<Character>(character).Xp), Is.All.Zero);
        }

        /// <summary>An enemy is destroyed by its death, so nothing but the shot itself knows whose side it is on.</summary>
        [Test]
        public void ShooterDestroyed_StillHurtsEnemiesOnly()
        {
            using var sim = NewSim(BurstingShots());
            var hero = Hero(sim);
            sim.Teleport(hero, There);
            var rats = Rats(sim, Start, There + new float2(0f, 1.2f));

            Use(sim, rats[0], Shoot, hero);
            sim.RequestDamage(rats[0], Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rats[0]), Is.False, "precondition: the shooter is gone");
            TickUntilBurst(sim);

            Assert.That((Lost(sim, hero), Lost(sim, rats[1])), Is.EqualTo((RatDamage, 0)));
        }

        /// <summary>The rolls go by the shots' order and each burst's nearest first, whatever the shots' places in memory.</summary>
        [Test]
        public void TwoBurstsSameTick_Deterministic()
        {
            var hits = TwoBursts(isShuffled: false);

            Assert.That(hits.Select(hit => hit.Amount).Distinct().Count(), Is.GreaterThan(1), "precondition: the rolls differ, so their order shows");
            Assert.That(TwoBursts(isShuffled: false), Is.EqualTo(hits));
            Assert.That(TwoBursts(isShuffled: true), Is.EqualTo(hits));
        }

        [Test]
        public void ShotWay_AwayFromCenter()
        {
            using var sim = NewSim(BurstingShots());
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f), There + new float2(-1.2f, 0f));

            Use(sim, hero, Shoot, rats[0]);
            TickUntilBurst(sim);

            var hits = Hits(sim);
            Assert.That(hits, Has.Length.EqualTo(3));
            Assert.That(hits.Select(hit => hit.IsShot), Is.All.True);
            AssertWay(hits, rats[0], new float2(1f, 0f), "the target's own is the flight's");
            AssertWay(hits, rats[1], new float2(0f, 1f), "beside it");
            AssertWay(hits, rats[2], new float2(-1f, 0f), "before it, back toward the shooter");
        }

        [Test]
        public void AreaOutsideShooterRange_StillHit()
        {
            var content = BurstingShots();
            Skill(content, Shoot).Range = 3.5f;
            using var sim = NewSim(content);
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(1.2f, 0f));

            Use(sim, hero, Shoot, rats[1]);
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange), "precondition: the neighbour is out of range");
            Use(sim, hero, Shoot, rats[0]);
            TickUntilBurst(sim);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
        }

        /// <summary>A big body whose edge lies over the target's center measures nearer than the target itself.</summary>
        [Test]
        public void MaxTargets_KeepsTheTargetItself()
        {
            var content = BurstingShots();
            Skill(content, Shoot).MaxTargets = 1;
            using var sim = NewSim(content);
            var hero = Shooter(sim);
            var rats = Rats(sim, There + new float2(0f, 1f), There);
            sim.EntityManager.SetComponentData(rats[0], new BodyRadius { Value = 2f });

            Use(sim, hero, Shoot, rats[1]);
            TickUntilBurst(sim);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage }));
        }

        /// <summary>The area is the shot's own, taken when it left, not the skill's when it lands.</summary>
        [Test]
        public void AreaRadius_IsTheShots()
        {
            using var sim = NewSim(BurstingShots());
            var hero = Shooter(sim);
            var rats = Rats(sim, There, There + new float2(0f, 2f));

            Use(sim, hero, Shoot, rats[0]);
            var shot = sim.Projectiles().Single();
            var flying = sim.EntityManager.GetComponentData<Projectile>(shot);
            Assert.That(flying.AreaRadius, Is.EqualTo(Radius), "precondition: the skill's at the launch");
            flying.AreaRadius = 2f;
            sim.EntityManager.SetComponentData(shot, flying);
            TickUntilBurst(sim);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
        }

        /// <summary>The hits of two shots of two heroes that burst in one tick, each among two rats, with damage that rolls.</summary>
        private (int Amount, bool IsCritical, float2 Position)[] TwoBursts(bool isShuffled)
        {
            using var sim = NewRollingSim(BurstingShots());
            var heroes = new[] { sim.Hire("first", "warrior"), sim.Hire("second", "warrior") };
            sim.SendGroup(sim.CreateGroup(heroes), Arena);
            var offset = new float2(0f, 2f);
            sim.Teleport(heroes[0], Start - offset);
            sim.Teleport(heroes[1], Start + offset);
            var rats = Rats(sim, There - offset, There - offset + new float2(1f, 0f), There + offset, There + offset + new float2(1f, 0f));
            sim.Tick();

            sim.OrderSkill(heroes[0], Shoot, rats[0]);
            sim.OrderSkill(heroes[1], Shoot, rats[2]);
            sim.Tick();
            if (isShuffled)
            {
                // The copies go last in the chunk, and a destroyed entity's place is filled by the last one.
                var original = sim.Projectiles();
                sim.EntityManager.Instantiate(original[0]);
                sim.EntityManager.Instantiate(original[1]);
                sim.EntityManager.DestroyEntity(original[0]);
                sim.EntityManager.DestroyEntity(original[1]);
            }

            var order = isShuffled ? new[] { heroes[1], heroes[0] } : heroes;
            Assert.That(sim.Projectiles().Select(shot => sim.EntityManager.GetComponentData<Projectile>(shot).Source), Is.EqualTo(order), "precondition: the order in the chunk");
            TickUntilBurst(sim);

            Assert.That(Areas(sim), Has.Length.EqualTo(2), "precondition: both burst in one tick");
            var hits = Hits(sim);
            Assert.That(hits, Has.Length.EqualTo(4), "precondition: each hit two");
            return hits.Select(hit => (hit.Amount, hit.IsCritical, hit.Position)).ToArray();
        }

        /// <summary>The area skills and shoot, which bursts.</summary>
        private ContentDefinitions BurstingShots(int ratHealth = 100_000)
        {
            var content = new ShootContent().Add(AreaSkills(ratHealth));
            Skill(content, Shoot).AreaRadius = Radius;
            return content;
        }

        /// <summary>A warrior alone in the arena, at Start.</summary>
        private Entity Shooter(SimTestWorld sim)
        {
            var hero = Hero(sim);
            sim.Teleport(hero, Start);
            return hero;
        }

        private void TickUntilBurst(SimTestWorld sim)
        {
            for (int i = 0; i < 2 * FlightTicks && Areas(sim).Length == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(Areas(sim), Is.Not.Empty, "it burst");
        }

        /// <summary>One shot burst in this tick, with its middle at this place of the arena.</summary>
        private void AssertBurstAt(SimTestWorld sim, Entity source, float2 place)
        {
            var areas = Areas(sim);
            Assert.That(areas, Has.Length.EqualTo(1));
            int arena = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Arena)).Index;
            Assert.That((areas[0].Source, areas[0].SkillId, areas[0].LocationIndex), Is.EqualTo((source, new ContentId(Shoot), arena)));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, place)), Is.LessThan(0.01f), $"its middle: {areas[0].Position}");
            Assert.That((areas[0].Direction, areas[0].IsShot), Is.EqualTo((float2.zero, true)));
        }

        private void AssertWay(HitEvent[] hits, Entity target, float2 way, string because)
        {
            var hit = hits.Single(landed => landed.Target == target);
            Assert.That(math.distance(hit.ShotWay, way), Is.LessThan(1e-3f), $"{because}: {hit.ShotWay}");
        }
    }
}
