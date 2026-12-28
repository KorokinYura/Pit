#nullable enable
using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy with a bow that can reach its target from its own side of a stream goes to the nearest place it can do so from (Stands),
    /// as a character on autobattle does (<see cref="StandAutobattleTests"/>), and its chases (ChaseMemory) stay what they were. The
    /// bandit archer has the shipped one's body, sight and reach: it sees 6 tiles and shoots 5, edge to edge. The heroes decide nothing,
    /// and nobody dies.
    /// </summary>
    public sealed class StandEnemyTests : StandFixture
    {
        private const string BanditArcher = "bandit_archer";
        private const string BanditShot = "bandit_shot";
        private const float ShotRange = 5f;
        private const float Sight = 6f;
        private const float SeesAll = 100f;
        private const float SeesNobody = 0.01f;
        private const int LongEnough = 400;
        /// <summary>By the water on the far bank: in reach from the own shore.</summary>
        private static readonly float2 HeroAcross = new float2(11.5f, 10.5f);
        /// <summary>From here the hero there is in sight and out of reach.</summary>
        private static readonly float2 BackFromTheShore = new float2(4.9f, 10.5f);

        [Test]
        public void AcrossTheStream_StepsToTheShore_Shoots()
        {
            using var sim = NewSim(WithArchers(WithStream()));
            var hero = Heroes(sim, HeroAcross)[0];
            var archer = Archer(sim, BackFromTheShore);

            float walked = WalkUntilShot(sim, archer, out int ticks);

            TestContext.WriteLine($"it shoots from {sim.LocalPosition(archer)} after {walked:F1} tiles, {ticks} ticks");
            Assert.That((SwingOf(sim, archer).Target, sim.LocalPosition(archer).x < 7f), Is.EqualTo((hero, true)), $"after {walked} tiles");
            Assert.That(walked, Is.LessThan(2f), "straight there");
        }

        /// <summary>
        /// Four bandits hit by one across: each has a place of its own, and none takes the best one, on which a character stands or to which
        /// one is on its way.
        /// </summary>
        [Test]
        public void Pack_EachItsOwnPlace_NoneACharacters([Values] bool isCharacterThere)
        {
            var best = new float2(6.5f, 10.5f);
            using var sim = NewSim(WithArchers(WithStream(), SeesNobody));
            var heroes = Heroes(sim, HeroAcross, isCharacterThere ? best : new float2(6.5f, 16.5f));
            if (!isCharacterThere)
            {
                sim.OrderMove(heroes[1], best);
                sim.EntityManager.SetComponentData(heroes[1], new ChosenStand { Answer = StandAnswer.Stand, Place = sim.ToWorld(Field, best) });
            }

            var archers = Enumerable.Range(0, 4).Select(i => Archer(sim, new float2(2.5f, 9f + i))).ToArray();
            foreach (var archer in archers)
            {
                sim.EntityManager.SetComponentData(archer, new LastAttacker { Unit = heroes[0], Tick = sim.CurrentTick });
            }

            sim.Tick(5);

            Assert.That(archers.Select(archer => StandOf(sim, archer).Answer), Is.All.EqualTo(StandAnswer.Stand));
            var places = archers.Select(archer => StandPlace(sim, archer)).Append(best).ToArray();
            TestContext.WriteLine(string.Join(" ", places));
            Assert.That(places.Distinct().Count(), Is.EqualTo(places.Length));
        }

        /// <summary>
        /// Whoever walks off out of an archer's reach and sight is given up on by the rule of a chase round something, as if the archer had
        /// no stands: not later, and earlier by no more than its shorter way, since it only has to come within its reach.
        /// </summary>
        [Test]
        public void TargetWalksOff_GivenUpAsWithoutStands()
        {
            var with = ChaseOfOneWalkingOff(hasStands: true);
            var without = ChaseOfOneWalkingOff(hasStands: false);

            TestContext.WriteLine($"with stands {with.Walked:F1} tiles in {with.Ticks} ticks, without {without.Walked:F1} in {without.Ticks}");
            Assert.That(without.Walked, Is.GreaterThan(15f), "precondition: a chase round the stream");
            Assert.That(with.Walked, Is.InRange(without.Walked - 1.25f * (ShotRange + 1f), without.Walked + 1f));
        }

        /// <summary>One that sees nobody by itself is hit from beyond its reach: it comes to the shore and shoots back.</summary>
        [Test]
        public void SeesNobody_Hit_StepsToTheShore_ShootsBack()
        {
            using var sim = NewSim(WithArchers(WithStream(), SeesNobody));
            var hero = Heroes(sim, HeroAcross)[0];
            var archer = Archer(sim, Bank);
            sim.Tick(5);
            Assert.That(TargetOf(sim, archer), Is.EqualTo(Entity.Null), "precondition: passive");

            sim.RequestDamage(archer, 1, source: hero);
            sim.Tick();
            float walked = WalkUntilShot(sim, archer, out _);

            Assert.That((SwingOf(sim, archer).Target, sim.LocalPosition(archer).x < 7f, walked < 5f), Is.EqualTo((hero, true, true)), $"after {walked} tiles");
        }

        /// <summary>A wall sends it round a bend on its own side; the way to its stand leads out of its sight, and it still arrives.</summary>
        [Test]
        public void LosesSightOnTheWayToTheStand_StillArrives()
        {
            const float sight = 8f;
            var content = WithArchers(WithStream(), sight);
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(1, 6).Select(x => new int2(x, 13)));
            using var sim = NewSim(content);
            var hero = Heroes(sim, HeroAcross)[0];
            var archer = Archer(sim, new float2(5.5f, 14.5f));

            float farthest = 0f;
            float walked = WalkUntilShot(sim, archer, out _, () => farthest = math.max(farthest, math.distance(sim.LocalPosition(archer), sim.LocalPosition(hero)) - 0.6f));

            Assert.That(farthest, Is.GreaterThan(sight + 0.5f), "precondition: out of sight");
            Assert.That(sim.LocalPosition(archer).x, Is.LessThan(7f), $"from its own shore, after {walked} tiles");
        }

        [Test]
        public void TargetGone_WalksHome_StandForgotten()
        {
            using var sim = NewSim(WithArchers(WithStream(), SeesAll));
            var hero = Heroes(sim, HeroAcross)[0];
            var archer = Archer(sim, Bank);
            sim.Tick(5);
            AssertStand(sim, archer, new float2(6.5f, 10.5f));

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.Tick(2);

            Assert.That((TargetOf(sim, archer), StandOf(sim, archer)), Is.EqualTo((Entity.Null, default(ChosenStand))));
            sim.Tick(40);
            Assert.That(math.distance(sim.LocalPosition(archer), Bank), Is.LessThan(0.3f), "home");
        }

        /// <summary>
        /// An own skill that reaches farther than the shot is used on the way to the stand and leaves it; the shot, the basic attack, ends it.
        /// </summary>
        [Test]
        public void OwnSkillReachesFarther_StandKept_UntilTheShot()
        {
            var content = WithArchers(WithStream(), SeesAll);
            content.Skills.Find(skill => skill.Key == Longshot).Range = 2f * LongRange;
            content.Enemies.Find(enemy => enemy.Key == BanditArcher).Skills.Add(Longshot);
            using var sim = NewSim(content);
            Heroes(sim, HeroAcross);
            var archer = Archer(sim, new float2(0.5f, 10.5f));
            // Not ready at first, so that it sets out.
            sim.EntityManager.GetBuffer<SkillCooldown>(archer).Add(new SkillCooldown { SkillId = new ContentId(Longshot), ReadyTick = sim.CurrentTick + 6 });
            sim.Tick(4);
            AssertStand(sim, archer, new float2(6.5f, 10.5f));
            var stand = StandOf(sim, archer).Place;

            WalkUntilShot(sim, archer, out _);

            Assert.That(SwingOf(sim, archer).SkillId, Is.EqualTo(new ContentId(Longshot)), "precondition: first the one that reaches farther");
            Assert.That((StandOf(sim, archer).Answer, math.all(StandOf(sim, archer).Place == stand)), Is.EqualTo((StandAnswer.Stand, true)));
            WalkUntilShot(sim, archer, out _);
            Assert.That((SwingOf(sim, archer).SkillId, StandOf(sim, archer)), Is.EqualTo((new ContentId(BanditShot), default(ChosenStand))));
        }

        /// <summary>
        /// A long wall with a gap two rows from the archer, the hero right behind it: it goes only so far that it can shoot through the gap,
        /// and stays on its own side.
        /// </summary>
        [Test]
        public void WallWithAGap_ShootsThroughIt_FromItsOwnSide()
        {
            var content = WithArchers(Open(), SeesAll);
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(0, 20).Where(y => y != 12).Select(y => new int2(8, y)));
            using var sim = NewSim(content);
            var hero = Heroes(sim, new float2(10.5f, 10.5f))[0];
            var archer = Archer(sim, new float2(6.5f, 10.5f));

            bool hadStand = false;
            float walked = WalkUntilShot(sim, archer, out int ticks, () => hadStand |= StandOf(sim, archer).Answer == StandAnswer.Stand);

            TestContext.WriteLine($"it shoots from {sim.LocalPosition(archer)} after {walked:F1} tiles, {ticks} ticks");
            Assert.That(hadStand, Is.True);
            Assert.That((SwingOf(sim, archer).Target, sim.LocalPosition(archer).x < 8f), Is.EqualTo((hero, true)), $"at {sim.LocalPosition(archer)} after {walked} tiles");
        }

        /// <summary>One that bites, or whose shot is shorter than MinStandRange, asks for no stand and goes round.</summary>
        [Test]
        public void ShortReach_GoesRound([Values(0.5f, 1.4f)] float range)
        {
            var content = WithArchers(WithStream(), SeesAll);
            content.Skills.Find(skill => skill.Key == BanditShot).Range = range;
            using var sim = NewSim(content);
            Heroes(sim, HeroAcross);
            var archer = Archer(sim, Bank);

            float walked = WalkUntilShot(sim, archer, out _, () => Assert.That(StandOf(sim, archer), Is.EqualTo(default(ChosenStand))));

            Assert.That(walked, Is.GreaterThan(15f));
        }

        /// <summary>The hero walks to the water and back on the far bank, and rests at either end: the archer shoots in the end.</summary>
        [Test]
        public void TargetToAndFro_ShootsAtLast([Values(4, 6, 10, 20)] int walkTicks, [Values(0, 6, 11, 25)] int restTicks)
        {
            using var sim = NewSim(WithArchers(WithStream(), SeesAll));
            var hero = Heroes(sim, HeroAcross)[0];
            var archer = Archer(sim, Bank);
            int tick = 0;
            int turns = 0;
            var way = float2.zero;
            var last = sim.LocalPosition(archer);
            WalkUntilShot(sim, archer, out int ticks, () =>
            {
                var step = sim.LocalPosition(archer) - last;
                last = sim.LocalPosition(archer);
                turns += math.dot(step, way) < 0f ? 1 : 0;
                way = step;
                int half = walkTicks + restTicks;
                if (tick % half == 0)
                {
                    sim.OrderMove(hero, new float2(tick / half % 2 == 0 ? 17.5f : HeroAcross.x, HeroAcross.y));
                }
                else if (tick % half == walkTicks)
                {
                    sim.EntityManager.SetComponentEnabled<MoveIntent>(hero, false);
                }

                tick++;
            });

            Assert.That((turns <= 4, ticks < 150), Is.EqualTo((true, true)), $"{turns} turns, shot after {ticks} ticks");
        }

        /// <summary>The hero runs along the far bank, there and back without a rest: the archer shoots from its own shore.</summary>
        [Test]
        public void TargetRunsAlongTheFarBank_ShootsFromTheOwnShore()
        {
            using var sim = NewSim(WithArchers(WithStream(), SeesAll));
            var hero = Heroes(sim, new float2(HeroAcross.x, 3.5f))[0];
            var archer = Archer(sim, new float2(0.5f, 3.5f));
            int tick = 0;
            WalkUntilShot(sim, archer, out int ticks, () =>
            {
                if (tick % 56 == 0)
                {
                    sim.OrderMove(hero, new float2(HeroAcross.x, tick / 56 % 2 == 0 ? 17.5f : 3.5f));
                }

                tick++;
            });

            Assert.That((sim.LocalPosition(archer).x < 7f, ticks < 100), Is.EqualTo((true, true)), $"at {sim.LocalPosition(archer)} after {ticks} ticks");
        }

        /// <summary>
        /// Enemies decide first: with cells for one search a tick for each decision system, a bandit and a hero that set out in one tick
        /// both have theirs in the same tick.
        /// </summary>
        [Test]
        public void EnemyAndCharacter_EachSystemItsOwnCells()
        {
            using var sim = NewSim(WithArchers(WithStream(), SeesAll), areHeroesDeciding: true);
            var hero = Heroes(sim, Across)[0];
            sim.Equip(hero, BowContent.ShortBow, 0);
            sim.Teleport(hero, new float2(14.5f, 10.5f));
            var archer = Archer(sim, Bank);
            var rules = sim.GetSingleton<DecisionRules>();
            rules.StandCellsPerTick = 1;
            sim.SetSingleton(rules);

            for (int tick = 0; tick < 10 && sim.EnemyStandSearches().Searches == 0; tick++)
            {
                sim.Tick();
            }

            Assert.That((sim.EnemyStandSearches().Searches, sim.CharacterStandSearches().Searches), Is.EqualTo((1, 1)));
            Assert.That((StandOf(sim, archer).Answer, StandOf(sim, hero).Answer), Is.EqualTo((StandAnswer.Stand, StandAnswer.Stand)));
        }

        /// <summary>
        /// Twelve archers whose searches all run out, so that each asks every few ticks, and cells for three a tick: nobody waits longer
        /// than the four ticks one round takes.
        /// </summary>
        [Test]
        public void MoreAskersThanCells_EveryoneGetsATurn()
        {
            using var sim = NewSim(WithArchers(WithWater(new int2(27, 1), new int2(29, 39), size: 40), SeesAll));
            Heroes(sim, new float2(38.5f, 20.5f));
            var archers = Enumerable.Range(0, 12).Select(i => Archer(sim, new float2(0.5f + i % 3, 18.5f + i / 3))).ToArray();
            var waits = new int[archers.Length];
            int longest = 0;
            for (int tick = 0; tick < 40; tick++)
            {
                sim.Tick();
                for (int i = 0; i < archers.Length; i++)
                {
                    uint next = StandOf(sim, archers[i]).AskAgainTick;
                    waits[i] = next <= sim.CurrentTick ? waits[i] + 1 : 0;
                    longest = math.max(longest, waits[i]);
                }
            }

            Assert.That(archers.Select(archer => StandOf(sim, archer).Answer), Is.All.EqualTo(StandAnswer.NotKnown), "precondition: they run out");
            Assert.That(longest, Is.LessThanOrEqualTo(4));
        }

        /// <summary>
        /// The hero stands just within reach of the center of the shore's cell, where a body wider than a cell can't stand: the water
        /// holds it off. So that cell is none for it, and it goes round.
        /// </summary>
        [Test]
        public void WideBody_HeldOffTheShoreCell_GoesRound()
        {
            // A ford three rows wide: such a body doesn't pass one of a single row.
            var content = WithArchers(WithWater(new int2(7, 3), new int2(9, 19)), SeesAll);
            content.Enemies.Find(enemy => enemy.Key == BanditArcher).BodyRadius = 0.69f;
            using var sim = NewSim(content);
            Heroes(sim, new float2(12.35f, 10.5f));
            var archer = Archer(sim, Bank);

            WalkUntilShot(sim, archer, out _);

            Assert.That(sim.LocalPosition(archer).x, Is.GreaterThan(FarBank));
        }

        /// <summary>The hero in the archer's reach walks off to the far side of a big field: how far the archer goes after it, and for how long.</summary>
        private (float Walked, int Ticks) ChaseOfOneWalkingOff(bool hasStands)
        {
            using var sim = NewSim(WithArchers(WithWater(new int2(7, 1), new int2(9, 39), size: 40)));
            if (!hasStands)
            {
                var rules = sim.GetSingleton<DecisionRules>();
                rules.MinStandRange = SeesAll;
                sim.SetSingleton(rules);
            }

            var hero = Heroes(sim, HeroAcross)[0];
            var archer = Archer(sim, new float2(6.5f, 10.5f));
            WalkUntilShot(sim, archer, out _);
            sim.OrderMove(hero, new float2(38.5f, 10.5f));
            float walked = 0f;
            int ticks = 0;
            for (; ticks < LongEnough && TargetOf(sim, archer) == hero; ticks++)
            {
                var place = sim.LocalPosition(archer);
                sim.Tick();
                walked += math.distance(place, sim.LocalPosition(archer));
            }

            Assert.That(TargetOf(sim, archer), Is.EqualTo(Entity.Null), "it gives up");
            Assert.That(StandOf(sim, archer), Is.EqualTo(default(ChosenStand)));
            return (walked, ticks);
        }

        /// <summary>Ticks until the archer begins a shot; how far it walked until then.</summary>
        private float WalkUntilShot(SimTestWorld sim, Entity archer, out int ticks, Action? eachTick = null)
        {
            float walked = 0f;
            uint before = SwingOf(sim, archer).StartTick;
            for (ticks = 0; ticks < LongEnough && SwingOf(sim, archer).StartTick == before; ticks++)
            {
                var place = sim.LocalPosition(archer);
                eachTick?.Invoke();
                sim.Tick();
                walked += math.distance(place, sim.LocalPosition(archer));
            }

            Assert.That(ticks, Is.LessThan(LongEnough), $"never shot; it is at {sim.LocalPosition(archer)} after {walked} tiles, its stand {StandOf(sim, archer).Answer} {StandPlace(sim, archer)}");
            return walked;
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private Entity Archer(SimTestWorld sim, float2 place)
        {
            return sim.SpawnEnemy(BanditArcher, Field, place);
        }

        /// <summary>One group with a hero at each place.</summary>
        private Entity[] Heroes(SimTestWorld sim, params float2[] places)
        {
            var heroes = places.Select((_, i) => sim.Hire($"hero {i}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Field);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], places[i]);
            }

            // The sensor sees the physics world of the tick before.
            sim.Tick();
            return heroes;
        }

        private ContentDefinitions WithArchers(ContentDefinitions content, float sight = Sight)
        {
            content.Skills.Add(new SkillDefinition { Key = BanditShot, Target = SkillTarget.Enemy, Range = ShotRange, CooldownTicks = 30, ImpactTicks = 4, DamagePercent = 1, ProjectileSpeed = 12f });
            content.LootTables.Add(new LootTableDefinition { Key = "bandit_loot", Entries = { new LootEntryDefinition { Item = "rat_tail", ChancePermille = 1000, Min = 1, Max = 1 } } });
            content.Enemies.Add(new EnemyDefinition
            {
                Key = BanditArcher,
                BodyRadius = 0.3f,
                Stats = new StatBlock { MaxHp = 1_000_000, Attack = 1, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                BasicAttackSkill = BanditShot,
                LootTable = "bandit_loot",
                AggroRange = sight,
                LeashRange = TestContent.WholeMapLeash,
            });
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 1_000_000;
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions content, bool areHeroesDeciding = false)
        {
            var sim = new SimTestWorld(content);
            try
            {
                if (!areHeroesDeciding)
                {
                    sim.DisableSystem<CharacterDecisionSystem>();
                }

                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }
    }
}
