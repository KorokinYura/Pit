using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Effects;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy's skill that picks the farthest (SkillAsset.PicksFarthest): whom the leaper's jump, of 2 to 8 tiles, is at, and that
    /// its ordinary target stays the nearest. It stands at the left of the field's middle row, the heroes to its right; they decide
    /// nothing unless a test says so. Every body is 0.3 in radius.
    /// </summary>
    public sealed class FarthestTargetTests : ControlFixture
    {
        private const string Field = "field";
        private const float BodySize = 0.3f;
        /// <summary>More than any jump of these tests takes, with its blow.</summary>
        private const int LongEnough = 15;
        private readonly float2 _home = new float2(3.5f, 10.5f);

        [Test]
        public void FarthestOfThree_Jumped_TheNearestStaysItsTarget()
        {
            using var sim = LeaperSim();
            var (leaper, heroes) = LeaperAnd(sim, Ahead(3f, 2f), Ahead(7f, -1f), Ahead(5f, 0f));

            sim.Tick();

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[1]));
            Assert.That(TargetOf(sim, leaper), Is.EqualTo(heroes[0]));
            TickWhileJumping(sim, leaper);
            sim.Tick(PackContent.LeapImpactTicks);
            Assert.That(heroes.Select(hero => LostHundredths(sim, hero) > 0), Is.EqualTo(new[] { false, true, false }), "the blow");
        }

        [Test]
        public void EquallyFar_TheLowerId([Values] bool isFirstAbove)
        {
            using var sim = LeaperSim();
            float side = isFirstAbove ? 3f : -3f;
            var (leaper, heroes) = LeaperAnd(sim, Ahead(6f, side), Ahead(6f, -side), Ahead(3f, 0f));

            sim.Tick();

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[0]));
        }

        /// <summary>The way must fit its body; a wall right before the farthest leaves it out.</summary>
        [Test]
        public void BehindAWall_LeftOut()
        {
            var content = Leapers();
            content.Locations.Find(location => location.Key == Field).BlockedCells.Add(new int2(9, 10));
            using var sim = LeaperSim(content);
            var (leaper, heroes) = LeaperAnd(sim, Ahead(8f, 0f), Ahead(5f, 3f), Ahead(3f, -3f));

            sim.Tick();

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[1]));
        }

        [Test]
        public void OutOfRange_LeftOut()
        {
            using var sim = LeaperSim();
            var (leaper, heroes) = LeaperAnd(sim, Ahead(PackContent.LeapRange + 2f * BodySize + 0.1f, 0f), Ahead(5f, 3f));

            sim.Tick();

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[1]));
        }

        [Test]
        public void OutsideItsTerritory_LeftOut()
        {
            var content = Leapers();
            var kind = content.Enemies.Find(enemy => enemy.Key == PackContent.Leaper);
            (kind.AggroRange, kind.LeashRange) = (5f, 6f);
            using var sim = LeaperSim(content);
            var (leaper, heroes) = LeaperAnd(sim, Ahead(6.1f, 0f), Ahead(4f, 2f));

            sim.Tick();

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[1]));
        }

        [Test]
        public void AllNearerThanItsMinimum_Bites()
        {
            using var sim = LeaperSim();
            var (leaper, heroes) = LeaperAnd(sim, Ahead(1f, 0f), Ahead(2f, 1f));

            for (int tick = 0; tick < 2 * LongEnough; tick++)
            {
                sim.Tick();
                Assert.That(JumpedBy(sim, leaper), Is.EqualTo(Entity.Null), $"tick {tick}");
            }

            Assert.That(LostHundredths(sim, heroes[0]), Is.Positive);
        }

        /// <summary>Its ordinary target stands too near for the skill, which is no reason not to use it on another.</summary>
        [Test]
        public void TargetBesideIt_JumpsAtAnother()
        {
            using var sim = LeaperSim();
            var (leaper, heroes) = LeaperAnd(sim, Ahead(1f, 0f), Ahead(5f, 2f));

            sim.Tick();

            Assert.That((TargetOf(sim, leaper), JumpedBy(sim, leaper)), Is.EqualTo((heroes[0], heroes[1])));
        }

        [Test]
        public void OnCooldown_FightsItsTarget()
        {
            using var sim = LeaperSim();
            var (leaper, heroes) = LeaperAnd(sim, Ahead(6f, 0f), Ahead(3f, 3f));
            sim.Tick();
            uint ready = sim.CurrentTick + PackContent.LeapCooldown;
            TickWhileJumping(sim, leaper);

            while (sim.CurrentTick + 1 < ready)
            {
                sim.Tick();
                Assert.That(JumpedBy(sim, leaper), Is.EqualTo(Entity.Null), $"{ready - sim.CurrentTick} ticks before it is ready");
            }

            Assert.That(LostHundredths(sim, heroes[0]), Is.GreaterThan(0), "it bites whom it landed beside");
            sim.Tick();
            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[1]));
        }

        [Test]
        public void Taunted_JumpsAtTheTaunter()
        {
            using var sim = LeaperSim();
            var (leaper, heroes) = LeaperAnd(sim, Ahead(7f, 0f), Ahead(4f, 3f));
            Taunt(sim, leaper, heroes[1]);

            sim.Tick();

            Assert.That((TargetOf(sim, leaper), JumpedBy(sim, leaper)), Is.EqualTo((heroes[1], heroes[1])));
        }

        /// <summary>A taunter it can't jump at, too near or behind a wall, keeps the jump for itself: nobody else is jumped at.</summary>
        [Test]
        public void TauntedByOneItCantJumpAt_DoesntJump([Values] bool isBehindWall)
        {
            var content = Leapers();
            if (isBehindWall)
            {
                content.Locations.Find(location => location.Key == Field).BlockedCells.AddRange(Enumerable.Range(0, 20).Select(y => new int2(7, y)));
            }

            using var sim = LeaperSim(content);
            var (leaper, heroes) = LeaperAnd(sim, isBehindWall ? Ahead(6f, 0f) : Ahead(1f, 0f), Ahead(3f, 3f));
            Taunt(sim, leaper, heroes[0]);

            for (int tick = 0; tick < LongEnough; tick++)
            {
                sim.Tick();
                Assert.That(JumpedBy(sim, leaper), Is.EqualTo(Entity.Null), $"tick {tick}");
            }

            Assert.That(TargetOf(sim, leaper), Is.EqualTo(heroes[isBehindWall ? 1 : 0]), "whom it fights meanwhile");
        }

        /// <summary>The one enemy that hits from beyond a character's search distance stands beside it then, so it answers.</summary>
        [Test]
        public void FromBeyondASearchDistance_IsAnswered()
        {
            using var sim = new SimTestWorld(Leapers());
            var hero = Heroes(sim, Ahead(7f + 2f * BodySize, 0f)).Single();
            sim.SetSearchRadius(hero, 5f);
            sim.Tick(10);
            Assert.That(math.distance(sim.LocalPosition(hero), _home), Is.GreaterThan(7f), "precondition: it waits");
            var leaper = sim.SpawnEnemy(PackContent.Leaper, Field, _home);

            sim.Tick();

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(hero));
            sim.Tick(2 * LongEnough);
            Assert.That(LostHundredths(sim, hero), Is.Positive);
            Assert.That(LostHundredths(sim, leaper), Is.Positive);
        }

        /// <summary>In the tick the jump is chosen and starts in, whom it is at falls or the group is called home.</summary>
        [Test]
        public void TargetGoneAsItStarts_NoBlow([Values] bool isRecalled)
        {
            using var sim = LeaperSim();
            var (leaper, heroes) = LeaperAnd(sim, Ahead(7f, 0f), Ahead(3f, 3f));
            if (isRecalled)
            {
                sim.Tick();
                Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[0]), "precondition");
                sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group);
            }
            else
            {
                sim.RequestDamage(heroes[0], 1_000_000);
                sim.Tick();
                Assert.That(JumpedBy(sim, leaper), Is.EqualTo(heroes[0]), "precondition: it was chosen alive");
                sim.Tick();
            }

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(Entity.Null));
            for (int tick = 0; tick < LongEnough; tick++)
            {
                Assert.That(Hits(sim).Any(hit => hit.SkillId == new ContentId(PackContent.Leap)), Is.False, $"tick {tick}");
                Assert.That(TargetOf(sim, leaper), Is.EqualTo(isRecalled ? Entity.Null : heroes[1]), $"tick {tick}");
                sim.Tick();
            }
        }

        /// <summary>In hundredths: a blow of its may take a part of a point.</summary>
        private int LostHundredths(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp - sim.EntityManager.HealthInHundredths(unit);
        }

        private ContentDefinitions Leapers()
        {
            var content = new PackContent().AddLeaper(new TauntContent().Add(StunningContent()));
            content.Locations.Find(location => location.Key == Field).SpawnZones.Clear();
            return content;
        }

        /// <summary>A world in which only the enemies decide.</summary>
        private SimTestWorld LeaperSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content ?? Leapers());
            try
            {
                sim.DisableSystem<CharacterDecisionSystem>();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        private float2 Ahead(float x, float y)
        {
            return _home + new float2(x, y);
        }

        /// <summary>One group in the field, each of it at its place, seen by the sensors.</summary>
        private Entity[] Heroes(SimTestWorld sim, params float2[] places)
        {
            var heroes = places.Select((_, index) => sim.Hire($"hero{index}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Field);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], places[i]);
            }

            sim.Tick();
            return heroes;
        }

        /// <summary>The heroes at their places and a leaper that decides for the first time in the next tick.</summary>
        private (Entity Leaper, Entity[] Heroes) LeaperAnd(SimTestWorld sim, params float2[] places)
        {
            var heroes = Heroes(sim, places);
            return (sim.SpawnEnemy(PackContent.Leaper, Field, _home), heroes);
        }

        /// <summary>The taunt is on it when it first decides.</summary>
        private void Taunt(SimTestWorld sim, Entity leaper, Entity taunter)
        {
            sim.DisableSystem<EnemyDecisionSystem>();
            Land(sim, leaper, TauntContent.Taunted, taunter);
            sim.EnableSystem<EnemyDecisionSystem>();
        }

        /// <summary>Whom it is jumping at now; Entity.Null when it isn't.</summary>
        private Entity JumpedBy(SimTestWorld sim, Entity leaper)
        {
            return sim.EntityManager.IsComponentEnabled<Charge>(leaper) ? sim.EntityManager.GetComponentData<Charge>(leaper).Target : Entity.Null;
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private void TickWhileJumping(SimTestWorld sim, Entity leaper)
        {
            for (int tick = 0; tick < LongEnough && JumpedBy(sim, leaper) != Entity.Null; tick++)
            {
                sim.Tick();
            }

            Assert.That(JumpedBy(sim, leaper), Is.EqualTo(Entity.Null), "precondition: it arrived");
        }
    }
}
