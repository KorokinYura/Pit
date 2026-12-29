using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// A skill's shot and an area cast at a target go on without it: whatever the target does during the cast, by hand and on
    /// autobattle. Shoot reaches 4 tiles and Blast 3; both land WindUp ticks after their start and cool down for the whole test.
    /// </summary>
    public sealed class LostTargetTests : AreaHitFixture
    {
        private const string Shoot = ShootContent.Shoot;
        private const string Blast = AreaContent.Blast;
        private const string Wider = "wider";
        private const int WindUp = 5;
        private const int Interval = 3;
        private const int Lethal = 1_000_000;
        private static readonly float2 Start = new float2(2.5f, 5.5f);
        private static readonly float2 There = new float2(5.5f, 5.5f);
        /// <summary>Where the target stands when it is lost: out of the reach of either skill.</summary>
        private static readonly float2 Last = new float2(8.5f, 7.5f);

        /// <summary>The shot flies to where the target last was, not to where the cast began, and hurts neither it nor its neighbour.</summary>
        [Test]
        public void Shot_TargetLostDuringCast_FliesToItsLastPlace([Values] bool isByHand, [Values] bool isDead)
        {
            using var sim = CastWorld(Casts());
            var hero = Caster(sim);
            var rats = Rats(sim, There, Last + new float2(0.7f, 0f));
            Begin(sim, hero, Shoot, rats[0], isByHand);

            LoseAt(sim, rats[0], Last, isDead);
            TickToImpact(sim, hero);

            var shot = sim.EntityManager.GetComponentData<Projectile>(sim.Projectiles().Single());
            Assert.That(shot.Target, Is.EqualTo(Entity.Null));
            Assert.That(math.distance(shot.TargetPlace, sim.ToWorld(Arena, Last)), Is.LessThan(0.01f));
            float nearest = NearestTo(sim, Last, 12);
            Assert.That(nearest, Is.LessThan(0.01f), "it gets there");
            Assert.That(sim.Projectiles(), Is.Empty, "and is gone");
            Assert.That(rats.Where(sim.EntityManager.Exists).Select(rat => Lost(sim, rat)), Is.All.Zero);
            Assert.That(IsCoolingDown(sim, hero, Shoot), Is.True, "spent");
        }

        [Test]
        public void Shot_TargetWalksOutOfRange_HitsIt([Values] bool isByHand)
        {
            using var sim = CastWorld(Casts());
            var hero = Caster(sim);
            var rat = Rats(sim, There)[0];
            Begin(sim, hero, Shoot, rat, isByHand);

            sim.Teleport(rat, Last);
            sim.Tick(WindUp + 10);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>A shot an upgrade makes burst, the only one that takes a named enemy by hand.</summary>
        [Test]
        public void BurstingShot_TargetLostDuringCast_BurstsAtItsLastPlace([Values] bool isByHand, [Values] bool isDead)
        {
            using var sim = CastWorld(Casts());
            var hero = Caster(sim);
            sim.SetKnownLevel(hero, Wider, 1);
            var rats = Rats(sim, There, Last + new float2(0.7f, 0f), There + new float2(0f, 0.9f));
            Begin(sim, hero, Shoot, rats[0], isByHand);

            LoseAt(sim, rats[0], Last, isDead);
            var areas = AreasOf(sim, WindUp + 12);

            Assert.That(areas, Has.Count.EqualTo(1));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, Last)), Is.LessThan(0.01f));
            Assert.That((Lost(sim, rats[1]), Lost(sim, rats[2])), Is.EqualTo((Damage, 0)));
        }

        [Test]
        public void Area_TargetLostDuringCast_FallsAtItsLastPlace([Values] bool isDead)
        {
            using var sim = CastWorld(Casts());
            var hero = Caster(sim);
            var rats = Rats(sim, There, Last + new float2(0.7f, 0f), There + new float2(0f, 0.9f));
            Begin(sim, hero, Blast, rats[0], isByHand: false);

            LoseAt(sim, rats[0], Last, isDead);
            var areas = AreasOf(sim, WindUp + 2);

            Assert.That(areas, Has.Count.EqualTo(1));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, Last)), Is.LessThan(0.01f));
            Assert.That((Lost(sim, rats[1]), Lost(sim, rats[2])), Is.EqualTo((Damage, 0)));
        }

        /// <summary>Seen though nobody is left there.</summary>
        [Test]
        public void Area_TargetLost_NobodyThere_StillFalls()
        {
            using var sim = CastWorld(Casts());
            var hero = Caster(sim);
            var rat = Rats(sim, There)[0];
            Begin(sim, hero, Blast, rat, isByHand: false);

            LoseAt(sim, rat, Last, isDead: true);

            Assert.That(AreasOf(sim, WindUp + 2), Has.Count.EqualTo(1));
        }

        [Test]
        public void Area_TargetWalksOutOfRange_FallsOnIt()
        {
            using var sim = CastWorld(Casts());
            var hero = Caster(sim);
            var rats = Rats(sim, There, Last + new float2(0.7f, 0f));
            Begin(sim, hero, Blast, rats[0], isByHand: false);

            sim.Teleport(rats[0], Last);
            sim.Tick(WindUp + 1);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
        }

        /// <summary>
        /// A character that falls and is raised by a Rejoin before anyone sees it dead, or is recalled and sent in again, is alive
        /// here at the impact; the cast was at its last life.
        /// </summary>
        [Test]
        public void TargetBackDuringCast_LeftAlone([Values(Shoot, Blast)] string skill, [Values] bool isRecalled)
        {
            using var sim = NewSim(Casts());
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            sim.SendGroup(sim.CreateGroup(other), Arena);
            sim.Teleport(other, new float2(9.5f, 1.5f));
            sim.Teleport(hero, There);
            var rat = Rats(sim, Start)[0];
            Use(sim, rat, skill, hero);

            if (isRecalled)
            {
                sim.Recall(group);
                sim.SendGroup(group, Arena);
            }
            else
            {
                sim.RequestDamage(hero, Lethal);
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
                sim.Rejoin(group);
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(rat), Is.True, "precondition: still casting");
            Assert.That(math.distance(sim.LocalPosition(hero), There), Is.GreaterThan(3f), "precondition: back at the entry");
            var swing = sim.EntityManager.GetComponentData<Swing>(rat);
            Assert.That(swing.Target, Is.EqualTo(Entity.Null), "lost for good");
            Assert.That(math.distance(swing.Aim.Place, sim.ToWorld(Arena, There)), Is.LessThan(0.01f));
            sim.Tick(15);

            Assert.That(Lost(sim, hero), Is.Zero);
        }

        /// <summary>The second arrow of two is lost with the target, the first one still flies to where it was.</summary>
        [Test]
        public void DoubleShot_TargetDiesBetween_RestLost([Values] bool isByHand)
        {
            using var sim = CastWorld(Twice(Shoot));
            var hero = Caster(sim);
            var rat = Rats(sim, There)[0];
            Begin(sim, hero, Shoot, rat, isByHand);
            TickToImpact(sim, hero);
            Assert.That(sim.Projectiles(), Has.Length.EqualTo(1), "precondition: the first left");

            sim.RequestDamage(rat, Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: dead");
            var launched = Launches(sim, Interval + 10);

            Assert.That(launched, Has.Count.EqualTo(1));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        /// <summary>Lost before the first hit: that one leaves, and it is the only one.</summary>
        [Test]
        public void DoubleShot_TargetDiesDuringCast_OneShot([Values] bool isByHand)
        {
            using var sim = CastWorld(Twice(Shoot));
            var hero = Caster(sim);
            var rat = Rats(sim, There)[0];
            Begin(sim, hero, Shoot, rat, isByHand);

            LoseAt(sim, rat, Last, isDead: true);

            Assert.That(Launches(sim, WindUp + Interval + 10), Has.Count.EqualTo(1));
        }

        [Test]
        public void DoubleShot_TargetWalksOutOfRange_BothHit([Values] bool isByHand)
        {
            using var sim = CastWorld(Twice(Shoot));
            var hero = Caster(sim);
            var rat = Rats(sim, There)[0];
            Begin(sim, hero, Shoot, rat, isByHand);

            sim.Teleport(rat, Last);
            sim.Tick(WindUp + Interval + 12);

            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage));
        }

        /// <summary>Only its first hit falls on a target out of range; the second is asked for its range as every later hit.</summary>
        [Test]
        public void DoubleArea_TargetWalksOutOfRange_FirstOnly()
        {
            using var sim = CastWorld(Twice(Blast));
            var hero = Caster(sim);
            var rat = Rats(sim, There)[0];
            Begin(sim, hero, Blast, rat, isByHand: false);

            sim.Teleport(rat, Last);
            sim.Tick(WindUp + 2 * Interval);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>A blow at one enemy, no shot and no area, is still asked for its range.</summary>
        [Test]
        public void Blow_TargetWalksOutOfRange_Wasted()
        {
            var content = Casts();
            Skill(content, Blast).AreaRadius = 0f;
            using var sim = CastWorld(content);
            var hero = Caster(sim);
            var rat = Rats(sim, There)[0];
            Begin(sim, hero, Blast, rat, isByHand: false);

            sim.Teleport(rat, Last);
            sim.Tick(WindUp + 1);

            Assert.That(Lost(sim, rat), Is.Zero);
        }

        /// <summary>A basic attack that shoots needs its target alive and in range when the arrow leaves.</summary>
        [Test]
        public void BasicShot_TargetLostDuringDraw_NothingLeaves([Values("dies", "elsewhere", "walks off")] string loss)
        {
            using var sim = NewSim(new BowContent().Add(AreaSkills()));
            var hero = Hero(sim);
            sim.Teleport(hero, Start);
            var rat = Rats(sim, There)[0];
            Use(sim, hero, BowContent.Shot, rat);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it draws");

            if (loss == "walks off")
            {
                sim.Teleport(rat, new float2(9.5f, 9.5f));
            }
            else
            {
                LoseAt(sim, rat, There, isDead: loss == "dies");
            }

            Assert.That(Launches(sim, 15), Is.Empty);
        }

        private ContentDefinitions Casts()
        {
            var content = new ShootContent().Add(AreaSkills(), range: 4f);
            foreach (string key in new[] { Shoot, Blast })
            {
                (Skill(content, key).ImpactTicks, Skill(content, key).CooldownTicks) = (WindUp, 1000);
            }

            content.Skills.Add(new SkillDefinition { Key = Wider, IsPassive = true, UpgradedSkill = Shoot, ExtraAreaRadius = 1f });
            return content;
        }

        private ContentDefinitions Twice(string key)
        {
            var content = Casts();
            (Skill(content, key).HitCount, Skill(content, key).HitIntervalTicks) = (2, Interval);
            return content;
        }

        /// <summary>A world where characters decide and enemies don't.</summary>
        private SimTestWorld CastWorld(ContentDefinitions content)
        {
            return new SimTestWorld(content, enemyDecisions: false);
        }

        /// <summary>A warrior at Start in the watched group, on manual control and with its auto-attack off.</summary>
        private Entity Caster(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetAutoAttack(hero, false);
            sim.SetControlMode(hero, ControlMode.Manual);
            var group = sim.CreateGroup(hero);
            sim.Observe(group);
            sim.SendGroup(group, Arena);
            sim.Teleport(hero, Start);
            return hero;
        }

        /// <summary>The hero begins to cast at this enemy: the player points at it, or autobattle picks it as the nearest.</summary>
        private void Begin(SimTestWorld sim, Entity hero, string skill, Entity target, bool isByHand)
        {
            sim.SetKnownLevel(hero, skill, 1);
            sim.PutOnBar(hero, 0, skill, isLooped: true);
            sim.Tick();
            if (isByHand)
            {
                sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 0, SkillId = new ContentId(skill), Aim = new SkillAim { Kind = AimKind.Unit, Unit = target } });
            }
            else
            {
                sim.SetControlMode(hero, ControlMode.Auto);
            }

            for (int i = 0; i < 5 && !sim.EntityManager.IsComponentEnabled<Swing>(hero); i++)
            {
                sim.Tick();
            }

            var swing = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That((swing.SkillId, swing.Target, swing.ImpactTick), Is.EqualTo((new ContentId(skill), target, swing.StartTick + WindUp)), $"precondition: it casts; refusals: {string.Join(" ", sim.RejectionReasons())}");
            Assert.That(swing.Aim.Kind, Is.EqualTo(isByHand ? AimKind.Unit : AimKind.None), "precondition: who pointed");
        }

        /// <summary>The unit goes to the place, is seen there for a tick and then dies or lives on in another location.</summary>
        private void LoseAt(SimTestWorld sim, Entity unit, float2 place, bool isDead)
        {
            sim.Teleport(unit, place);
            sim.Tick();
            if (isDead)
            {
                sim.RequestDamage(unit, Lethal);
                sim.Tick();
                Assert.That(sim.EntityManager.Exists(unit), Is.False, "precondition: dead");
                return;
            }

            var cellar = sim.EntityManager.GetComponentData<Location>(sim.GetLocation("cellar"));
            sim.EntityManager.SetSharedComponent(unit, new LocationId { Index = cellar.Index });
        }

        /// <summary>Runs the tick the next hit lands in.</summary>
        private void TickToImpact(SimTestWorld sim, Entity hero)
        {
            uint impact = sim.EntityManager.GetComponentData<Swing>(hero).ImpactTick;
            Assert.That(impact, Is.GreaterThan(sim.CurrentTick), "precondition: still to come");
            sim.Tick((int)(impact - sim.CurrentTick));
        }

        /// <summary>How near to the place the only shot in flight comes within so many ticks.</summary>
        private float NearestTo(SimTestWorld sim, float2 place, int ticks)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < ticks; i++)
            {
                foreach (var shot in sim.Projectiles())
                {
                    nearest = math.min(nearest, math.distance(sim.LocalPosition(shot), place));
                }

                sim.Tick();
            }

            return nearest;
        }

        private List<AreaHitEvent> AreasOf(SimTestWorld sim, int ticks)
        {
            var areas = new List<AreaHitEvent>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                areas.AddRange(Areas(sim));
            }

            return areas;
        }

        /// <summary>The ticks of the launches of every shot in flight now or within so many ticks.</summary>
        private SortedSet<uint> Launches(SimTestWorld sim, int ticks)
        {
            var launches = new SortedSet<uint>();
            for (int i = 0; i <= ticks; i++)
            {
                launches.UnionWith(sim.Projectiles().Select(shot => sim.EntityManager.GetComponentData<Projectile>(shot).LaunchTick));
                sim.Tick();
            }

            return launches;
        }
    }
}
