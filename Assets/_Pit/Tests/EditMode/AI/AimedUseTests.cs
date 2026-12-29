using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Combat;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A skill-bar slot used by hand with an aim (Plan 06 M6): a place for a cone (sweep) and an area around a point (blast,
    /// and shoot, which bursts here: the fireball), an enemy for a plain skill (bolt). The hero stands in the middle of the
    /// arena on manual control in the watched group; enemies don't decide. Every rat stands out of the reach of its slash.
    /// </summary>
    public sealed class AimedUseTests : AreaHitFixture
    {
        private const string Sweep = AreaContent.Sweep;
        private const string Blast = AreaContent.Blast;
        private const string Fireball = ShootContent.Shoot;
        /// <summary>A melee blow at one enemy within BoltRange.</summary>
        private const string Bolt = "bolt";
        private const string SlowCry = "battle_cry";
        private const int Slot = 1;
        private const int CrySlot = 2;
        private const int CryTicks = 6;
        private const int Cost = 8;
        private const int HitInterval = 3;
        private const int WindUpTicks = 3;
        private const int Lethal = 1_000_000;
        private const float FireballRange = 4f;
        private const float BoltRange = 3f;
        /// <summary>The middle of <see cref="Pond"/>.</summary>
        private static readonly float2 OnPond = new float2(7.5f, 5.5f);

        [Test]
        public void Cone_AtPlace_TurnsThere()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var rats = Rats(sim, At(0f, 1.3f), At(90f, 1.8f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, At(90f, 4f)));
            sim.Tick();

            AssertUsedNow(sim, hero, Sweep);
            AssertArea(sim, hero, Sweep, hero, new float2(0f, 1f));
            Assert.That((Lost(sim, rats[0]), Lost(sim, rats[1])), Is.EqualTo((0, Damage)), "not toward the nearest");
        }

        [Test]
        public void Cone_EmptyGround_Spent()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(180f, 1f)));
            sim.Tick();

            AssertUsedNow(sim, hero, Sweep);
            AssertSpent(sim, hero, Sweep, mana);
            AssertArea(sim, hero, Sweep, hero, new float2(-1f, 0f));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "over");
        }

        [Test]
        public void Cone_PlaceOnUser_NoNaN()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var rat = Rats(sim, At(0f, 1.5f))[0];
            sim.Tick();

            Press(sim, hero, new SkillAim { Kind = AimKind.Place, Place = sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy });
            sim.Tick();

            AssertUsedNow(sim, hero, Sweep);
            Assert.That(SwingOf(sim, hero).Direction, Is.EqualTo(new float2(1f, 0f)));
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        [Test]
        public void Blast_AtPlace_StrikesThere()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Blast);
            var place = At(0f, 2.5f);
            var rats = Rats(sim, At(180f, 1.5f), place + new float2(0f, 1.2f), place + new float2(0f, -1.4f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();

            AssertUsedNow(sim, hero, Blast);
            AssertLandedAt(sim, hero, Blast, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage, 0 }));
        }

        /// <summary>The area is seen on empty ground too.</summary>
        [Test]
        public void Blast_EmptyGround_SpentAndShown()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Blast);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(0f, 2f)));
            sim.Tick();

            AssertSpent(sim, hero, Blast, mana);
            AssertLandedAt(sim, hero, Blast, At(0f, 2f));
        }

        /// <summary>A second hit lands at the same place, on whoever is there then.</summary>
        [Test]
        public void Blast_SecondHit_SamePlace()
        {
            using var sim = AimWorld(TwoHits(Blast));
            var hero = Aimer(sim, Blast);
            var place = At(0f, 2.5f);
            var rats = Rats(sim, place, At(180f, 2.5f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            sim.Teleport(rats[0], At(90f, 3f));
            sim.Teleport(rats[1], place);
            sim.Tick(HitInterval);

            AssertLandedAt(sim, hero, Blast, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage }));
        }

        [Test]
        public void Blast_FirstHitOnNobody_NoSecond()
        {
            using var sim = AimWorld(TwoHits(Blast));
            var hero = Aimer(sim, Blast);

            Press(sim, hero, PlaceAim(sim, At(0f, 2.5f)));
            sim.Tick();

            AssertLandedAt(sim, hero, Blast, At(0f, 2.5f));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        [Test]
        public void Fireball_AtPlace_BurstsThere()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            var place = At(0f, 3f);
            var rats = Rats(sim, At(180f, 2f), place + new float2(0f, 1.2f), place + new float2(0f, -1.4f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertUsedNow(sim, hero, Fireball);
            Assert.That(SwingOf(sim, hero).Direction, Is.EqualTo(new float2(1f, 0f)), "it faces the place");
            Assert.That(Areas(sim), Is.Empty, "still in the air");
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, Fireball, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage, 0 }));
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        /// <summary>The hero walks until the place is in the shot's range, a tile farther off with a tile of ShotRange, and it bursts there.</summary>
        [Test]
        public void Fireball_PastRange_WalksUpAndBurstsThere([Values] bool hasBonus)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            if (hasBonus)
            {
                sim.AddModifier(hero, StatType.ShotRange, 10);
            }

            sim.Teleport(hero, new float2(1.5f, 5.5f));
            sim.Tick();
            var place = new float2(8.5f, 5.5f);

            Press(sim, hero, PlaceAim(sim, place));
            WalkUntilUsed(sim, hero, Fireball);

            float range = hasBonus ? FireballRange + 1f : FireballRange;
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.InRange(range - 0.3f, range + 0.001f), "as soon as it reaches");
            Assert.That(IsWalking(sim, hero), Is.False);
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, Fireball, place);
        }

        /// <summary>On the ring that shows the range the place is in reach: no step is made.</summary>
        [TestCase(Blast, AreaContent.BlastRange)]
        [TestCase(Fireball, FireballRange)]
        public void OnTheRing_UsedAtOnce(string skill, float range)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, skill);

            Press(sim, hero, PlaceAim(sim, At(0f, range)));
            sim.Tick();

            AssertUsedNow(sim, hero, skill);
            Assert.That(IsWalking(sim, hero), Is.False);
        }

        /// <summary>An area that doesn't fly lands on a blocked cell in reach, as ever.</summary>
        [Test]
        public void Blast_OnBlockedCell_InReach_StrikesThere()
        {
            using var sim = AimWorld(Walled());
            var hero = Aimer(sim, Blast);

            Press(sim, hero, PlaceAim(sim, At(0f, 2f)));
            sim.Tick();

            AssertUsedNow(sim, hero, Blast);
        }

        /// <summary>A place on deep water in reach is as good as any: a fireball flies over the water and bursts there.</summary>
        [Test]
        public void Fireball_OnDeepWater_InReach_BurstsThere()
        {
            var content = AimSkills();
            var arena = content.Locations.Find(location => location.Key == Arena);
            new TestContent().AddLow(arena, new int2(6, 5), new int2(7, 5), new int2(8, 5));
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Fireball);
            // The water joins the physics world in the second tick.
            sim.Tick(3);
            var place = At(0f, 3f);

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertUsedNow(sim, hero, Fireball);
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, Fireball, place);
        }

        /// <summary>
        /// A place on water past the reach: the hero walks to the nearest shore cell it is in reach from, and uses the skill as soon
        /// as it is.
        /// </summary>
        [TestCase(Blast, AreaContent.BlastRange, 5.5f)]
        [TestCase(Fireball, FireballRange, 4.5f)]
        public void FarPlaceOnWater_WalksUpAndUses(string skill, float range, float standX)
        {
            using var sim = AimWorld(Pond());
            var hero = ShoreAimer(sim, skill);

            Press(sim, hero, PlaceAim(sim, OnPond));
            sim.Tick();
            AssertStand(sim, hero, new float2(standX, 5.5f));
            WalkUntilUsed(sim, hero, skill);

            Assert.That(math.distance(sim.LocalPosition(hero), OnPond), Is.InRange(range - 0.3f, range + 0.001f), "as soon as it reaches");
            Assert.That(StandOf(sim, hero), Is.EqualTo(default(ChosenStand)), "the use took it along");
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, skill, OnPond);
        }

        /// <summary>
        /// Three trees stand between the pond and the shore cells in range nearest to the hero: for a shot, and for a blast that
        /// asks for a clear line.
        /// </summary>
        [Test]
        public void NearestShoreBehindTree_TakesClearOne([Values(Fireball, Blast)] string skill)
        {
            var content = Pond();
            (Skill(content, Blast).NeedsClearLine, Skill(content, Blast).Range) = (true, FireballRange);
            Block(content, new int2(5, 4), new int2(5, 5), new int2(5, 6));
            using var sim = AimWorld(content);
            var hero = ShoreAimer(sim, skill);
            var place = new float2(7.7f, 5.5f);

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertStand(sim, hero, new float2(5.5f, 7.5f));
            WalkUntilUsed(sim, hero, skill);
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, skill, place);
        }

        /// <summary>The nearest shore cell lies in a pocket between walls and the water.</summary>
        [Test]
        public void NearestShoreIsCutOff_TakesOneItCanReach()
        {
            var content = Pond();
            Block(content, new int2(3, 5), new int2(4, 4), new int2(5, 4), new int2(4, 6), new int2(5, 6));
            using var sim = AimWorld(content);
            var hero = ShoreAimer(sim, Blast);

            Press(sim, hero, PlaceAim(sim, OnPond));
            sim.Tick();
            AssertStand(sim, hero, new float2(5.5f, 7.5f));
            WalkUntilUsed(sim, hero, Blast);
        }

        /// <summary>The own shore is too far off, the other one can't be walked to: said at once, without a step.</summary>
        [Test]
        public void PlaceInTheMiddleOfAWideWater_Refused()
        {
            var content = AimSkills();
            AddWater(content, from: new int2(2, 0), to: new int2(8, 9));
            using var sim = AimWorld(content);
            var hero = ShoreAimer(sim, Fireball);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, new float2(6.5f, 5.5f)));
            sim.Tick();

            AssertNamedRefused(sim, hero, Fireball, mana, "No way there.");
            Assert.That(IsWalking(sim, hero), Is.False);
        }

        /// <summary>A tree standing in the water is no water: a place on it is refused as on any blocked cell.</summary>
        [Test]
        public void FarPlaceOnTree_StillRefused()
        {
            var content = AimSkills();
            AddWater(content, from: new int2(6, 3), to: new int2(8, 4));
            AddWater(content, from: new int2(6, 6), to: new int2(8, 7));
            AddWater(content, from: new int2(6, 5), to: new int2(6, 5));
            Block(content, new int2(7, 5));
            using var sim = AimWorld(content);
            var hero = ShoreAimer(sim, Fireball);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, new float2(7.5f, 5.5f)));
            sim.Tick();

            AssertNamedRefused(sim, hero, Fireball, mana, "No way there.");
            Assert.That(IsWalking(sim, hero), Is.False);
        }

        [Test]
        public void NewOrder_CancelsTheWalk([Values] bool isAttack)
        {
            using var sim = AimWorld(Pond());
            var hero = ShoreAimer(sim, Fireball);
            var rat = Rats(sim, new float2(1.5f, 8.5f))[0];
            sim.Tick();
            int mana = ManaOf(sim, hero);
            Press(sim, hero, PlaceAim(sim, OnPond));
            sim.Tick(2);
            Assert.That((StandOf(sim, hero).Answer, IsWalking(sim, hero)), Is.EqualTo((StandAnswer.Stand, true)), "precondition: on its way");

            if (isAttack)
            {
                sim.OrderManualAttack(hero, rat);
            }
            else
            {
                sim.OrderManualMove(hero, new float2(5.5f, 5.5f));
            }

            Assert.That(StandOf(sim, hero), Is.EqualTo(default(ChosenStand)));
            AssertDroppedSilently(sim, hero, mana, skill: Fireball);
        }

        [Test]
        public void ShoreIsPickedOnce()
        {
            using var sim = AimWorld(Pond());
            var hero = ShoreAimer(sim, Fireball);
            Press(sim, hero, PlaceAim(sim, OnPond));
            sim.Tick();
            AssertStand(sim, hero, new float2(4.5f, 5.5f));

            sim.Teleport(hero, new float2(2.5f, 1.5f));
            sim.Tick();

            AssertStand(sim, hero, new float2(4.5f, 5.5f));
            WalkUntilUsed(sim, hero, Fireball);
        }

        [Test]
        public void AnotherUse_PicksItsOwnShore()
        {
            using var sim = AimWorld(Pond());
            var hero = ShoreAimer(sim, Fireball);
            Press(sim, hero, PlaceAim(sim, OnPond));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, new float2(8.5f, 5.5f)));
            sim.Tick();

            AssertStand(sim, hero, new float2(5.5f, 5.5f));
        }

        /// <summary>A hero that covers the shore cell's center when the walk starts, but is not in reach yet, still takes the step.</summary>
        [Test]
        public void StandingByTheShoreCell_StepsAndUses()
        {
            using var sim = AimWorld(Pond());
            var hero = ShoreAimer(sim, Fireball);
            sim.Teleport(hero, new float2(4.25f, 5.5f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, new float2(8.35f, 5.5f)));
            WalkUntilUsed(sim, hero, Fireball);
        }

        /// <summary>
        /// A walker that lets another one pass stands still for some ticks: covering the shore cell's center, but not there yet, it
        /// keeps its use, however long it takes: nobody holds the cell.
        /// </summary>
        [Test]
        public void StandsStillBesideTheShoreCell_KeepsTheUse()
        {
            using var sim = AimWorld(Pond());
            var hero = ShoreAimer(sim, Fireball);
            Press(sim, hero, PlaceAim(sim, new float2(8.35f, 5.5f)));
            sim.Tick();
            AssertStand(sim, hero, new float2(4.5f, 5.5f));

            StandBesideTheStand(sim, hero, 40);
            TickUntilUsed(sim, hero, Fireball);
        }

        /// <summary>Another member stands on the nearest shore cell: the walker takes the next one.</summary>
        [Test]
        public void ShoreCellTakenByAMember_AnotherOneUsed()
        {
            using var sim = AimWorld(Pond());
            var hero = sim.Hire("hero", "warrior");
            var member = sim.Hire("member", "warrior");
            Send(sim, hero, member);
            sim.PutOnBar(hero, Slot, Fireball);
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            sim.Teleport(member, new float2(4.5f, 5.5f));
            sim.Tick(3);

            Press(sim, hero, PlaceAim(sim, new float2(8.35f, 5.5f)));
            sim.Tick();
            AssertStand(sim, hero, new float2(5.5f, 5.5f));
            uint before = SwingOf(sim, hero).StartTick;
            for (int tick = 0; tick < 60 && SwingOf(sim, hero).StartTick == before; tick++)
            {
                Assert.That(sim.RejectionReasons(), Is.Empty, $"tick {tick}");
                sim.Tick();
            }

            Assert.That(SwingOf(sim, hero).StartTick, Is.Not.EqualTo(before), $"the hero is at {sim.LocalPosition(hero)}, the member at {sim.LocalPosition(member)}");
        }

        /// <summary>The reach shrinks on the way, so the shore it walks to is too far off: it chooses one the new reach does for.</summary>
        [Test]
        public void ReachShrinksOnTheWay_ChoosesAnew_Used()
        {
            using var sim = AimWorld(Pond());
            var hero = ShoreAimer(sim, Fireball);
            sim.AddModifier(hero, StatType.ShotRange, 10);
            sim.Teleport(hero, new float2(0.5f, 5.5f));
            sim.Tick();
            Press(sim, hero, PlaceAim(sim, new float2(8.35f, 5.5f)));
            sim.Tick();
            AssertStand(sim, hero, new float2(3.5f, 5.5f));

            sim.AddModifier(hero, StatType.ShotRange, -10);
            sim.Tick(2);
            AssertStand(sim, hero, new float2(4.5f, 5.5f));

            WalkUntilUsed(sim, hero, Fireball);
        }

        /// <summary>
        /// A place on the other bank of a stream with its ford at the arena's edge: the hero steps to its own shore instead of
        /// going round to the place.
        /// </summary>
        [Test]
        public void FarPlaceAcrossWater_UsedFromTheShore()
        {
            var content = AimSkills();
            AddWater(content, from: new int2(6, 0), to: new int2(7, 8));
            using var sim = AimWorld(content);
            var hero = ShoreAimer(sim, Fireball);
            var place = new float2(8.5f, 5.5f);

            Press(sim, hero, PlaceAim(sim, place));
            // The way round is known once it is planned, in the tick it sets out.
            sim.Tick(2);
            AssertStand(sim, hero, new float2(5.5f, 5.5f));
            WalkUntilUsed(sim, hero, Fireball);

            Assert.That(math.distance(sim.LocalPosition(hero), new float2(4.5f, 5.5f)), Is.LessThan(0.3f), "straight there");
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, Fireball, place);
        }

        /// <summary>A cone never walks: it only points at the place.</summary>
        [Test]
        public void Cone_FarPlace_UsedAtOnce()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);

            Press(sim, hero, PlaceAim(sim, At(180f, 40f)));
            sim.Tick();

            AssertUsedNow(sim, hero, Sweep);
            Assert.That(IsWalking(sim, hero), Is.False);
            Assert.That(math.distance(SwingOf(sim, hero).Direction, new float2(-1f, 0f)), Is.LessThan(0.001f), "it points there");
        }

        /// <summary>
        /// A place nobody can walk to, out of reach: in a closed room whose walls stop the fireball, on a blocked cell, outside the map.
        /// Said at once, without a step.
        /// </summary>
        [TestCase(Fireball, "room")]
        [TestCase(Blast, "wall")]
        [TestCase(Fireball, "wall")]
        [TestCase(Blast, "outside")]
        [TestCase(Fireball, "outside")]
        public void Place_NoWayThere_RefusedAtOnce(string skill, string where)
        {
            using var sim = AimWorld(ClosedRoom());
            var hero = Aimer(sim, skill);
            sim.Tick();
            int mana = ManaOf(sim, hero);
            var place = where == "room" ? new float2(9.5f, 9.5f) : where == "wall" ? new float2(8.5f, 9.5f) : new float2(25.5f, 5.5f);

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();

            AssertNamedRefused(sim, hero, skill, mana, "No way there.");
            Assert.That(IsWalking(sim, hero), Is.False);
        }

        /// <summary>A move or attack order drops the use walked for without a word.</summary>
        [Test]
        public void Fireball_WalkedFor_NewOrder_DropsTheUse([Values] bool isAttack)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            var rat = Rats(sim, new float2(1.5f, 8.5f))[0];
            sim.Tick();
            int mana = ManaOf(sim, hero);
            Press(sim, hero, PlaceAim(sim, new float2(8.5f, 5.5f)));
            sim.Tick(2);
            Assert.That((OrderOf(sim, hero).HasUse, IsWalking(sim, hero)), Is.EqualTo((true, true)), "precondition: on its way");

            if (isAttack)
            {
                sim.OrderManualAttack(hero, rat);
            }
            else
            {
                sim.OrderManualMove(hero, new float2(8.5f, 5.5f));
            }

            AssertDroppedSilently(sim, hero, mana, skill: Fireball);
        }

        /// <summary>
        /// A place behind a wall: the hero walks round until its line is clear, and the shot bursts there. Past the range (the last
        /// two) the player's click sends it; one in range is red and refused at the click, but the line may close after it.
        /// </summary>
        [TestCase(3f)]
        [TestCase(4.1f)]
        [TestCase(4.4f)]
        public void Fireball_BehindWall_WalksToClearLine(float distance)
        {
            using var sim = AimWorld(Walled());
            var hero = Aimer(sim, Fireball);
            // The walls join the physics world in the second tick.
            sim.Tick(3);

            Press(sim, hero, PlaceAim(sim, At(0f, distance)));
            WalkUntilUsed(sim, hero, Fireball);
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, Fireball, At(0f, distance));
        }

        /// <summary>An area that doesn't fly but asks for a clear line, in range and past it: the hero walks round as for a shot.</summary>
        [TestCase(2.9f)]
        [TestCase(3.4f)]
        public void LinedBlast_BehindWall_WalksToClearLine(float distance)
        {
            var content = Walled();
            Skill(content, Blast).NeedsClearLine = true;
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Blast);
            // The walls join the physics world in the second tick.
            sim.Tick(3);

            Press(sim, hero, PlaceAim(sim, At(0f, distance)));
            WalkUntilUsed(sim, hero, Blast);

            var line = new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
            Assert.That(line.IsClear(sim.ToWorld(Arena, sim.LocalPosition(hero)), sim.ToWorld(Arena, At(0f, distance))), Is.True);
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, Blast, At(0f, distance));
        }

        /// <summary>What is low, deep water and fences alike, stops no line.</summary>
        [Test]
        public void LinedBlast_OverLowCells_UsedAtOnce()
        {
            var content = AimSkills();
            Skill(content, Blast).NeedsClearLine = true;
            new TestContent().AddLow(content.Locations.Find(location => location.Key == Arena), new int2(6, 5), new int2(7, 5));
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Blast);
            sim.Tick(3);

            Press(sim, hero, PlaceAim(sim, At(0f, 2.9f)));
            sim.Tick();

            AssertUsedNow(sim, hero, Blast);
        }

        [Test]
        public void Fireball_NoEnemyNear_Thrown()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(90f, 2f)));
            sim.Tick();

            AssertSpent(sim, hero, Fireball, mana);
            var shot = OnlyProjectile(sim);
            Assert.That((shot.Target, shot.TargetId), Is.EqualTo((Entity.Null, 0ul)));
            Assert.That(math.distance(shot.TargetPlace, sim.ToWorld(Arena, At(90f, 2f))), Is.LessThan(0.01f));
        }

        /// <summary>The place waits as it was clicked, and its distance counts from where the hero stands once its swing is over.</summary>
        [Test]
        public void Fireball_WaitsForSwing_MeasuredFromNewSpot([Values] bool isInReachThen)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            StartSwing(sim, hero);
            Press(sim, hero, PlaceAim(sim, At(0f, isInReachThen ? 4.4f : 2f)));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).UseAim.Kind, Is.EqualTo(AimKind.Place), "precondition: it waits");

            sim.Teleport(hero, isInReachThen ? At(0f, 2f) : At(180f, 4f));
            if (isInReachThen)
            {
                TickUntilUsed(sim, hero, Fireball);
                Assert.That(math.distance(sim.LocalPosition(hero), At(0f, 2f)), Is.LessThan(0.01f), "without a step");
            }
            else
            {
                TickUntilSwingEnds(sim, hero);
                WalkUntilUsed(sim, hero, Fireball);
            }

            Assert.That(math.distance(OnlyProjectile(sim).TargetPlace, sim.ToWorld(Arena, At(0f, isInReachThen ? 4.4f : 2f))), Is.LessThan(0.01f));
            Assert.That(OrderOf(sim, hero).UseAim.Kind, Is.EqualTo(AimKind.None), "nothing waits");
        }

        /// <summary>An order of the same tick takes the walk away: out of reach the use is refused, never cut to the reach.</summary>
        [Test]
        public void Fireball_OrderOfTheSameTick_RefusedOutOfReach()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            var rat = Rats(sim, At(270f, 0.9f))[0];
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(0f, 4.4f)));
            sim.OrderManualAttack(hero, rat);

            AssertNamedRefused(sim, hero, Fireball, mana, "Out of range.");
            Assert.That(OrderOf(sim, hero).Target, Is.EqualTo(rat), "the order stays");
        }

        [Test]
        public void Fireball_TwoHits_BothThrown()
        {
            using var sim = AimWorld(TwoHits(Fireball));
            var hero = Aimer(sim, Fireball);

            Press(sim, hero, PlaceAim(sim, At(0f, FireballRange)));
            sim.Tick();
            Assert.That(sim.Projectiles(), Has.Length.EqualTo(1));
            sim.Tick(HitInterval);

            var places = sim.Projectiles().Select(shot => sim.EntityManager.GetComponentData<Projectile>(shot).TargetPlace).ToArray();
            Assert.That(places, Has.Length.EqualTo(2), "the first is still in the air");
            Assert.That(places[0], Is.EqualTo(places[1]));
        }

        /// <summary>Upgrades count for a use at a place too: the wider area and one more hit, both around the same place.</summary>
        [Test]
        public void AtPlace_Upgraded_WiderAndOnceMore([Values(Blast, Fireball)] string skill)
        {
            const string upgrade = "wider";
            var content = AimSkills();
            Skill(content, skill).HitIntervalTicks = HitInterval;
            content.Skills.Add(new SkillDefinition { Key = upgrade, IsPassive = true, UpgradedSkill = skill, ExtraHits = 1, ExtraAreaRadius = 0.5f });
            using var sim = AimWorld(content);
            var hero = Aimer(sim, skill);
            sim.SetKnownLevel(hero, upgrade, 1);
            var place = At(0f, 2.5f);
            // The skill alone reaches centers within 1.3 of the place, the upgraded one within 1.8.
            var rats = Rats(sim, place + new float2(0f, 1.6f), place + new float2(0f, -2f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertUsedNow(sim, hero, skill);
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, skill, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, 0 }));

            sim.Tick();
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, skill, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 2 * Damage, 0 }));
        }

        /// <summary>The place is fixed when the swing starts: the hero, moved out of range before the impact, still strikes there.</summary>
        [Test]
        public void MovedDuringWindUp_LandsAtSamePlace([Values(Blast, Fireball)] string skill)
        {
            using var sim = AimWorld(WindUp(skill));
            var hero = Aimer(sim, skill);
            var place = At(0f, 2.5f);

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertUsedNow(sim, hero, skill);
            Assert.That((Areas(sim).Length, sim.Projectiles().Length), Is.EqualTo((0, 0)), "precondition: still winding up");
            sim.Teleport(hero, At(180f, 3f));
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, skill, place);
        }

        [Test]
        public void MoveOrderDuringWindUp_LandsThenWalks([Values(Sweep, Blast, Fireball)] string skill)
        {
            using var sim = AimWorld(WindUp(skill));
            var hero = Aimer(sim, skill);

            Press(sim, hero, PlaceAim(sim, At(0f, 2.5f)));
            sim.Tick();
            AssertUsedNow(sim, hero, skill);
            sim.OrderManualMove(hero, At(180f, 2f));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "it goes on");
            TickUntilLanded(sim);

            Assert.That(Areas(sim).Select(area => (area.Source, area.SkillId)), Is.EqualTo(new[] { (hero, new ContentId(skill)) }));
            sim.Tick(30);
            Assert.That(math.distance(sim.LocalPosition(hero), At(180f, 2f)), Is.LessThan(0.15f), "then it went there");
        }

        [Test]
        public void Unit_InReach_TakesIt_OverAttackOrder()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(120f, 2f), At(240f, 2.5f));
            sim.Tick();

            sim.Queue(new ManualAttackRequest { Character = hero, Target = rats[1] });
            Press(sim, hero, UnitAim(rats[2]));
            sim.Tick();

            AssertUsedOn(sim, hero, Bolt, rats[2]);
            Assert.That(OrderOf(sim, hero).Target, Is.EqualTo(rats[1]), "the order stays");
        }

        /// <summary>
        /// A named enemy is binding: out of reach the hero walks up to it, past the attack order's target and the nearest one. The
        /// attack order goes on after the use; without one the hero stands.
        /// </summary>
        [Test]
        public void Unit_OutOfReach_WalksUpAndUses([Values] bool isAttackOrdered)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(120f, 3f), At(240f, 5f));
            sim.Tick();
            if (isAttackOrdered)
            {
                sim.OrderManualAttack(hero, rats[1]);
            }

            Press(sim, hero, UnitAim(rats[2]));
            WalkUntilUsedOn(sim, hero, Bolt, rats[2]);

            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).Target), Is.EqualTo(isAttackOrdered ? (ManualOrderKind.Attack, rats[1]) : (ManualOrderKind.None, Entity.Null)));
            Assert.That(IsWalking(sim, hero), Is.False, "it has arrived");
            sim.Tick();
            Assert.That(IsWalking(sim, hero), Is.EqualTo(isAttackOrdered), "on to the attack order's target, or it stands");
        }

        /// <summary>In a border cell of the map, against the wall or in a corner: the hero gets within the reach of an ordinary blow.</summary>
        [TestCase(0.3f, 0.3f)]
        [TestCase(9.7f, 9.7f)]
        [TestCase(5.5f, 9.7f)]
        public void Unit_InBorderCell_WalksUpAndUses(float x, float y)
        {
            using var sim = AimWorld(ShortBolt());
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, new float2(x, y))[0];
            sim.Tick();

            Press(sim, hero, UnitAim(rat));

            WalkUntilUsedOn(sim, hero, Bolt, rat);
        }

        /// <summary>Rats stand along the way, each in reach of the slash as the hero passes: it strikes none of them.</summary>
        [Test]
        public void Walk_NoBasicAttackOnTheWay()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            var beside = Rats(sim, new float2(2.5f, 6.4f), new float2(3.5f, 4.6f));
            var named = Rats(sim, new float2(8.5f, 5.5f))[0];
            Press(sim, hero, UnitAim(named));

            WalkUntilUsedOn(sim, hero, Bolt, named);

            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(3.5f), "precondition: it passed them");
            Assert.That(beside.Select(rat => Lost(sim, rat)), Is.All.EqualTo(0));
        }

        /// <summary>A move order given before ends as the walk starts: after the use the hero stands.</summary>
        [Test]
        public void Walk_EndsTheMoveOrderBefore()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, At(0f, 4f))[0];
            sim.OrderManualMove(hero, At(180f, 4f));

            Press(sim, hero, UnitAim(rat));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
            WalkUntilUsedOn(sim, hero, Bolt, rat);
            var place = sim.LocalPosition(hero);
            sim.Tick(5);

            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f), "it stands");
        }

        /// <summary>So does the order to walk up to an NPC: the player wanted the skill more, and nobody talks after it.</summary>
        [Test]
        public void Walk_EndsTheApproachBefore()
        {
            var npcs = new NpcContent();
            var content = AimSkills();
            npcs.Stand(content, NpcContent.Guard, new int2(1, 5));
            npcs.AddQuest(content, NpcContent.Quest, NpcContent.Guard);
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, At(0f, 4f))[0];
            sim.OrderManualApproach(hero, npcs.Find(sim));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Approach), "precondition");

            Press(sim, hero, UnitAim(rat));
            sim.Tick();

            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).Target), Is.EqualTo((ManualOrderKind.None, Entity.Null)));
            WalkUntilUsedOn(sim, hero, Bolt, rat);
            Assert.That(sim.GetSingleton<Pit.Sim.Locations.LastTalk>().Number, Is.Zero);
        }

        /// <summary>
        /// The two of one tick have no order of their own: whichever was sent first, the move or attack order counts as the later
        /// one, so it stays and nobody walks for the use.
        /// </summary>
        [Test]
        public void OrderAndUse_SameTick_OrderWins([Values] bool isAttack, [Values] bool isUseFirst)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(120f, 3f), At(240f, 5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);

            if (isUseFirst)
            {
                Press(sim, hero, UnitAim(rats[1]));
            }

            QueueOrder(sim, hero, isAttack ? rats[0] : Entity.Null);
            if (!isUseFirst)
            {
                Press(sim, hero, UnitAim(rats[1]));
            }

            sim.Tick();

            AssertNamedRefused(sim, hero, Bolt, mana, "Out of range.");
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(isAttack ? ManualOrderKind.Attack : ManualOrderKind.Move), "the order stays");
        }

        /// <summary>A slower enemy is caught up with on its way; the blow of a short reach goes off and lands while it walks on.</summary>
        [Test]
        public void Unit_WalkingAway_CaughtUp()
        {
            using var sim = AimWorld(ShortBolt());
            var hero = Aimer(sim, Bolt);
            sim.Teleport(hero, new float2(1.5f, 1.5f));
            var rat = Rats(sim, new float2(3.2f, 1.5f))[0];
            sim.AddModifier(rat, StatType.MoveSpeed, -60);
            sim.Tick();
            sim.OrderMove(rat, new float2(9.4f, 1.5f));

            Press(sim, hero, UnitAim(rat));
            WalkUntilUsedOn(sim, hero, Bolt, rat);

            Assert.That(IsWalking(sim, rat), Is.True, "precondition: it still walks");
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>One that keeps just out of reach is followed without a pause until a new order.</summary>
        [Test]
        public void Unit_KeepsOutOfReach_FollowedUntilNewOrder()
        {
            using var sim = AimWorld(ShortBolt());
            var hero = Aimer(sim, Bolt);
            sim.Teleport(hero, new float2(1.5f, 1.5f));
            var rat = Rats(sim, new float2(3.2f, 1.5f))[0];
            sim.Tick();
            int mana = ManaOf(sim, hero);
            sim.OrderMove(rat, new float2(9.4f, 1.5f));

            Press(sim, hero, UnitAim(rat));
            for (int i = 0; i < 20; i++)
            {
                float before = sim.LocalPosition(hero).x;
                sim.Tick();
                Assert.That(sim.LocalPosition(hero).x - before, Is.GreaterThan(0.2f), $"it walks on, tick {i}");
                Assert.That(OrderOf(sim, hero).HasUse, Is.True);
            }

            sim.OrderManualMove(hero, new float2(1.5f, 1.5f));
            AssertDroppedSilently(sim, hero, mana);
        }

        /// <summary>Every new order ends the walk at once and without a word, and nothing is spent.</summary>
        [Test]
        public void Walk_NewOrder_DropsTheUse([Values("move", "attack", "autobattle", "recall", "death")] string change)
        {
            using var sim = AimWorld();
            var (hero, rats, mana) = WalkingToFarRat(sim);
            switch (change)
            {
                case "move":
                    sim.OrderManualMove(hero, At(180f, 2f));
                    Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move));
                    break;

                case "attack":
                    sim.OrderManualAttack(hero, rats[0]);
                    Assert.That(OrderOf(sim, hero).Target, Is.EqualTo(rats[0]));
                    break;

                case "autobattle":
                    sim.SetControlMode(hero, ControlMode.Auto);
                    break;

                case "recall":
                    sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
                    break;

                default:
                    sim.RequestDamage(hero, Lethal);
                    sim.Tick();
                    break;
            }

            if (change == "recall" || change == "death")
            {
                Assert.That(sim.EntityManager.HasComponent<ManualOrder>(hero), Is.False, "no unit, no order");
                Assert.That(sim.RejectionReasons(), Is.Empty);
                return;
            }

            AssertDroppedSilently(sim, hero, mana);
        }

        /// <summary>The player looks elsewhere: the hero walks on and uses the skill on the one named.</summary>
        [Test]
        public void Walk_GroupUnwatched_WalksOnAndUses()
        {
            using var sim = AimWorld();
            var (hero, rats, _) = WalkingToFarRat(sim);

            sim.Observe(Entity.Null);

            WalkUntilUsedOn(sim, hero, Bolt, rats[1]);
        }

        /// <summary>A use that ends unused says why only to a player who watches it: a message over another place would explain nothing.</summary>
        [Test]
        public void Walk_TargetDies_SaysWhyOnlyWhenWatched([Values] bool isWatched)
        {
            using var sim = AimWorld();
            var (hero, rats, mana) = WalkingToFarRat(sim);
            if (!isWatched)
            {
                sim.Observe(Entity.Null);
            }

            Assert.That(OrderOf(sim, hero).HasUse, Is.True, "precondition: still on its way");
            sim.RequestDamage(rats[1], Lethal);
            var said = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                sim.Tick();
                said.AddRange(sim.RejectionReasons());
            }

            Assert.That(said, Is.EqualTo(isWatched ? new[] { HandUseRefusal.NoEnemyThere } : new string[0]));
            Assert.That(OrderOf(sim, hero).HasUse, Is.False);
            AssertNothingSpent(sim, hero, Bolt, mana);
        }

        [Test]
        public void Walk_AnotherUse_ReplacesIt()
        {
            using var sim = AimWorld();
            var (hero, _, mana) = WalkingToFarRat(sim);
            sim.PutOnBar(hero, CrySlot, SlowCry);

            Press(sim, hero, default, CrySlot);
            sim.Tick();

            AssertUsedNow(sim, hero, SlowCry);
            Assert.That(IsWalking(sim, hero), Is.False);
            AssertDroppedSilently(sim, hero, mana, SlowCry);
        }

        /// <summary>A use on another enemy walks to that one, after the walk to the first as if it were the first.</summary>
        [Test]
        public void Walk_UseOnAnother_WalksThere()
        {
            using var sim = AimWorld();
            var (hero, rats, _) = WalkingToFarRat(sim);

            Press(sim, hero, UnitAim(rats[0]));

            WalkUntilUsedOn(sim, hero, Bolt, rats[0]);
        }

        [Test]
        public void Walk_UseRefusedAtTheClick_GoesOn()
        {
            using var sim = AimWorld();
            var (hero, rats, _) = WalkingToFarRat(sim);
            sim.PutOnBar(hero, CrySlot);

            Press(sim, hero, default, CrySlot);
            sim.Tick();
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The skill bar slot is empty." }), "precondition");

            WalkUntilUsedOn(sim, hero, Bolt, rats[1]);
        }

        /// <summary>
        /// Begun in reach, a blow or a shot at the named enemy lands though it left the reach before the impact; the arrow flies
        /// after it. The shorter reach is that of an ordinary blow.
        /// </summary>
        [Test]
        public void Named_LeavesReachDuringWindUp_StillLands([Values(0.5f, BoltRange)] float range, [Values] bool isShot)
        {
            var content = WindUp(Bolt);
            Skill(content, Bolt).Range = range;
            Skill(content, Bolt).ProjectileSpeed = isShot ? 12f : 0f;
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, At(0f, 1.05f))[0];
            Press(sim, hero, UnitAim(rat));
            sim.Tick();
            AssertUsedOn(sim, hero, Bolt, rat);
            Assert.That(Lost(sim, rat), Is.Zero, "precondition: still winding up");

            sim.Teleport(rat, At(45f, 5.5f));
            sim.Tick(20);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>Each hit asks anew: out of reach the second one lands too, in another location it is lost.</summary>
        [Test]
        public void Named_TwoHits_LeavesBetween([Values] bool isElsewhere, [Values] bool isShot)
        {
            var content = TwoHits(Bolt);
            Skill(content, Bolt).ProjectileSpeed = isShot ? 100f : 0f;
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, At(0f, 1.5f))[0];
            sim.Tick();
            Press(sim, hero, UnitAim(rat));
            // The arrow lands in the tick after its launch.
            sim.Tick(2);
            Assert.That((Lost(sim, rat), SwingOf(sim, hero).HitsLeft), Is.EqualTo((Damage, 0)), "precondition: the first landed");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: the second is still to come");

            if (isElsewhere)
            {
                MoveElsewhere(sim, rat);
            }
            else
            {
                sim.Teleport(rat, At(45f, 5.5f));
            }

            TickUntilSwingEnds(sim, hero);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "over");
            // The second arrow's flight.
            sim.Tick(3);

            Assert.That(Lost(sim, rat), Is.EqualTo(isElsewhere ? Damage : 2 * Damage));
        }

        /// <summary>
        /// The area an upgrade gives a blow goes with the named enemy: out of reach it strikes that one and whoever stands beside
        /// it there, not the one beside whom it stood.
        /// </summary>
        [Test]
        public void Named_UpgradedArea_LeavesReachDuringWindUp_LandsAroundIt()
        {
            const string upgrade = "wider";
            var content = WindUp(Bolt);
            content.Skills.Add(new SkillDefinition { Key = upgrade, IsPassive = true, UpgradedSkill = Bolt, ExtraAreaRadius = 1f });
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Bolt);
            sim.SetKnownLevel(hero, upgrade, 1);
            var far = At(45f, 5.5f);
            var rats = Rats(sim, At(0f, 1.5f), far + new float2(-0.9f, 0f), At(0f, 2.4f));
            sim.Tick();
            Press(sim, hero, UnitAim(rats[0]));
            sim.Tick();
            AssertUsedOn(sim, hero, Bolt, rats[0]);

            sim.Teleport(rats[0], far);
            TickUntilLanded(sim);

            AssertArea(sim, hero, Bolt, rats[0]);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage, 0 }));
        }

        /// <summary>Dead or in another location by the impact: the use is wasted, its cooldown and mana spent, and nobody else is struck.</summary>
        [Test]
        public void Named_GoneDuringWindUp_Wasted([Values] bool isDead)
        {
            using var sim = AimWorld(WindUp(Bolt));
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(90f, 1.5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);
            Press(sim, hero, UnitAim(rats[0]));
            sim.Tick();
            AssertUsedOn(sim, hero, Bolt, rats[0]);

            if (isDead)
            {
                Lose(sim, rats[0], "dies");
            }
            else
            {
                MoveElsewhere(sim, rats[0]);
            }

            TickUntilSwingEnds(sim, hero);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "over");
            Assert.That((IsCoolingDown(sim, hero, Bolt), ManaOf(sim, hero) < mana), Is.EqualTo((true, true)), "spent");
            Assert.That(Lost(sim, rats[1]), Is.Zero, "nobody else");
            if (!isDead)
            {
                Assert.That(Lost(sim, rats[0]), Is.Zero);
            }
        }

        /// <summary>The attack order's blow at the very enemy named before is an ordinary one: out of reach it is lost.</summary>
        [Test]
        public void BasicAttack_AfterNamedUse_LostOutOfReach()
        {
            var content = AimSkills();
            Skill(content, "slash").ImpactTicks = WindUpTicks;
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, At(0f, 1.05f))[0];
            Press(sim, hero, UnitAim(rat));
            sim.Tick();
            AssertUsedOn(sim, hero, Bolt, rat);
            sim.OrderManualAttack(hero, rat);
            TickUntilUsed(sim, hero, "slash");
            int lost = Lost(sim, rat);

            sim.Teleport(rat, At(45f, 5.5f));
            TickUntilSwingEnds(sim, hero);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "precondition: over");
            Assert.That(Lost(sim, rat), Is.EqualTo(lost));
        }

        /// <summary>The same skill used by autobattle is lost on an enemy that left its reach.</summary>
        [Test]
        public void Autobattle_LeavesReachDuringWindUp_Lost()
        {
            using var sim = AimWorld(WindUp(Bolt));
            var hero = Aimer(sim, Bolt);
            sim.SetKnownLevel(hero, Bolt, 1);
            sim.PutOnBar(hero, Slot, Bolt, isLooped: true);
            var rat = Rats(sim, At(0f, 1.5f))[0];
            sim.SetControlMode(hero, ControlMode.Auto);
            TickUntilUsed(sim, hero, Bolt);
            int lost = Lost(sim, rat);

            sim.Teleport(rat, At(45f, 5.5f));
            TickUntilSwingEnds(sim, hero);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "precondition: over");
            Assert.That(Lost(sim, rat), Is.EqualTo(lost));
        }

        /// <summary>What ends the use on the way: the hero stops at once, with the reason, and nothing is spent.</summary>
        [TestCase("target dies", "No enemy there.")]
        [TestCase("target leaves", "No enemy there.")]
        [TestCase("mana", "Not enough mana.")]
        [TestCase("cooldown", "Not ready yet.")]
        [TestCase("gear", "Requirements not met.")]
        public void Walk_Impossible_RefusedAtOnce(string change, string reason)
        {
            var content = AimSkills();
            Skill(content, Bolt).Weapons = WeaponType.OneHandedSword;
            using var sim = AimWorld(content);
            var (hero, rats, mana) = WalkingToFarRat(sim);
            var place = sim.LocalPosition(hero);
            switch (change)
            {
                case "target dies":
                    sim.RequestDamage(rats[1], Lethal);
                    sim.Tick();
                    place = sim.LocalPosition(hero);
                    break;

                case "target leaves":
                    MoveElsewhere(sim, rats[1]);
                    break;

                case "mana":
                    mana = Cost - 1;
                    sim.SetMana(hero, mana);
                    break;

                case "cooldown":
                    new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(hero)).SetReadyTick(new ContentId(Bolt), sim.CurrentTick + 100);
                    break;

                default:
                    var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
                    equipment[0] = new EquipmentSlot { Kind = equipment[0].Kind };
                    break;
            }

            sim.Tick();

            AssertRefused(sim, hero, reason);
            Assert.That((ManaOf(sim, hero), SwingOf(sim, hero).SkillId), Is.EqualTo((mana, default(ContentId))));
            Assert.That(IsCoolingDown(sim, hero, Bolt), Is.EqualTo(change == "cooldown"));
            sim.Tick(3);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f), "it stands, and goes on standing");
        }

        /// <summary>In a closed room, but a wall doesn't stop the skill: from beside the wall it reaches.</summary>
        [Test]
        public void ClosedRoom_ReachedFromOutside_WalksUpAndUses([Values] bool isPlace)
        {
            string skill = isPlace ? Blast : Bolt;
            using var sim = AimWorld(ClosedRoom());
            var hero = Aimer(sim, skill);
            var place = new float2(9.5f, 9.5f);
            var rat = Rats(sim, place)[0];
            sim.Tick();

            Press(sim, hero, isPlace ? PlaceAim(sim, place) : UnitAim(rat));
            WalkUntilUsed(sim, hero, skill);
        }

        /// <summary>In a closed room, out of reach from anywhere outside: said at the click, without a step. The order given before goes on.</summary>
        [Test]
        public void NoWayThere_RefusedAtOnce([Values] bool isMoveOrdered)
        {
            var content = ClosedRoom();
            Skill(content, Bolt).Range = 0.5f;
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, new float2(9.5f, 9.5f))[0];
            sim.Tick();
            int mana = ManaOf(sim, hero);
            if (isMoveOrdered)
            {
                sim.OrderManualMove(hero, At(180f, 3f));
            }

            Press(sim, hero, UnitAim(rat));
            sim.Tick();

            AssertNamedRefused(sim, hero, Bolt, mana, "No way there.");
            Assert.That((OrderOf(sim, hero).Kind, IsWalking(sim, hero)), Is.EqualTo((isMoveOrdered ? ManualOrderKind.Move : ManualOrderKind.None, isMoveOrdered)));
        }

        /// <summary>A target in a closed room is still struck when the skill reaches it: a melee blow goes through a wall.</summary>
        [Test]
        public void ClosedRoom_InReach_Used()
        {
            using var sim = AimWorld(ClosedRoom());
            var hero = Aimer(sim, Bolt);
            sim.Teleport(hero, new float2(6.5f, 9.5f));
            var rat = Rats(sim, new float2(9.5f, 9.5f))[0];
            sim.Tick();

            Press(sim, hero, UnitAim(rat));
            sim.Tick();

            AssertUsedOn(sim, hero, Bolt, rat);
        }

        /// <summary>
        /// A search that fails though the two are connected (a budget of one cell closes only the start) is tried once more, after
        /// RepathIntervalTicks: a second failure ends the use, a way found meanwhile goes on.
        /// </summary>
        [Test]
        public void SearchFails_TriedOnceMore([Values] bool isPlace, [Values] bool isFoundThen)
        {
            string skill = isPlace ? Fireball : Bolt;
            using var sim = AimWorld();
            var hero = Aimer(sim, skill);
            var rat = Rats(sim, At(0f, 4.2f))[0];
            sim.Teleport(hero, At(180f, 4f));
            sim.Tick();
            int mana = ManaOf(sim, hero);
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);

            Press(sim, hero, isPlace ? PlaceAim(sim, At(0f, 4.2f)) : UnitAim(rat));
            sim.Tick();
            var failed = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That((failed.PathFailed, failed.SearchTick), Is.EqualTo((true, sim.CurrentTick)), "precondition: the first search failed");
            if (isFoundThen)
            {
                sim.SetSearchBudget(budget);
            }

            while (sim.CurrentTick < failed.RepathTick)
            {
                sim.Tick();
                Assert.That((OrderOf(sim, hero).HasUse, sim.RejectionReasons().Length), Is.EqualTo((true, 0)), $"it still waits, tick {sim.CurrentTick}");
            }

            if (isFoundThen)
            {
                WalkUntilUsed(sim, hero, skill);
                Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(isPlace ? Entity.Null : rat));
                return;
            }

            sim.Tick();
            AssertNamedRefused(sim, hero, skill, mana, "No way there.");
        }

        /// <summary>
        /// A shot at a named enemy behind a wall: the hero walks until its line is clear, in range or not at first, and shoots.
        /// </summary>
        [TestCase(3f)]
        [TestCase(4.1f)]
        public void Unit_BehindWall_WalksToClearLine(float distance)
        {
            var content = AimSkills();
            Skill(content, Fireball).AreaRadius = 0f;
            Skill(content, Fireball).Range = 3f;
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(7, 5));
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Fireball);
            // To the left in the open, to the right behind the wall.
            var rats = Rats(sim, At(180f, 3f), At(0f, distance));
            sim.Tick();

            Press(sim, hero, UnitAim(rats[1]));
            WalkUntilUsedOn(sim, hero, Fireball, rats[1]);

            Assert.That(OnlyProjectile(sim).Target, Is.EqualTo(rats[1]));
        }

        /// <summary>The same for a skill that doesn't fly but asks for a clear line.</summary>
        [Test]
        public void LinedBolt_UnitBehindWall_WalksToClearLine()
        {
            var content = Walled();
            Skill(content, Bolt).NeedsClearLine = true;
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Bolt);
            var rat = Rats(sim, At(0f, 3f))[0];
            sim.Tick();

            Press(sim, hero, UnitAim(rat));

            WalkUntilUsedOn(sim, hero, Bolt, rat);
        }

        /// <summary>The use waits for a swing and the named enemy walks off or steps behind a wall: the hero walks after it.</summary>
        [Test]
        public void Unit_LeavesWhileWaiting_WalksAfterIt([Values("walks off", "hides")] string change)
        {
            using var sim = AimWorld(WalledFireball());
            var (hero, named, _) = FireballWaiting(sim);

            Lose(sim, named, change);
            TickUntilSwingEnds(sim, hero);
            Assert.That(OrderOf(sim, hero).HasUse, Is.True, "precondition: it waited for the swing");

            WalkUntilUsedOn(sim, hero, Fireball, named);
        }

        /// <summary>
        /// An order of the same tick is the later one: the use goes off only from where the hero stands. The order stays.
        /// </summary>
        [TestCase("walks off", "Out of range.")]
        [TestCase("hides", "No clear shot.")]
        public void Unit_OutOfReach_OrderOfTheSameTick_Refused(string change, string reason)
        {
            using var sim = AimWorld(WalledFireball());
            var hero = Aimer(sim, Fireball);
            var rats = Rats(sim, At(120f, 1.5f), At(270f, 0.9f));
            var (named, ordered) = (rats[0], rats[1]);
            Lose(sim, named, change);
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, UnitAim(named));
            sim.OrderManualAttack(hero, ordered);

            AssertNamedRefused(sim, hero, Fireball, mana, reason);
            Assert.That(OrderOf(sim, hero).Target, Is.EqualTo(ordered), "the order stays");
        }

        /// <summary>A move order leaves the cast alone and drops the use that waits for it, in reach or not, without a word.</summary>
        [Test]
        public void Unit_Waiting_MoveOrder_DropsTheUse([Values] bool isInReach)
        {
            using var sim = AimWorld(WalledFireball());
            var (hero, named, mana) = FireballWaiting(sim);
            if (!isInReach)
            {
                Lose(sim, named, "walks off");
            }

            sim.OrderManualMove(hero, At(270f, 3f));

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "it casts on");
            AssertDroppedSilently(sim, hero, mana, usedInstead: SlowCry, skill: Fireball);
            Assert.That(sim.LocalPosition(hero).y, Is.LessThan(At(270f, 0.5f).y), "on its way");
        }

        /// <summary>The use waits for a swing and the named enemy dies meanwhile.</summary>
        [Test]
        public void Unit_DiesWhileWaiting_Refused()
        {
            using var sim = AimWorld(WalledFireball());
            var (hero, named, mana) = FireballWaiting(sim);

            Lose(sim, named, "dies");
            TickUntilUseEnds(sim, hero);

            AssertNamedRefused(sim, hero, Fireball, mana, "No enemy there.");
        }

        /// <summary>A fireball that takes one enemy, and a wall on cell (7, 5).</summary>
        private ContentDefinitions WalledFireball()
        {
            var content = AimSkills();
            Skill(content, Fireball).AreaRadius = 0f;
            BlockCell(content);
            return content;
        }

        /// <summary>A wall on cell (7, 5), two to the right of the arena's middle.</summary>
        private ContentDefinitions Walled()
        {
            var content = AimSkills();
            BlockCell(content);
            return content;
        }

        private void BlockCell(ContentDefinitions content)
        {
            Block(content, new int2(7, 5));
        }

        private void Block(ContentDefinitions content, params int2[] cells)
        {
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(cells);
        }

        /// <summary>A pond by the arena's right edge, (6, 3) to (8, 7); one can walk all around it.</summary>
        private ContentDefinitions Pond()
        {
            var content = AimSkills();
            AddWater(content, from: new int2(6, 3), to: new int2(8, 7));
            return content;
        }

        /// <summary>Deep water on every cell of the arena between these two, both among them.</summary>
        private void AddWater(ContentDefinitions content, int2 from, int2 to)
        {
            var size = to - from + 1;
            var cells = Enumerable.Range(0, size.x * size.y).Select(i => from + new int2(i % size.x, i / size.x)).ToArray();
            new TestContent().AddLow(content.Locations.Find(location => location.Key == Arena), cells);
        }

        /// <summary>The hero swings, and a fireball at the named rat, in reach, waits; another rat is in reach too.</summary>
        private (Entity Hero, Entity Named, int Mana) FireballWaiting(SimTestWorld sim)
        {
            var hero = Aimer(sim, Fireball);
            var rats = Rats(sim, At(180f, 2f), At(120f, 1.5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);
            StartSwing(sim, hero);
            Press(sim, hero, UnitAim(rats[1]));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).UseAim.Unit, Is.EqualTo(rats[1]), "precondition: it waits");
            return (hero, rats[1], mana);
        }

        /// <summary>One of the own group, the user, and an enemy of another location are no enemy to strike here.</summary>
        [Test]
        public void Unit_NoEnemyHere_Refused([Values("friend", "user", "far enemy")] string named)
        {
            using var sim = AimWorld();
            var hero = sim.Hire("hero", "warrior");
            var friend = sim.Hire("friend", "warrior");
            Send(sim, hero, friend);
            sim.PutOnBar(hero, Slot, Bolt);
            sim.Teleport(friend, At(180f, 1.5f));
            Rats(sim, At(0f, 2f));
            var farEnemy = sim.SpawnEnemy("rat", "cellar", Center);
            sim.Tick();
            int mana = ManaOf(sim, hero);
            var unit = named switch
            {
                "friend" => friend,
                "user" => hero,
                _ => farEnemy,
            };

            Press(sim, hero, UnitAim(unit));
            sim.Tick();

            AssertNamedRefused(sim, hero, Bolt, mana, "No enemy there.");
        }

        /// <summary>An aimed skill takes only a place: without one it goes nowhere, whoever is named or near.</summary>
        [Test]
        public void AimedSkill_NoPlace_RefusedAndNothingSpent([Values(Sweep, Blast, Fireball)] string skill, [Values(AimKind.None, AimKind.Unit)] AimKind kind)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, skill);
            var rats = Rats(sim, At(0f, 1.5f), At(180f, 1.8f));
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, new SkillAim { Kind = kind, Unit = rats[1] });
            sim.Tick();

            AssertNamedRefused(sim, hero, skill, mana, "Not ready yet.");
        }

        /// <summary>A skill on one enemy takes only the one named: with none, or a place, the game picks nobody.</summary>
        [Test]
        public void PlainSkill_NobodyNamed_RefusedAndNothingSpent([Values] AimKind kind, [Values] bool isAttackOrdered)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(180f, 2.5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);
            if (isAttackOrdered)
            {
                sim.Queue(new ManualAttackRequest { Character = hero, Target = rats[0] });
            }

            Press(sim, hero, new SkillAim { Kind = kind, Place = sim.ToWorld(Arena, At(180f, 2.5f)) });
            sim.Tick();

            AssertNamedRefused(sim, hero, Bolt, mana, "Not ready yet.");
        }

        [Test]
        public void BladeStorm_AimIgnored([Values] AimKind kind)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, AreaContent.Spin);
            var rats = Rats(sim, At(0f, 1.3f), At(180f, 1.5f));
            sim.Tick();

            Press(sim, hero, new SkillAim { Kind = kind, Unit = rats[1], Place = sim.ToWorld(Arena, At(180f, 4f)) });
            sim.Tick();

            AssertUsedOn(sim, hero, AreaContent.Spin, rats[0], AimKind.None);
            AssertArea(sim, hero, AreaContent.Spin, hero);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
        }

        /// <summary>An aim doesn't let Blade storm go with nobody around.</summary>
        [Test]
        public void BladeStorm_Place_NobodyAround_Refused()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, AreaContent.Spin);

            Press(sim, hero, PlaceAim(sim, At(0f, 1f)));
            sim.Tick();

            AssertRefused(sim, hero, "No target in range.");
        }

        [TestCase(float.NaN, 0f)]
        [TestCase(0f, float.NaN)]
        [TestCase(float.PositiveInfinity, 0f)]
        [TestCase(0f, float.NegativeInfinity)]
        [TestCase(1e20f, 0f, Description = "finite, but its distance is not")]
        public void NotFinite_Refused(float x, float y)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            Rats(sim, At(0f, 1.5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, new SkillAim { Kind = AimKind.Place, Place = new float2(x, y) });
            sim.Tick();

            AssertRefused(sim, hero, "Nothing to aim at.");
            AssertNothingSpent(sim, hero, Sweep, mana);
        }

        /// <summary>Of two uses that differ only by the aim the one first by its place stays, whatever the order of the clicks.</summary>
        [Test]
        public void TwoAims_SameTick_Deterministic([Values] bool isReversed)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var aims = new[] { PlaceAim(sim, At(0f, 1f)), PlaceAim(sim, At(180f, 1f)) };

            Press(sim, hero, aims[isReversed ? 1 : 0]);
            Press(sim, hero, aims[isReversed ? 0 : 1]);
            sim.Tick();

            Assert.That(math.distance(SwingOf(sim, hero).Direction, new float2(-1f, 0f)), Is.LessThan(0.001f), "the lower x");
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
        }

        /// <summary>Two named enemies are told apart by their PersistentId, never by their entity.</summary>
        [Test]
        public void TwoUnits_SameTick_LowerIdTaken([Values] bool isReversed)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 2.5f), At(180f, 1.5f));
            sim.Tick();

            Press(sim, hero, UnitAim(rats[isReversed ? 1 : 0]));
            Press(sim, hero, UnitAim(rats[isReversed ? 0 : 1]));
            sim.Tick();

            AssertUsedNow(sim, hero, Bolt);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rats[0]));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
        }

        /// <summary>The use that names something stays, whatever the order of the clicks.</summary>
        [Test]
        public void AimedAndPlain_SameTick_AimedTaken([Values] bool isReversed)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(180f, 2.5f));
            sim.Tick();

            Press(sim, hero, isReversed ? UnitAim(rats[1]) : default);
            Press(sim, hero, isReversed ? default : UnitAim(rats[1]));
            sim.Tick();

            AssertUsedNow(sim, hero, Bolt);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rats[1]));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Not ready yet." }));
        }

        [Test]
        public void ModeChange_DropsAim()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            StartSwing(sim, hero);
            Press(sim, hero, PlaceAim(sim, At(0f, 1f)));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).UseAim.Kind, Is.EqualTo(AimKind.Place), "precondition: it waits");

            sim.SetControlMode(hero, ControlMode.Auto);
            sim.SetControlMode(hero, ControlMode.Manual);

            Assert.That((OrderOf(sim, hero).HasUse, OrderOf(sim, hero).UseAim.Kind), Is.EqualTo((false, AimKind.None)));
            sim.Tick(2 * CryTicks);
            Assert.That(SwingOf(sim, hero).SkillId, Is.EqualTo(new ContentId(SlowCry)), "never used");
        }

        /// <summary>The attack order ends with its target while the use waits: the aim waits on with it.</summary>
        [Test]
        public void OrderEnds_WhileWaiting_KeepsAim()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var rat = Rats(sim, At(0f, 1.5f))[0];
            sim.Tick();
            StartSwing(sim, hero);
            sim.OrderManualAttack(hero, rat);
            Press(sim, hero, PlaceAim(sim, At(90f, 1f)));
            sim.Tick();
            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).HasUse), Is.EqualTo((ManualOrderKind.Attack, true)), "precondition: ordered, and the later use waits");

            sim.RequestDamage(rat, Lethal);
            sim.Tick(2);
            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).HasUse), Is.EqualTo((ManualOrderKind.None, true)), "precondition: the order is over, the use waits");
            TickUntilUsed(sim, hero, Sweep);

            Assert.That(math.distance(SwingOf(sim, hero).Direction, new float2(0f, 1f)), Is.LessThan(0.001f));
        }

        /// <summary>
        /// The area skills, shoot, which bursts, and bolt, each for Cost mana; and a battle cry that swings for CryTicks.
        /// </summary>
        private ContentDefinitions AimSkills()
        {
            var content = new ShootContent().Add(AreaSkills(), range: FireballRange);
            content.Skills.Add(new SkillDefinition { Key = Bolt, Target = SkillTarget.Enemy, Range = BoltRange, CooldownTicks = 10, DamagePercent = 100 });
            Skill(content, Fireball).AreaRadius = 1f;
            Skill(content, SlowCry).ImpactTicks = CryTicks;
            foreach (string key in new[] { Sweep, Blast, Fireball, Bolt })
            {
                Skill(content, key).ManaCost = Cost;
            }

            return content;
        }

        /// <summary>The bolt with the reach of an ordinary blow.</summary>
        private ContentDefinitions ShortBolt()
        {
            var content = AimSkills();
            Skill(content, Bolt).Range = 0.5f;
            return content;
        }

        /// <summary>The arena with its corner cell (9, 9) walled off.</summary>
        private ContentDefinitions ClosedRoom()
        {
            var content = AimSkills();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(new[] { new int2(8, 8), new int2(8, 9), new int2(9, 8) });
            return content;
        }

        private ContentDefinitions TwoHits(string key)
        {
            var content = AimSkills();
            var skill = Skill(content, key);
            (skill.HitCount, skill.HitIntervalTicks) = (2, HitInterval);
            return content;
        }

        private ContentDefinitions WindUp(string key)
        {
            var content = AimSkills();
            Skill(content, key).ImpactTicks = WindUpTicks;
            return content;
        }

        /// <summary>A world where characters decide and enemies don't.</summary>
        private SimTestWorld AimWorld(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? AimSkills(), enemyDecisions: false);
        }

        /// <summary>A warrior alone in the middle of the arena, on manual control, with this skill in Slot.</summary>
        private Entity Aimer(SimTestWorld sim, string skill)
        {
            var hero = sim.Hire("hero", "warrior");
            Send(sim, hero);
            sim.PutOnBar(hero, Slot, skill);
            return hero;
        }

        /// <summary>The same by the arena's left edge, once walls and water are in the physics world (its second tick).</summary>
        private Entity ShoreAimer(SimTestWorld sim, string skill)
        {
            var hero = Aimer(sim, skill);
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            sim.Tick(3);
            return hero;
        }

        /// <summary>Sends the characters to the arena as the watched group, on manual control, the first one to its middle.</summary>
        private void Send(SimTestWorld sim, params Entity[] characters)
        {
            var group = sim.CreateGroup(characters);
            foreach (var character in characters)
            {
                sim.SetAutoAttack(character, false);
                sim.SetControlMode(character, ControlMode.Manual);
            }

            sim.Observe(group);
            sim.SendGroup(group, Arena);
            sim.Teleport(characters[0], Center);
            sim.Tick();
        }

        private SkillAim PlaceAim(SimTestWorld sim, float2 localPlace)
        {
            return new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Arena, localPlace) };
        }

        private SkillAim UnitAim(Entity unit)
        {
            return new SkillAim { Kind = AimKind.Unit, Unit = unit };
        }

        /// <summary>The rat dies, walks out of the fireball's reach or steps behind the wall on cell (7, 5).</summary>
        private void Lose(SimTestWorld sim, Entity rat, string change)
        {
            switch (change)
            {
                case "dies":
                    sim.RequestDamage(rat, Lethal);
                    sim.Tick();
                    Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: dead");
                    break;

                case "walks off":
                    sim.Teleport(rat, At(45f, 5.5f));
                    break;

                default:
                    sim.Teleport(rat, At(0f, 3f));
                    break;
            }
        }

        /// <summary>The unit goes on living in the field.</summary>
        private void MoveElsewhere(SimTestWorld sim, Entity unit)
        {
            var field = sim.EntityManager.GetComponentData<Location>(sim.GetLocation("field"));
            sim.EntityManager.SetSharedComponent(unit, new LocationId { Index = field.Index });
            sim.Teleport(unit, new float2(9.5f, 5.5f));
        }

        /// <summary>Queues the use of Slot with this aim.</summary>
        private void Press(SimTestWorld sim, Entity hero, SkillAim aim, int slot = Slot)
        {
            var seen = sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[slot];
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = slot, SkillId = seen.SkillId, ItemId = seen.ItemId, Aim = aim });
        }

        /// <summary>Starts a battle cry, which swings for CryTicks.</summary>
        private void StartSwing(SimTestWorld sim, Entity hero)
        {
            sim.PutOnBar(hero, CrySlot, SlowCry);
            Press(sim, hero, default, CrySlot);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it swings");
        }

        /// <summary>
        /// A hero with a sword on its way to the second rat, a few ticks after the press; the first one is out of reach too, on the
        /// other side.
        /// </summary>
        private (Entity Hero, Entity[] Rats, int Mana) WalkingToFarRat(SimTestWorld sim)
        {
            var hero = Aimer(sim, Bolt);
            sim.Equip(hero, "iron_sword", 0);
            sim.Teleport(hero, new float2(4.5f, 5.5f));
            var rats = Rats(sim, new float2(0.5f, 5.5f), new float2(9.5f, 5.5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);
            Press(sim, hero, UnitAim(rats[1]));
            sim.Tick(2);
            Assert.That((OrderOf(sim, hero).HasUse, IsWalking(sim, hero)), Is.EqualTo((true, true)), $"precondition: on its way; refusals: {string.Join(" ", sim.RejectionReasons())}");
            return (hero, rats, mana);
        }

        private void WalkUntilUsedOn(SimTestWorld sim, Entity hero, string skill, Entity target)
        {
            WalkUntilUsed(sim, hero, skill);
            AssertUsedOn(sim, hero, skill, target);
        }

        /// <summary>
        /// Ticks until the hero uses the skill: it walks in every tick before, without a pause, another skill, a refusal or anything
        /// spent, and what the use costs is spent only then.
        /// </summary>
        private void WalkUntilUsed(SimTestWorld sim, Entity hero, string skill)
        {
            int mana = ManaOf(sim, hero);
            uint lastSwing = SwingOf(sim, hero).StartTick;
            int walked = 0;
            for (; walked < 60; walked++)
            {
                var place = sim.LocalPosition(hero);
                sim.Tick();
                if (SwingOf(sim, hero).StartTick != lastSwing)
                {
                    break;
                }

                Assert.That(sim.RejectionReasons(), Is.Empty, $"tick {walked}");
                Assert.That(IsWalking(sim, hero), Is.True, $"it walks, tick {walked}");
                Assert.That(math.distance(sim.LocalPosition(hero), place), Is.GreaterThan(0.02f), $"it gets on, tick {walked}");
                AssertNothingSpent(sim, hero, skill, mana);
            }

            Assert.That(walked, Is.GreaterThan(0), "it had to walk");
            AssertUsedNow(sim, hero, skill);
            AssertSpent(sim, hero, skill, mana);
        }

        /// <summary>The use is over without a word and never goes off later; what the hero does since, it does without it.</summary>
        private void AssertDroppedSilently(SimTestWorld sim, Entity hero, int manaBefore, string? usedInstead = null, string skill = Bolt)
        {
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(OrderOf(sim, hero).HasUse, Is.False, "nothing waits");
            for (int i = 0; i < 30; i++)
            {
                sim.Tick();
                Assert.That(SwingOf(sim, hero).SkillId, Is.Not.EqualTo(new ContentId(skill)));
            }

            AssertNothingSpent(sim, hero, skill, manaBefore);
            if (usedInstead != null)
            {
                Assert.That(SwingOf(sim, hero).SkillId, Is.EqualTo(new ContentId(usedInstead)));
            }
        }

        /// <summary>Queues an attack order on the enemy, or with none a move order.</summary>
        private void QueueOrder(SimTestWorld sim, Entity hero, Entity enemy)
        {
            if (enemy != Entity.Null)
            {
                sim.Queue(new ManualAttackRequest { Character = hero, Target = enemy });
                return;
            }

            sim.Queue(new ManualMoveRequest { Character = hero, Position = sim.ToWorld(Arena, At(180f, 3f)) });
        }

        /// <summary>As a tick of yielding leaves it: a quarter of a tile short of the shore cell (4, 5), without velocity.</summary>
        private void HoldBesideTheStand(SimTestWorld sim, Entity hero)
        {
            sim.Teleport(hero, new float2(4.25f, 5.5f));
            sim.EntityManager.SetComponentData(hero, default(PhysicsVelocity));
        }

        /// <summary>Stands there for so many ticks, and its use still waits after each.</summary>
        private void StandBesideTheStand(SimTestWorld sim, Entity hero, int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                HoldBesideTheStand(sim, hero);
                sim.Tick();
                Assert.That(sim.RejectionReasons(), Is.Empty, $"tick {tick}");
                Assert.That(OrderOf(sim, hero).HasUse, Is.True, $"tick {tick}");
            }
        }

        /// <summary>The hero walks to this place of the arena to use the waiting skill from it.</summary>
        private void AssertStand(SimTestWorld sim, Entity hero, float2 stand)
        {
            var chosen = StandOf(sim, hero);
            Assert.That((chosen.Answer, chosen.Place), Is.EqualTo((StandAnswer.Stand, sim.ToWorld(Arena, stand))), $"refusals: {string.Join(" ", sim.RejectionReasons())}");
            Assert.That(IsWalking(sim, hero), Is.True);
        }

        private ChosenStand StandOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<ChosenStand>(hero);
        }

        private bool IsWalking(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
        }

        private void TickUntilSwingEnds(SimTestWorld sim, Entity hero)
        {
            for (int i = 0; i < 2 * CryTicks && sim.EntityManager.IsComponentEnabled<Swing>(hero); i++)
            {
                sim.Tick();
            }
        }

        private void TickUntilUseEnds(SimTestWorld sim, Entity hero)
        {
            for (int i = 0; i < 2 * CryTicks && OrderOf(sim, hero).HasUse; i++)
            {
                sim.Tick();
            }
        }

        private void TickUntilUsed(SimTestWorld sim, Entity hero, string skill)
        {
            for (int i = 0; i < 2 * CryTicks && SwingOf(sim, hero).SkillId != new ContentId(skill); i++)
            {
                sim.Tick();
            }

            AssertUsedNow(sim, hero, skill);
        }

        private void TickUntilLanded(SimTestWorld sim)
        {
            for (int i = 0; i < 10 && Areas(sim).Length == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(Areas(sim), Is.Not.Empty, "it burst");
        }

        private Projectile OnlyProjectile(SimTestWorld sim)
        {
            var projectiles = sim.Projectiles();
            Assert.That(projectiles, Has.Length.EqualTo(1));
            return sim.EntityManager.GetComponentData<Projectile>(projectiles[0]);
        }

        private int ManaOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Mana>(hero).Current;
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(hero);
        }

        /// <summary>The hero's last swing; it keeps its values once it has landed.</summary>
        private Swing SwingOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Swing>(hero);
        }

        private void AssertUsedNow(SimTestWorld sim, Entity hero, string skill)
        {
            var swing = SwingOf(sim, hero);
            Assert.That((swing.SkillId, swing.StartTick), Is.EqualTo((new ContentId(skill), sim.CurrentTick)), $"{skill} used in this tick; refusals: {string.Join(" ", sim.RejectionReasons())}");
        }

        /// <summary>Used in this tick on this enemy, by default as one the player named by hand.</summary>
        private void AssertUsedOn(SimTestWorld sim, Entity hero, string skill, Entity target, AimKind aim = AimKind.Unit)
        {
            AssertUsedNow(sim, hero, skill);
            Assert.That((SwingOf(sim, hero).Target, SwingOf(sim, hero).Aim.Kind), Is.EqualTo((target, aim)));
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        private void AssertSpent(SimTestWorld sim, Entity hero, string skill, int manaBefore)
        {
            Assert.That((IsCoolingDown(sim, hero, skill), ManaOf(sim, hero)), Is.EqualTo((true, manaBefore - Cost)));
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        private void AssertNothingSpent(SimTestWorld sim, Entity hero, string skill, int manaBefore)
        {
            Assert.That((IsCoolingDown(sim, hero, skill), ManaOf(sim, hero)), Is.EqualTo((false, manaBefore)));
        }

        /// <summary>The use on the named unit is refused with this reason and spends nothing, and nobody else is struck.</summary>
        private void AssertNamedRefused(SimTestWorld sim, Entity hero, string skill, int manaBefore, string reason)
        {
            AssertRefused(sim, hero, reason);
            AssertNothingSpent(sim, hero, skill, manaBefore);
            Assert.That(SwingOf(sim, hero).SkillId, Is.Not.EqualTo(new ContentId(skill)));
        }

        private void AssertRefused(SimTestWorld sim, Entity hero, string reason)
        {
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That(OrderOf(sim, hero).HasUse, Is.False, "nothing waits");
        }

        /// <summary>One round area landed in this tick with its middle at this place of the arena.</summary>
        private void AssertLandedAt(SimTestWorld sim, Entity source, string skill, float2 place)
        {
            var areas = Areas(sim);
            Assert.That(areas, Has.Length.EqualTo(1));
            Assert.That((areas[0].Source, areas[0].SkillId), Is.EqualTo((source, new ContentId(skill))));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, place)), Is.LessThan(0.01f), $"its middle: {areas[0].Position}");
            Assert.That((areas[0].Direction, areas[0].IsShot), Is.EqualTo((float2.zero, skill == Fireball)));
        }
    }
}
