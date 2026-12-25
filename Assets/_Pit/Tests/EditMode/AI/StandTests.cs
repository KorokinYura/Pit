#nullable enable
using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// Whoever can reach its target from its own side of a stream or a fence goes to the nearest place it can do so from, by an attack
    /// order and by a slot used by hand. The heroes are on manual control in the watched group, west of a stream three tiles wide (the
    /// columns 7 to 9) with a ford in the lowest row, so the way round from <see cref="Bank"/> to <see cref="Across"/> is about 24 tiles.
    /// The bow and the skills reach 6 tiles, edge to edge. Enemies don't decide.
    /// </summary>
    public sealed class StandTests
    {
        private const string Field = "field";
        private const string Rain = "rain";
        private const string Mend = "mend";
        private const string Longshot = "longshot";
        private const float LongRange = 9f;
        private const int Slot = 1;
        /// <summary>The first column of the far bank.</summary>
        private const float FarBank = 10f;
        private static readonly float2 Bank = new float2(2.5f, 10.5f);
        private static readonly float2 Across = new float2(12.5f, 10.5f);
        /// <summary>The cell on the own shore nearest to <see cref="Bank"/> that has <see cref="Across"/> in range.</summary>
        private static readonly float2 Shore = new float2(6.5f, 10.5f);
        private static readonly float2 BehindGaps = new float2(12.5f, 8.6f);
        private static readonly float2 SecondGap = new float2(6.5f, 7.5f);

        [Test]
        public void Order_AcrossTheStream_StepsToTheShore_Shoots()
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);

            sim.OrderManualAttack(archer, rat);

            AssertUsedFromTheShore(sim, archer, BowContent.Shot, rat);
        }

        [Test]
        public void NamedSkill_AcrossTheStream_StepsToTheShore_Used()
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);

            Press(sim, archer, ShootContent.Shoot, UnitAim(rat));

            AssertUsedFromTheShore(sim, archer, ShootContent.Shoot, rat);
        }

        [Test]
        public void Heal_AcrossTheStream_StepsToTheShore_Used()
        {
            using var sim = NewSim(WithStream());
            var heroes = Heroes(sim, Bank, Across);

            Press(sim, heroes[0], Mend, UnitAim(heroes[1]));

            AssertUsedFromTheShore(sim, heroes[0], Mend, heroes[1]);
        }

        [Test]
        public void Raise_AcrossTheStream_StepsToTheShore_Used([Values] bool isScroll)
        {
            // The scroll reaches 2 tiles: over one of water, not over three.
            using var sim = NewSim(isScroll ? WithWater(new int2(7, 1), new int2(7, 19)) : WithStream());
            var heroes = Heroes(sim, Bank, isScroll ? new float2(8.5f, 10.5f) : new float2(11.5f, 10.5f));
            sim.RequestDamage(heroes[1], 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True, "precondition: dead");
            if (isScroll)
            {
                sim.Give(heroes[0], ReviveContent.Scroll, 1);
                Press(sim, heroes[0], null, UnitAim(heroes[1]), ReviveContent.Scroll);
            }
            else
            {
                sim.Equip(heroes[0], ReviveContent.Wand, 0);
                sim.SetKnownLevel(heroes[0], ReviveContent.Resurrection, 1);
                Press(sim, heroes[0], ReviveContent.Resurrection, UnitAim(heroes[1]));
            }

            AssertUsedFromTheShore(sim, heroes[0], isScroll ? ReviveContent.ReadScroll : ReviveContent.Resurrection, heroes[1]);
        }

        /// <summary>From the own shore the rat is out of range: the archer goes round, and shoots once it has it in range.</summary>
        [Test]
        public void NoStandOnThisSide_GoesRound()
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(17.5f, 10.5f));

            sim.OrderManualAttack(archer, rat);

            AssertGoesRound(sim, archer, BowContent.Shot, rat);
        }

        /// <summary>Without a ford there is no way at all, and it still shoots.</summary>
        [Test]
        public void CutOff_ButAStand_Used([Values] bool isOrder)
        {
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(9, 19)));
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);
            if (isOrder)
            {
                sim.OrderManualAttack(archer, rat);
            }
            else
            {
                Press(sim, archer, ShootContent.Shoot, UnitAim(rat));
            }

            AssertUsedFromTheShore(sim, archer, isOrder ? BowContent.Shot : ShootContent.Shoot, rat);
        }

        [Test]
        public void CutOff_None_Refused()
        {
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(9, 19)));
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(17.5f, 10.5f));

            Press(sim, archer, ShootContent.Shoot, UnitAim(rat));
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "No way there." }));
            Assert.That((sim.EntityManager.GetComponentData<ManualOrder>(archer).HasUse, IsWalking(sim, archer)), Is.EqualTo((false, false)));
            Assert.That(StandOf(sim, archer), Is.EqualTo(default(ChosenStand)));
        }

        /// <summary>An attack order goes on trying, more and more seldom: after 5, 10, 20, 40, 80 and then every 100 ticks.</summary>
        [Test]
        public void CutOff_None_OrderStays_AskedMoreAndMoreSeldom()
        {
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(9, 19)));
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(17.5f, 10.5f));
            sim.OrderManualAttack(archer, rat);

            int searches = CountSearches(sim, 200, () => { });

            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(archer).Target, Is.EqualTo(rat));
            Assert.That(math.distance(sim.LocalPosition(archer), Bank), Is.LessThan(0.01f), "it stands");
            Assert.That(searches, Is.InRange(4, 6));
        }

        /// <summary>A sword has to be beside its enemy, and asks for no stand.</summary>
        [Test]
        public void Melee_GoesRound()
        {
            using var sim = NewSim(WithStream());
            var warrior = Heroes(sim, Bank)[0];
            var rat = Rat(sim, Across);
            sim.OrderManualAttack(warrior, rat);

            AssertGoesRound(sim, warrior, "slash", rat, searches: 0);
        }

        [Test]
        public void Charge_GoesRound()
        {
            using var sim = NewSim(WithStream());
            var runner = Heroes(sim, Bank)[0];
            var rat = Rat(sim, Across);

            Press(sim, runner, ChargeContent.Charge, UnitAim(rat));
            int searches = CountSearches(sim, 300, () => { }, () => sim.EntityManager.IsComponentEnabled<Charge>(runner));

            Assert.That(sim.EntityManager.IsComponentEnabled<Charge>(runner), Is.True, $"it is at {sim.LocalPosition(runner)}");
            Assert.That((sim.LocalPosition(runner).x > FarBank - 1f, searches), Is.EqualTo((true, 0)));
        }

        /// <summary>Round a tree the way is hardly longer: nothing is asked.</summary>
        [Test]
        public void LoneTree_NothingAsked()
        {
            var content = Open();
            FieldOf(content).BlockedCells.Add(new int2(6, 10));
            using var sim = NewSim(content);
            var archer = Archer(sim, new float2(1.5f, 10.5f));
            var rat = Rat(sim, new float2(14.5f, 10.5f));
            sim.OrderManualAttack(archer, rat);
            uint before = SwingOf(sim, archer).StartTick;

            int searches = CountSearches(sim, 100, () => { }, () => SwingOf(sim, archer).StartTick != before);

            Assert.That((SwingOf(sim, archer).Target, searches), Is.EqualTo((rat, 0)));
        }

        /// <summary>The path search runs out before it finds the ford: the way isn't known, and the shore is found all the same.</summary>
        [Test]
        public void FarOrder_StillTarget_FindsTheShore()
        {
            using var sim = NewSim(WithWater(new int2(27, 1), new int2(29, 39), size: 40));
            var archer = Archer(sim, new float2(2.5f, 20.5f));
            var rat = Rat(sim, new float2(32.5f, 20.5f));
            sim.SetSearchBudget(60);
            sim.OrderManualAttack(archer, rat);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(archer).IsPartial, Is.True, "precondition: the path ends short");

            float walked = WalkUntilUsed(sim, archer, BowContent.Shot);

            Assert.That(sim.LocalPosition(archer).x, Is.LessThan(27f));
            Assert.That(walked, Is.LessThan(25f));
        }

        /// <summary>
        /// The search for a stand runs out too: nothing is known, so the archer walks on and asks again every few ticks, as each step
        /// brings it nearer to a stand it could find.
        /// </summary>
        [Test]
        public void SearchRanOut_AsksAgain()
        {
            using var sim = NewSim(WithWater(new int2(27, 1), new int2(29, 39), size: 40));
            var archer = Archer(sim, new float2(2.5f, 20.5f));
            var rat = Rat(sim, new float2(32.5f, 20.5f));
            sim.SetSearchBudget(12);
            SetStandBudget(sim, 12);
            sim.OrderManualAttack(archer, rat);
            sim.Tick();
            Assert.That(StandOf(sim, archer).Answer, Is.EqualTo(StandAnswer.NotKnown), "precondition: it ran out");
            uint before = SwingOf(sim, archer).StartTick;

            int longest = 0;
            CountSearches(sim, 200, () => longest = math.max(longest, StandOf(sim, archer).Answer == StandAnswer.NotKnown ? (int)(StandOf(sim, archer).AskAgainTick - sim.CurrentTick) : 0), () => SwingOf(sim, archer).StartTick != before);

            Assert.That((SwingOf(sim, archer).Target, sim.LocalPosition(archer).x < 27f), Is.EqualTo((rat, true)), $"it is at {sim.LocalPosition(archer)}");
            Assert.That(longest, Is.EqualTo(sim.GetSingleton<MovementRules>().RepathIntervalTicks));
        }

        /// <summary>To a place on water leads no path, so the use would stand still: it walks on to where the search got.</summary>
        [Test]
        public void FarPlaceOnWater_SearchRanOut_StillUsed()
        {
            using var sim = NewSim(WithWater(new int2(27, 1), new int2(29, 39), size: 40));
            var hero = Archer(sim, new float2(2.5f, 20.5f));
            sim.SetSearchBudget(12);

            Press(sim, hero, Rain, PlaceAim(sim, new float2(28.5f, 20.5f)));
            sim.Tick();
            Assert.That(StandOf(sim, hero).Answer, Is.EqualTo(StandAnswer.NotKnown), "precondition: it ran out");
            int idle = 0;
            float walked = WalkUntilUsed(sim, hero, Rain, () => idle += IsWalking(sim, hero) ? 0 : 1);

            Assert.That(walked, Is.LessThan(24f), "straight there");
            Assert.That(idle, Is.LessThanOrEqualTo(3), "where the search got to it asks again at once");
        }

        [Test]
        public void TargetMoved_StandStillCovers_Kept()
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);
            WalkToStand(sim, archer, rat, Shore);

            var moved = Across + new float2(0f, 1f);
            sim.Teleport(rat, moved);
            int searches = CountSearches(sim, 6, () => AssertStand(sim, archer, Shore));

            Assert.That(searches, Is.Zero);
            Assert.That(StandOf(sim, archer).TargetPosition, Is.EqualTo(sim.ToWorld(Field, moved)));
        }

        [Test]
        public void TargetMoved_StandLost_ChoosesAnew()
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);
            WalkToStand(sim, archer, rat, Shore);

            sim.Teleport(rat, new float2(12.5f, 15.5f));
            sim.Tick(6);

            Assert.That((StandOf(sim, archer).Answer, sim.LocalPosition(rat).y - StandPlace(sim, archer).y), Is.EqualTo((StandAnswer.Stand, 2f)).Within(0.6f));
            AssertUsedFromTheShore(sim, archer, BowContent.Shot, rat, within: 8f);
        }

        /// <summary>It moves so little that no new answer is due, but out of range of the stand: the archer doesn't wait there idle.</summary>
        [Test]
        public void TargetMovedLessThanRetarget_NotStuck()
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(12.9f, 10.5f));
            WalkToStand(sim, archer, rat, Shore);

            sim.Teleport(rat, new float2(13.3f, 10.5f));

            AssertGoesRound(sim, archer, BowContent.Shot, rat);
        }

        /// <summary>
        /// Through a gap in a wall, over water, the line is clear by a hair from the cell's center and not from the body a little beside
        /// it. That cell is none while the rat stays, and the next one is on the other side of the wall: the archer goes round.
        /// </summary>
        [Test]
        public void BodyOffCenter_LineBlocked_GoesRound()
        {
            var content = Open();
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(1, 19).Where(y => y != 10).Select(y => new int2(7, y)));
            new TestContent().AddDeepWater(FieldOf(content), new int2(7, 10));
            using var sim = NewSim(content);
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(12.5f, 8.55f));
            WalkToStand(sim, archer, rat, Shore);

            sim.Teleport(archer, Shore - new float2(0f, 0.07f));
            sim.Tick();
            Assert.That((StandOf(sim, archer).Answer, StandPlace(sim, archer).x > 7f), Is.EqualTo((StandAnswer.Stand, true)), $"it is at {sim.LocalPosition(archer)}");

            float walked = WalkUntilUsed(sim, archer, BowContent.Shot);
            Assert.That(walked, Is.GreaterThan(8f), "round, to where the line is clear");
        }

        /// <summary>
        /// The same with a second gap in the wall: only the cell that didn't do is out, and the archer steps to the next one, whether or
        /// not a way leads round, by an order and by a use.
        /// </summary>
        [Test]
        public void BodyOffCenter_AnotherClearCell_TakesIt([Values] bool isCutOff, [Values] bool isOrder)
        {
            using var sim = NewSim(WithTwoGaps(isCutOff));
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, BehindGaps);
            Aim(sim, archer, rat, isOrder);
            sim.Tick(2);
            AssertStand(sim, archer, Shore);

            sim.Teleport(archer, Shore - new float2(0f, 0.07f));
            sim.Tick();
            AssertStand(sim, archer, SecondGap);

            AssertUsedFromTheShore(sim, archer, isOrder ? BowContent.Shot : ShootContent.Shoot, rat);
        }

        /// <summary>The body misses the line on the second cell too: there is none until the target moves, not the first one again.</summary>
        [Test]
        public void BodyOffCenter_SecondCellToo_NoneUntilTheTargetMoves([Values] bool isCutOff, [Values] bool isOrder)
        {
            using var sim = NewSim(WithTwoGaps(isCutOff));
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, BehindGaps);
            Aim(sim, archer, rat, isOrder);
            sim.Tick(2);
            sim.Teleport(archer, Shore - new float2(0f, 0.07f));
            sim.Tick();
            AssertStand(sim, archer, SecondGap);

            sim.Teleport(archer, SecondGap + new float2(0f, 0.09f));
            sim.Tick();

            if (isCutOff && !isOrder)
            {
                Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "No way there." }));
                return;
            }

            Assert.That((StandOf(sim, archer).Answer, StandOf(sim, archer).AskAgainTick), Is.EqualTo((StandAnswer.None, ChosenStand.WhenTargetMoves)));
            Assert.That(IsWalking(sim, archer), Is.EqualTo(!isCutOff), "round, if there is a way");
        }

        /// <summary>
        /// The rat was far from the water, and the archer on its way round to it; the rat comes up to the water. The far bank would still
        /// do, but the own one is nearer.
        /// </summary>
        [Test]
        public void TargetComesUpToTheWater_TurnsToTheOwnShore()
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(17.5f, 10.5f));
            sim.OrderManualAttack(archer, rat);
            sim.Tick(4);
            Assert.That((StandOf(sim, archer).Answer, StandPlace(sim, archer).x > FarBank), Is.EqualTo((StandAnswer.Stand, true)), "precondition: over there");

            sim.Teleport(rat, Across);

            AssertUsedFromTheShore(sim, archer, BowContent.Shot, rat, within: 8f);
        }

        /// <summary>
        /// The rat walks to the water and back, in reach of the own shore half of the time: the archer turns off, back once, and
        /// off again, but not each time, and shoots. With the small budget no search finds a stand on the far bank: off the shore the
        /// archer walks to the rat itself.
        /// </summary>
        [Test]
        public void TargetWalksToAndFro_ArcherDoesNot([Values(5, 10, 20, 40)] int halfTicks, [Values(600, 40)] int budget)
        {
            using var sim = NewSim(WithStream());
            SetStandBudget(sim, budget);
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);
            sim.OrderManualAttack(archer, rat);
            uint before = SwingOf(sim, archer).StartTick;
            int turns = 0;
            var way = float2.zero;
            int tick = 0;
            for (; tick < 200 && SwingOf(sim, archer).StartTick == before; tick++)
            {
                if (tick % halfTicks == 0)
                {
                    sim.OrderMove(rat, tick / halfTicks % 2 == 0 ? new float2(17.5f, 10.5f) : Across);
                }

                var place = sim.LocalPosition(archer);
                sim.Tick();
                var step = sim.LocalPosition(archer) - place;
                turns += math.dot(step, way) < 0f ? 1 : 0;
                way = step;
            }

            Assert.That(SwingOf(sim, archer).Target, Is.EqualTo(rat), $"it is at {sim.LocalPosition(archer)} after {turns} turns");
            Assert.That(turns, Is.LessThanOrEqualTo(3), $"used after {tick} ticks");
        }

        /// <summary>The same rat comes to the water at last and stays there: the archer shoots, from whichever bank.</summary>
        [Test]
        public void TargetWalksToAndFro_ThenStays_Shot([Values(600, 40)] int budget, [Values(20, 40, 60)] int stayTick)
        {
            using var sim = NewSim(WithStream());
            SetStandBudget(sim, budget);
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);
            sim.OrderManualAttack(archer, rat);
            uint before = SwingOf(sim, archer).StartTick;
            for (int tick = 0; tick < stayTick && SwingOf(sim, archer).StartTick == before; tick++)
            {
                if (tick % 5 == 0)
                {
                    sim.OrderMove(rat, tick % 10 == 0 ? new float2(17.5f, 10.5f) : Across);
                }

                sim.Tick();
            }

            if (SwingOf(sim, archer).StartTick == before)
            {
                sim.Teleport(rat, Across);
                WalkUntilUsed(sim, archer, BowContent.Shot);
            }

            Assert.That(SwingOf(sim, archer).Target, Is.EqualTo(rat));
        }

        /// <summary>
        /// The archer has turned once and doesn't by itself again, though the rat stands at the water by now; the player's click, on the
        /// same rat, sends it to the own shore.
        /// </summary>
        [Test]
        public void HasTurned_PlayerClicksAgain_ChoosesAnew([Values] bool isOrder)
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(17.5f, 10.5f));
            Aim(sim, archer, rat, isOrder);
            sim.Tick(4);
            var chosen = StandOf(sim, archer);
            chosen.HasTurned = true;
            sim.EntityManager.SetComponentData(archer, chosen);
            sim.Teleport(rat, Across);
            sim.Tick(8);
            Assert.That(StandPlace(sim, archer).x, Is.GreaterThan(FarBank), "precondition: it goes on round");

            Aim(sim, archer, rat, isOrder);

            AssertUsedFromTheShore(sim, archer, isOrder ? BowContent.Shot : ShootContent.Shoot, rat, within: 8f);
        }

        /// <summary>
        /// One cell is in range and a friend stands on it: there is no way to the target, so the archer goes there all the same, by an
        /// order, a use on the unit and one at a place on the water. It isn't refused beside it, and shoots once the friend has gone.
        /// </summary>
        [Test]
        public void OnlyStandHeldByAFriend_GoesThereAllTheSame([Values("order", "unit", "place")] string use)
        {
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(use == "place" ? 13 : 9, 19)));
            var heroes = Heroes(sim, Bank, Shore);
            sim.Equip(heroes[0], BowContent.ShortBow, 0);
            // The skill at a place reaches 6 tiles from the user's center.
            var rat = use == "place" ? Entity.Null : Rat(sim, new float2(12.95f, 10.5f));
            if (use == "place")
            {
                Press(sim, heroes[0], Rain, PlaceAim(sim, new float2(12.35f, 10.5f)));
            }
            else
            {
                Aim(sim, heroes[0], rat, use == "order");
            }

            sim.Tick(2);
            AssertStand(sim, heroes[0], Shore);
            for (int tick = 0; tick < 60; tick++)
            {
                sim.Tick();
                Assert.That(sim.RejectionReasons(), Is.Empty, $"tick {tick}");
            }

            sim.Teleport(heroes[1], new float2(1.5f, 1.5f));
            WalkUntilUsed(sim, heroes[0], use == "place" ? Rain : use == "order" ? BowContent.Shot : ShootContent.Shoot);
        }

        /// <summary>
        /// The friend stays on the only cell: a use is refused beside it once the wait for another look is at its longest, an attack
        /// order goes on trying.
        /// </summary>
        [Test]
        public void OnlyStandHeldForGood_UseRefused_OrderStays([Values("order", "unit", "place")] string use)
        {
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(use == "place" ? 13 : 9, 19)));
            var heroes = Heroes(sim, Bank, Shore);
            sim.Equip(heroes[0], BowContent.ShortBow, 0);
            if (use == "place")
            {
                Press(sim, heroes[0], Rain, PlaceAim(sim, new float2(12.35f, 10.5f)));
            }
            else
            {
                Aim(sim, heroes[0], Rat(sim, new float2(12.95f, 10.5f)), use == "order");
            }

            int ticks = 0;
            do
            {
                sim.Tick();
                ticks++;
            }
            while (ticks < 300 && sim.RejectionReasons().Length == 0);

            var order = sim.EntityManager.GetComponentData<ManualOrder>(heroes[0]);
            if (use == "order")
            {
                Assert.That((ticks, order.Kind), Is.EqualTo((300, ManualOrderKind.Attack)));
                return;
            }

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "No room there." }));
            Assert.That((order.HasUse, IsWalking(sim, heroes[0]), StandOf(sim, heroes[0])), Is.EqualTo((false, false, default(ChosenStand))));
            Assert.That(ticks, Is.GreaterThan(60), "not before it waited");
        }

        /// <summary>
        /// Searches that ran out have made the wait its longest before one finds the held cell: the use isn't refused far from it, the
        /// wait beside it counts from the start.
        /// </summary>
        [Test]
        public void HeldStandFoundAfterLongWait_NotRefusedAtOnce()
        {
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(9, 19)));
            var heroes = Heroes(sim, Bank, Shore);
            sim.Equip(heroes[0], BowContent.ShortBow, 0);
            Aim(sim, heroes[0], Rat(sim, new float2(12.95f, 10.5f)), false);
            sim.Tick(2);
            var chosen = StandOf(sim, heroes[0]);
            chosen.Answer = StandAnswer.NotKnown;
            chosen.WaitTicks = 1000;
            chosen.AskAgainTick = 0;
            sim.EntityManager.SetComponentData(heroes[0], chosen);

            sim.Tick(2);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertStand(sim, heroes[0], Shore);
        }

        /// <summary>
        /// The search runs out in a pocket between walls every time, and gets no nearer than the pocket's end: the use is refused there,
        /// it doesn't wait in silence.
        /// </summary>
        [Test]
        public void SearchRanOut_NoNearer_RefusedThere()
        {
            var content = WithWater(new int2(27, 0), new int2(29, 39), size: 40);
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(14, 13).Select(y => new int2(15, y)));
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(8, 7).SelectMany(x => new[] { new int2(x, 14), new int2(x, 26) }));
            using var sim = NewSim(content);
            var hero = Archer(sim, new float2(2.5f, 20.5f));
            sim.SetSearchBudget(12);

            Press(sim, hero, Rain, PlaceAim(sim, new float2(28.5f, 20.5f)));
            int ticks = 0;
            do
            {
                sim.Tick();
                ticks++;
            }
            while (ticks < 200 && sim.RejectionReasons().Length == 0);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "No way there." }), $"it is at {sim.LocalPosition(hero)}");
            Assert.That(math.distance(sim.LocalPosition(hero), new float2(14.5f, 20.5f)), Is.LessThan(0.2f), "at the pocket's end");
            Assert.That(ticks, Is.LessThan(70), "as soon as it is there");
        }

        /// <summary>Asked for the fifth time and more, the wait is long; a target that comes to the water ends it.</summary>
        [Test]
        public void CutOff_None_TargetComesIntoReach_AskedAtOnce()
        {
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(9, 19)));
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(17.5f, 10.5f));
            sim.OrderManualAttack(archer, rat);
            sim.Tick(165);
            Assert.That(StandOf(sim, archer).AskAgainTick, Is.GreaterThan(sim.CurrentTick + 20), "precondition: a long wait");

            sim.Teleport(rat, Across);
            sim.Tick(2);

            AssertStand(sim, archer, Shore);
        }

        /// <summary>
        /// While there is a way round, no search costs more than StandSearchCells, one for a stand that was lost neither: the rat goes off
        /// every few ticks.
        /// </summary>
        [Test]
        public void WithAWayRound_NoSearchCostsMoreThanItsBudget()
        {
            const int budget = 40;
            using var sim = NewSim(WithWater(new int2(27, 1), new int2(29, 39), size: 40));
            var archer = Archer(sim, new float2(2.5f, 5.5f));
            var rat = Rat(sim, new float2(32.5f, 5.5f));
            SetStandBudget(sim, budget);
            sim.OrderManualAttack(archer, rat);
            int most = 0;
            for (int tick = 0; tick < 100; tick++)
            {
                if (tick % 10 == 9)
                {
                    sim.Teleport(rat, new float2(32.5f, tick % 20 == 9 ? 25.5f : 5.5f));
                }

                sim.Tick();
                var counts = CountsOf(sim);
                most = math.max(most, counts.ClosedCells + counts.Rays);
            }

            Assert.That(most, Is.InRange(1, budget));
        }

        /// <summary>
        /// MinStandRange is asked of the skill, not of what is left of its reach from the user's center: 1.6 is enough at a place too.
        /// </summary>
        [Test]
        public void ShortReachAtAPlace_CountsTheSkillsOwnRange()
        {
            var content = WithWater(new int2(7, 0), new int2(9, 19));
            content.Skills.Find(skill => skill.Key == Rain).Range = 1.6f;
            using var sim = NewSim(content);
            var hero = Archer(sim, Bank);

            Press(sim, hero, Rain, PlaceAim(sim, new float2(7.5f, 10.5f)));
            WalkUntilUsed(sim, hero, Rain);

            Assert.That(sim.LocalPosition(hero).x, Is.LessThan(7f));
        }

        /// <summary>A long fence that ends a few rows off: the archer steps past its end, no farther than the line needs.</summary>
        [Test]
        public void Fence_StepsPastItsEnd_Shoots()
        {
            var content = Open();
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(4, 16).Select(y => new int2(8, y)));
            using var sim = NewSim(content);
            var archer = Archer(sim, new float2(6.5f, 7.5f));
            var rat = Rat(sim, new float2(10.5f, 5.5f));

            sim.OrderManualAttack(archer, rat);
            float walked = WalkUntilUsed(sim, archer, BowContent.Shot);

            Assert.That((SwingOf(sim, archer).Target, sim.LocalPosition(archer).x < 8f), Is.EqualTo((rat, true)), $"it is at {sim.LocalPosition(archer)}");
            Assert.That(walked, Is.LessThan(7f));
        }

        /// <summary>
        /// The rat steps off a little, no new answer is due by its place, and the archer already stands on its stand: it goes to another
        /// at once, on a spit of land it passed over before.
        /// </summary>
        [Test]
        public void TargetMovedLessThanRetarget_AnotherStandAtOnce()
        {
            var content = WithStream();
            var spit = new int2(7, 12);
            FieldOf(content).BlockedCells.RemoveAll(cell => cell.Equals(spit));
            FieldOf(content).DeepWaterCells.RemoveAll(cell => cell.Equals(spit));
            using var sim = NewSim(content);
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, new float2(13f, 10.5f));
            WalkToStand(sim, archer, rat, Shore);

            sim.Teleport(archer, Shore);
            sim.Teleport(rat, new float2(13.3f, 10.8f));
            sim.Tick();

            AssertStand(sim, archer, new float2(7.5f, 12.5f));
        }

        /// <summary>Two archers ordered at once don't go to one cell.</summary>
        [Test]
        public void TwoArchers_TwoStands()
        {
            using var sim = NewSim(WithStream());
            var archers = Archers(sim, Bank, Bank + new float2(0f, 1f));
            var rat = Rat(sim, Across);
            uint before = Math.Max(SwingOf(sim, archers[0]).StartTick, SwingOf(sim, archers[1]).StartTick);
            sim.Queue(new ManualAttackRequest { Character = archers[0], Target = rat });
            sim.Queue(new ManualAttackRequest { Character = archers[1], Target = rat });
            sim.Tick(2);

            Assert.That(archers.Select(archer => StandOf(sim, archer).Answer), Is.All.EqualTo(StandAnswer.Stand));
            Assert.That(math.distance(StandPlace(sim, archers[0]), StandPlace(sim, archers[1])), Is.GreaterThanOrEqualTo(1f));
            for (int tick = 0; tick < 40 && archers.Any(archer => SwingOf(sim, archer).StartTick <= before); tick++)
            {
                sim.Tick();
            }

            Assert.That(archers.Select(archer => (SwingOf(sim, archer).StartTick > before, sim.LocalPosition(archer).x < 7f)), Is.All.EqualTo((true, true)));
        }

        [Test]
        public void StandHeld_ChoosesAnother()
        {
            using var sim = NewSim(WithStream());
            var heroes = Heroes(sim, Bank, new float2(1.5f, 1.5f));
            sim.Equip(heroes[0], BowContent.ShortBow, 0);
            var rat = Rat(sim, Across);
            WalkToStand(sim, heroes[0], rat, Shore);

            sim.Teleport(heroes[1], Shore);
            float walked = WalkUntilUsed(sim, heroes[0], BowContent.Shot);

            Assert.That(math.distance(sim.LocalPosition(heroes[1]), Shore), Is.LessThan(0.05f), "nobody is shoved away");
            Assert.That((sim.LocalPosition(heroes[0]).x < 7f, walked < 6f), Is.EqualTo((true, true)), $"it is at {sim.LocalPosition(heroes[0])} after {walked} tiles");
        }

        /// <summary>
        /// The use of a longer reach than the bow's has a stand of its own, and the attack order goes on to the bow's after it, whichever
        /// the player gave first.
        /// </summary>
        [Test]
        public void OrderAndUse_DifferentReaches_EachItsOwn()
        {
            using var sim = NewSim(WithStream());
            var start = new float2(0.5f, 10.5f);
            var archer = Archer(sim, start);
            var rat = Rat(sim, Across);
            WalkToStand(sim, archer, rat, Shore);

            Press(sim, archer, Longshot, UnitAim(rat));
            WalkUntilUsed(sim, archer, Longshot);
            Assert.That(sim.LocalPosition(archer).x, Is.InRange(2.5f, 4f), "as soon as the longer one reaches");

            AssertUsedFromTheShore(sim, archer, BowContent.Shot, rat);
        }

        [Test]
        public void OrderEnds_StandForgotten([Values("move", "autobattle", "dies")] string change)
        {
            using var sim = NewSim(WithStream());
            var archer = Archer(sim, Bank);
            var rat = Rat(sim, Across);
            WalkToStand(sim, archer, rat, Shore);

            switch (change)
            {
                case "move":
                    sim.OrderManualMove(archer, Bank);
                    break;

                case "autobattle":
                    sim.SetControlMode(archer, ControlMode.Auto);
                    break;

                default:
                    sim.RequestDamage(rat, 100000);
                    sim.Tick(2);
                    break;
            }

            Assert.That(StandOf(sim, archer), Is.EqualTo(default(ChosenStand)));
        }

        private void AssertUsedFromTheShore(SimTestWorld sim, Entity hero, string skill, Entity target, float within = 5f)
        {
            float walked = WalkUntilUsed(sim, hero, skill);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(target));
            Assert.That(sim.LocalPosition(hero).x, Is.LessThan(7f), $"from its own shore, after {walked} tiles");
            Assert.That(walked, Is.LessThan(within), "straight there");
        }

        /// <summary>It is used from the far bank or the ford, at the end of a long walk.</summary>
        private void AssertGoesRound(SimTestWorld sim, Entity hero, string skill, Entity target, int? searches = null)
        {
            int asked = 0;
            float walked = WalkUntilUsed(sim, hero, skill, () => asked += SearchesOf(sim));
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(target));
            Assert.That((sim.LocalPosition(hero).x > 7f, walked > 10f), Is.EqualTo((true, true)), $"it is at {sim.LocalPosition(hero)} after {walked} tiles");
            Assert.That(asked, Is.EqualTo(searches ?? asked));
        }

        /// <summary>Ticks until the hero uses the skill, which may take the way round; returns how far it walked.</summary>
        private float WalkUntilUsed(SimTestWorld sim, Entity hero, string skill, Action? eachTick = null)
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

        /// <summary>Orders the attack and ticks until the archer is on its way to this place, chosen as a stand.</summary>
        private void WalkToStand(SimTestWorld sim, Entity archer, Entity target, float2 stand)
        {
            sim.OrderManualAttack(archer, target);
            sim.Tick(2);
            AssertStand(sim, archer, stand);
        }

        private void AssertStand(SimTestWorld sim, Entity hero, float2 stand)
        {
            Assert.That((StandOf(sim, hero).Answer, StandPlace(sim, hero), IsWalking(sim, hero)), Is.EqualTo((StandAnswer.Stand, stand, true)));
        }

        /// <summary>How many searches for a stand these ticks made; ends before when asked to.</summary>
        private int CountSearches(SimTestWorld sim, int ticks, Action eachTick, Func<bool>? isOver = null)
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

        private int SearchesOf(SimTestWorld sim)
        {
            return CountsOf(sim).Searches;
        }

        private StandSearchCounts CountsOf(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<CharacterDecisionSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<CharacterDecisionSystem>(handle).LastStandSearches;
        }

        private void SetStandBudget(SimTestWorld sim, int cells)
        {
            var rules = sim.GetSingleton<DecisionRules>();
            rules.StandSearchCells = cells;
            sim.SetSingleton(rules);
        }

        /// <summary>An attack order, or the named skill by hand; both reach as far.</summary>
        private void Aim(SimTestWorld sim, Entity hero, Entity target, bool isOrder)
        {
            if (isOrder)
            {
                sim.Queue(new ManualAttackRequest { Character = hero, Target = target });
            }
            else
            {
                Press(sim, hero, ShootContent.Shoot, UnitAim(target));
            }
        }

        private ChosenStand StandOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<ChosenStand>(hero);
        }

        /// <summary>In the field's own coordinates.</summary>
        private float2 StandPlace(SimTestWorld sim, Entity hero)
        {
            return StandOf(sim, hero).Place - sim.ToWorld(Field, float2.zero);
        }

        private Swing SwingOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Swing>(hero);
        }

        private bool IsWalking(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
        }

        private SkillAim UnitAim(Entity unit)
        {
            return new SkillAim { Kind = AimKind.Unit, Unit = unit };
        }

        private SkillAim PlaceAim(SimTestWorld sim, float2 place)
        {
            return new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Field, place) };
        }

        private void Press(SimTestWorld sim, Entity hero, string? skill, SkillAim aim, string? item = null)
        {
            sim.PutOnBar(hero, Slot, skill, item);
            var seen = sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[Slot];
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = Slot, SkillId = seen.SkillId, ItemId = seen.ItemId, Aim = aim });
        }

        private Entity Rat(SimTestWorld sim, float2 place)
        {
            var rat = sim.SpawnEnemy("rat", Field, place);
            sim.Tick();
            return rat;
        }

        private Entity Archer(SimTestWorld sim, float2 place)
        {
            return Archers(sim, place)[0];
        }

        private Entity[] Archers(SimTestWorld sim, params float2[] places)
        {
            var heroes = Heroes(sim, places);
            foreach (var hero in heroes)
            {
                sim.Equip(hero, BowContent.ShortBow, 0);
            }

            return heroes;
        }

        /// <summary>One group with a hero at each place, once walls and water are in the physics world (its second tick).</summary>
        private Entity[] Heroes(SimTestWorld sim, params float2[] places)
        {
            var heroes = places.Select((_, i) => sim.Hire($"hero {i}", "warrior")).ToArray();
            var group = sim.CreateGroup(heroes);
            foreach (var hero in heroes)
            {
                sim.SetControlMode(hero, ControlMode.Manual);
            }

            sim.Observe(group);
            sim.SendGroup(group, Field);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], places[i]);
            }

            sim.Tick(3);
            return heroes;
        }

        private SimTestWorld NewSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, enemyDecisions: false);
        }

        private ContentDefinitions WithStream()
        {
            return WithWater(new int2(7, 1), new int2(9, 19));
        }

        /// <summary>A square field with deep water on every cell between these two, both among them.</summary>
        private ContentDefinitions WithWater(int2 from, int2 to, int size = 20)
        {
            var content = Open(size);
            var span = to - from + 1;
            new TestContent().AddDeepWater(FieldOf(content), Enumerable.Range(0, span.x * span.y).Select(i => from + new int2(i % span.x, i / span.x)).ToArray());
            return content;
        }

        /// <summary>
        /// A wall in column 7 with two gaps of a cell, over water, in the rows 10 and 7. From <see cref="Shore"/> and
        /// <see cref="SecondGap"/> alone the line to <see cref="BehindGaps"/> is clear, from each by a hair. Without the cut-off its lowest
        /// row is open.
        /// </summary>
        private ContentDefinitions WithTwoGaps(bool isCutOff)
        {
            var content = Open();
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(isCutOff ? 0 : 1, isCutOff ? 20 : 19).Where(y => y != 10 && y != 7).Select(y => new int2(7, y)));
            FieldOf(content).BlockedCells.Add(new int2(8, 8));
            new TestContent().AddDeepWater(FieldOf(content), new int2(7, 10), new int2(7, 7));
            return content;
        }

        /// <summary>An empty field, and everything the heroes use.</summary>
        private ContentDefinitions Open(int size = 20)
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

        private LocationDefinition FieldOf(ContentDefinitions content)
        {
            return content.Locations.Find(location => location.Key == Field);
        }
    }
}
