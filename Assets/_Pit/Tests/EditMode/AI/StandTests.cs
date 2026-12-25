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
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(archer).IsPartial, Is.True, "precondition: the path ends short");

            float walked = WalkUntilUsed(sim, archer, BowContent.Shot);

            Assert.That(sim.LocalPosition(archer).x, Is.LessThan(27f));
            Assert.That(walked, Is.LessThan(25f));
        }

        /// <summary>
        /// The search for a stand runs out too: nothing is known, so the archer walks on and asks again, a few times on the whole way.
        /// </summary>
        [Test]
        public void SearchRanOut_AsksAgain()
        {
            using var sim = NewSim(WithWater(new int2(27, 1), new int2(29, 39), size: 40));
            var archer = Archer(sim, new float2(2.5f, 20.5f));
            var rat = Rat(sim, new float2(32.5f, 20.5f));
            sim.SetSearchBudget(12);
            sim.OrderManualAttack(archer, rat);
            sim.Tick();
            Assert.That(StandOf(sim, archer).Answer, Is.EqualTo(StandAnswer.NotKnown), "precondition: it ran out");
            uint before = SwingOf(sim, archer).StartTick;

            int searches = CountSearches(sim, 200, () => { }, () => SwingOf(sim, archer).StartTick != before);

            Assert.That((SwingOf(sim, archer).Target, sim.LocalPosition(archer).x < 27f), Is.EqualTo((rat, true)), $"it is at {sim.LocalPosition(archer)}");
            Assert.That(searches, Is.InRange(1, 6));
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
            float walked = WalkUntilUsed(sim, hero, Rain);

            Assert.That(walked, Is.LessThan(24f), "straight there");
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
        /// it. No search finds better, so that is no stand while the rat stays: the archer goes round.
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
            Assert.That(StandOf(sim, archer).Answer, Is.EqualTo(StandAnswer.None), $"it is at {sim.LocalPosition(archer)}");

            float walked = WalkUntilUsed(sim, archer, BowContent.Shot);
            Assert.That(walked, Is.GreaterThan(8f), "round, to where the line is clear");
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
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<CharacterDecisionSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<CharacterDecisionSystem>(handle).LastStandSearches.Searches;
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
