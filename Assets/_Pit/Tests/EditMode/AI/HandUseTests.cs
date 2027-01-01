using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A skill-bar slot used once by hand. The heroes arrive in the arena at (1.5, 1.5) and, unless a test says otherwise,
    /// are on manual control in the watched group; enemies don't decide. Bodies are 0.3 in radius, whirlwind reaches 0.5.
    /// </summary>
    public sealed class HandUseTests
    {
        private const int Slot = 1;
        private const int OtherSlot = 2;
        private const int SwingSlot = 3;
        private const int SwingTicks = 6;
        private const string Ward = "ward";
        private const string Lunge = "lunge";
        private const float LungeRange = 4f;
        private const string TooFar = "Too far to raise.";
        private const string TooWeak = "A stronger or longer effect of this kind is active.";
        private const string OnlyMembers = "Only a living member of the group.";
        private const string NoLonger = "This one can't be raised any more.";
        private readonly float2 _behindTree = new float2(5.5f, 1.5f);
        private readonly float2 _inTheOpen = new float2(1.5f, 7.5f);

        [Test]
        public void UseSlot_SelfBuff_UsedNextTick()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");

            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.True);
            Assert.That(IsWaiting(sim, hero), Is.False, "used once");
            Assert.That(Rejections(sim), Is.Empty);
        }

        [Test]
        public void UseSlot_OnCooldown_RefusedAndNotRemembered([Values] bool isItem)
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            if (isItem)
            {
                PutItem(sim, hero, Slot, "rage_potion");
                sim.Give(hero, "rage_potion", 1);
            }
            else
            {
                PutSkill(sim, hero, Slot, "drink_rage");
            }

            // The tick that handles the click is the last one before it is ready.
            uint ready = SetCooling(sim, hero, "drink_rage", 2);
            Click(sim, hero, Slot);
            sim.Tick();
            AssertRefused(sim, hero, "Not ready yet.");
            TickUntil(sim, ready + 2);
            AssertNotUsed(sim, hero, "drink_rage");

            Click(sim, hero, Slot);
            sim.Tick();
            AssertUsedNow(sim, hero, "drink_rage");
        }

        /// <summary>The hero walks around the tree, also with an attack order on the same rat, and shoots as soon as it can.</summary>
        [Test]
        public void HandUse_NoClearLine_WalksUntilClear([Values] bool isAttackOrdered)
        {
            using var sim = HandUseWorld(ShotContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ShootContent.Shoot);
            var rat = sim.SpawnEnemy("rat", "arena", _behindTree);
            sim.Tick();
            if (isAttackOrdered)
            {
                sim.OrderManualAttack(hero, rat);
            }

            Click(sim, hero, Slot, UnitAim(rat));
            WalkUntilUsed(sim, hero, ShootContent.Shoot, sim.EntityManager.GetComponentData<Mana>(hero).Current);

            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rat));
            Assert.That(math.distance(sim.LocalPosition(hero), _behindTree), Is.GreaterThan(1.5f), "from afar, not at the rat's side");
        }

        /// <summary>An enemy nearer than the skill's MinRange: the use is refused in words, and nobody steps back or away for it.</summary>
        [Test]
        public void ByHand_TooClose_SaysSo_StandsStill()
        {
            using var sim = HandUseWorld(LungeContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, Lunge);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 1.5f));
            sim.Tick();
            var place = sim.LocalPosition(hero);

            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();

            AssertRefused(sim, hero, "Too close.");
            AssertNotUsed(sim, hero, Lunge);
            sim.Tick(10);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f), "it stands");
            AssertNotUsed(sim, hero, Lunge);
        }

        /// <summary>
        /// The target comes nearer than the minimum while the character walks up to it: refused in the same words, and the
        /// character stands.
        /// </summary>
        [Test]
        public void ByHand_TooCloseOnTheWay_SaysSo_Stands()
        {
            using var sim = HandUseWorld(LungeContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, Lunge);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 1.5f));
            sim.Tick();
            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick(5);
            Assert.That((IsWaiting(sim, hero), sim.EntityManager.IsComponentEnabled<MoveIntent>(hero)), Is.EqualTo((true, true)), "precondition: it walks");

            // Edges 1 apart, with a minimum of 2.
            sim.Teleport(rat, sim.LocalPosition(hero) + new float2(1.6f, 0f));
            sim.Tick();

            AssertRefused(sim, hero, "Too close.");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "the walk is over");
            var place = sim.LocalPosition(hero);
            sim.Tick(10);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f), "it stands");
            AssertNotUsed(sim, hero, Lunge);
        }

        /// <summary>
        /// A tree stands in the way, and the walk around it brings the character nearer than the minimum before the way is free:
        /// what stopped the use was the tree, and the words say so.
        /// </summary>
        [Test]
        public void ByHand_WayBlocked_WalkEndsTooClose_NamesTheWay()
        {
            using var sim = HandUseWorld(BlockedContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ChargeContent.Charge);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(4.7f, 1.5f));
            sim.Tick();

            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();
            Assert.That((IsWaiting(sim, hero), sim.EntityManager.IsComponentEnabled<MoveIntent>(hero)), Is.EqualTo((true, true)), "precondition: it walks to clear the way");
            for (int tick = 0; tick < 40 && IsWaiting(sim, hero); tick++)
            {
                sim.Tick();
            }

            AssertRefused(sim, hero, "No clear way.");
            AssertNotCharged(sim, hero, ChargeContent.Charge);
            Assert.That(math.distance(sim.LocalPosition(hero), sim.LocalPosition(rat)) - 0.6f, Is.InRange(1.6f, 2f), "precondition: just inside the minimum");
        }

        /// <summary>A shot with a minimum range in the same place: it is taken from beside the tree, before the walk brings it too near.</summary>
        [Test]
        public void ByHand_ShotBlocked_MinRange_StepsAsideAndShoots()
        {
            var content = BlockedContent();
            content.Skills.Find(definition => definition.Key == ShootContent.Shoot).MinRange = 2f;
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ShootContent.Shoot);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(4.7f, 1.5f));
            sim.Tick();

            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();
            Assert.That((IsWaiting(sim, hero), sim.EntityManager.IsComponentEnabled<MoveIntent>(hero)), Is.EqualTo((true, true)), "precondition: it walks to clear the way");
            for (int tick = 0; tick < 40 && IsWaiting(sim, hero); tick++)
            {
                sim.Tick();
                Assert.That(Rejections(sim), Is.Empty, $"tick {tick}");
            }

            Assert.That(SwingOf(sim, hero).SkillId, Is.EqualTo(new ContentId(ShootContent.Shoot)));
        }

        /// <summary>The walk cleared the way, and only then did the enemy come too near: that is all the words say.</summary>
        [Test]
        public void ByHand_WayCleared_ThenTooClose_SaysTooClose()
        {
            using var sim = HandUseWorld(BlockedContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ChargeContent.Charge);
            var rat = sim.SpawnEnemy("rat", "arena", _behindTree);
            sim.Tick();
            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).IsWayBlocked, Is.True, "precondition: the tree");

            // Out in the open and out of range, then beside it.
            sim.Teleport(rat, new float2(1.5f, 9.5f));
            sim.Tick();
            Assert.That((IsWaiting(sim, hero), OrderOf(sim, hero).IsWayBlocked), Is.EqualTo((true, false)), "precondition: it walks after it");
            sim.Teleport(rat, sim.LocalPosition(hero) + new float2(0f, 1.6f));
            sim.Tick();

            AssertRefused(sim, hero, "Too close.");
        }

        /// <summary>
        /// Too near for a charge and across water, which no step back clears: the words name the way. Water stops no shot, so one with
        /// a minimum is only too close there.
        /// </summary>
        [TestCase(ChargeContent.Charge, "No clear way.")]
        [TestCase(ShootContent.Shoot, "Too close.")]
        public void ByHand_TooCloseAcrossWater_NamesTheWay(string skill, string words)
        {
            var content = BlockedContent();
            var arena = content.Locations.Find(location => location.Key == "arena");
            arena.BlockedCells.Clear();
            for (int y = 0; y < 10; y++)
            {
                new TestContent().AddLow(arena, new int2(3, y));
            }

            AssertRefusedBesideCell(content, skill, words);
        }

        /// <summary>The same with a tree between the two, which stops a shot as well.</summary>
        [TestCase(ChargeContent.Charge, "No clear way.")]
        [TestCase(ShootContent.Shoot, "No clear shot.")]
        public void ByHand_TooCloseBehindATree_NamesTheWay(string skill, string words)
        {
            AssertRefusedBesideCell(BlockedContent(), skill, words);
        }

        /// <summary>An order of the same tick took the walk away: nothing clears the way.</summary>
        [Test]
        public void ByHand_ChargeBlocked_WalkForbidden_NoClearWay()
        {
            using var sim = HandUseWorld(BlockedContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ChargeContent.Charge);
            var rat = sim.SpawnEnemy("rat", "arena", _behindTree);
            var other = sim.SpawnEnemy("rat", "arena", _inTheOpen);
            sim.Tick();

            Click(sim, hero, Slot, UnitAim(rat));
            sim.OrderManualAttack(hero, other);

            AssertRefused(sim, hero, "No clear way.");
            AssertNotCharged(sim, hero, ChargeContent.Charge);
        }

        /// <summary>In range, but behind a wall or a river no path leads around.</summary>
        [Test]
        public void ByHand_ChargeBlocked_NoPath_NoClearWay([Values] bool isWater)
        {
            var content = BlockedContent();
            var arena = content.Locations.Find(location => location.Key == "arena");
            arena.BlockedCells.Clear();
            for (int y = 0; y < 10; y++)
            {
                if (isWater)
                {
                    new TestContent().AddLow(arena, new int2(3, y));
                }
                else
                {
                    arena.BlockedCells.Add(new int2(3, y));
                }
            }

            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ChargeContent.Charge);
            var rat = sim.SpawnEnemy("rat", "arena", _behindTree);
            sim.Tick();

            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();

            AssertRefused(sim, hero, "No clear way.");
            AssertNotCharged(sim, hero, ChargeContent.Charge);
        }

        /// <summary>Out of range nothing is known of the way yet, so it says what any skill does when nobody can get there.</summary>
        [Test]
        public void ByHand_ChargeOutOfRange_NoPath_NoWayThere()
        {
            var content = BlockedContent();
            var blocked = content.Locations.Find(location => location.Key == "arena").BlockedCells;
            for (int y = 0; y < 10; y++)
            {
                blocked.Add(new int2(7, y));
            }

            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ChargeContent.Charge);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(9.5f, 1.5f));
            sim.Tick();

            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();

            AssertRefused(sim, hero, "No way there.");
        }

        /// <summary>
        /// Past the range of the level it knows the character walks up as for any skill, to that range, and uses it as soon as it
        /// reaches, far from the minimum.
        /// </summary>
        [Test]
        public void ByHand_PastRange_WalksIntoRange_NotPastMin([Values(1, 2)] int level)
        {
            const float farther = 5f;
            var content = LungeContent();
            content.Skills.Find(skill => skill.Key == Lunge).Raises.Add(new SkillLevelDefinition { Range = farther, CooldownTicks = 30, DamagePercent = 100 });
            float range = level == 2 ? farther : LungeRange;
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            sim.SetKnownLevel(hero, Lunge, level);
            PutSkill(sim, hero, Slot, Lunge);
            var place = new float2(8.5f, 1.5f);
            var rat = sim.SpawnEnemy("rat", "arena", place);
            sim.Tick();

            Click(sim, hero, Slot, UnitAim(rat));
            WalkUntilUsed(sim, hero, Lunge, sim.EntityManager.GetComponentData<Mana>(hero).Current, eachTick: () =>
                Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(hero).StopDistance, Is.EqualTo(range + 0.3f).Within(0.001f), "the walk is to its level's range"));

            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rat));
            Assert.That(math.distance(sim.LocalPosition(hero), place) - 0.6f, Is.InRange(range - 0.5f, range + 0.01f));
        }

        /// <summary>Spin reaches 3 at level 2: by hand it finds an enemy 2 away, which level 1, that reaches 1, doesn't.</summary>
        [Test]
        public void HandUse_AreaSkill_FindsWithinItsLevelsRange([Values(1, 2)] int level)
        {
            var content = AroundContent();
            var spin = content.Skills.Find(skill => skill.Key == AreaContent.Spin);
            spin.Raises.Add(new SkillLevelDefinition { Range = 3f, CooldownTicks = spin.CooldownTicks, DamagePercent = spin.DamagePercent });
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            sim.SetKnownLevel(hero, AreaContent.Spin, level);
            PutSkill(sim, hero, Slot, AreaContent.Spin);
            sim.SpawnEnemy("rat", "arena", new float2(4.1f, 1.5f));
            sim.Tick();

            Click(sim, hero, Slot);
            sim.Tick();

            if (level == 2)
            {
                AssertUsedNow(sim, hero, AreaContent.Spin);
            }
            else
            {
                AssertRefused(sim, hero, "No target in range.");
            }
        }

        /// <summary>A rat 7.5 from the hero's edge is out of the shot's 7, and in reach with one tile of ShotRange.</summary>
        [Test]
        public void HandUse_ShotRange_ReachesFarther([Values] bool hasBonus)
        {
            using var sim = HandUseWorld(ShotContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ShootContent.Shoot);
            if (hasBonus)
            {
                sim.AddModifier(hero, StatType.ShotRange, 10);
            }

            var rat = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 9.6f));
            sim.Tick();
            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();

            if (hasBonus)
            {
                AssertUsedNow(sim, hero, ShootContent.Shoot);
                Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rat));
            }
            else
            {
                AssertNotUsed(sim, hero, ShootContent.Shoot);
                Assert.That((IsWaiting(sim, hero), sim.EntityManager.IsComponentEnabled<MoveIntent>(hero)), Is.EqualTo((true, true)), "it walks up first");
            }
        }

        /// <summary>
        /// Without orders a character that shoots goes on until its line reaches the enemy behind the tree, and shoots from
        /// there.
        /// </summary>
        [Test]
        public void ManualIdle_LineBlocked_WalksUntilItShoots()
        {
            var content = ShotContent();
            var warrior = content.Classes.Find(c => c.Key == "warrior");
            warrior.BasicAttackSkill = ShootContent.Shoot;
            warrior.Skills.Remove("slash");
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            sim.SetAutoAttack(hero, true);
            var rat = sim.SpawnEnemy("rat", "arena", _behindTree);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True, "the tree is in the way");

            sim.Tick(60);

            Assert.That((SwingOf(sim, hero).SkillId, SwingOf(sim, hero).Target), Is.EqualTo((new ContentId(ShootContent.Shoot), rat)));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
            Assert.That(math.distance(sim.LocalPosition(hero), _behindTree), Is.GreaterThan(1f), "it doesn't walk up to it");
        }

        [Test]
        public void UseSlot_OnCooldown_ReadyInItsTick_Used()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutCoolingSkill(sim, hero, Slot, "drink_rage", 1);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, "drink_rage");
        }

        /// <summary>A use that can't be accepted replaces nothing.</summary>
        [Test]
        public void UseSlot_OnCooldown_KeepsTheWaitingUse()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            PutCoolingSkill(sim, hero, OtherSlot, "second_wind", 100);
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();

            Click(sim, hero, OtherSlot);
            sim.Tick();
            Assert.That(Rejections(sim), Is.EqualTo(new[] { "Not ready yet." }));
            TickUntil(sim, landed);

            AssertUsedNow(sim, hero, "drink_rage");
        }

        /// <summary>
        /// A use that names nothing, of a skill that needs a place, an enemy, an ally or a body, is refused at the click with a heal
        /// waiting for a swing: the heal goes off as it was asked for. Bodies lie in range of the raising.
        /// </summary>
        [TestCase(AreaContent.Blast, "Not ready yet.")]
        [TestCase("whirlwind", "Not ready yet.")]
        [TestCase("mend", "Not ready yet.")]
        [TestCase(ReviveContent.Resurrection, "Nobody to raise here.")]
        public void UseSlot_NamesNothing_KeepsTheWaitingUse(string skill, string reason)
        {
            const int AimlessSlot = 0;
            var content = new AreaContent().Add(RaisingContent());
            content.Skills.Find(cry => cry.Key == "battle_cry").ImpactTicks = SwingTicks;
            using var sim = HandUseWorld(content);
            var (raiser, _, _) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(3.5f, 1.5f));
            PutSkill(sim, raiser, OtherSlot, "mend");
            PutSkill(sim, raiser, AimlessSlot, skill);
            uint landed = StartSwing(sim, raiser);
            Click(sim, raiser, OtherSlot, UnitAim(raiser));
            sim.Tick();
            Assert.That(OrderOf(sim, raiser).UseAim.Unit, Is.EqualTo(raiser), "precondition: the heal waits");

            Click(sim, raiser, AimlessSlot);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(new[] { reason }), "at the click");
            Assert.That(sim.CurrentTick, Is.LessThan(landed), "precondition: it still swings");
            TickUntil(sim, landed);
            AssertUsedNow(sim, raiser, "mend");
            Assert.That(SwingOf(sim, raiser).Target, Is.EqualTo(raiser));
        }

        /// <summary>The skill cools down again while the use waits for the swing: it is refused, not kept for later.</summary>
        [Test]
        public void UseSlot_NotReadyWhenTheSwingEnds_Refused()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();
            SetCooling(sim, hero, "drink_rage", 100);

            TickUntil(sim, landed);

            AssertRefused(sim, hero, "Not ready yet.");
            AssertNotUsed(sim, hero, "drink_rage");
        }

        [Test]
        public void UseSlot_WhileSwinging_UsedAfterSwing()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = 3;
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            PutSkill(sim, hero, OtherSlot, "battle_cry");
            PutSkill(sim, hero, Slot, "drink_rage");
            Click(sim, hero, OtherSlot);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it swings");

            Click(sim, hero, Slot);
            sim.Tick(3);
            AssertNotUsed(sim, hero, "drink_rage");
            sim.Tick();

            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True, "the swing in progress landed");
        }

        [Test]
        public void HandUse_AreaSkill_TurnsToAttackOrderTarget()
        {
            using var sim = HandUseWorld(AroundContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, AreaContent.Spin);
            var (_, farther) = TwoRatsInRange(sim);

            sim.Queue(new ManualAttackRequest { Character = hero, Target = farther });
            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, AreaContent.Spin);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(farther));
        }

        [Test]
        public void HandUse_AreaSkill_OrderTargetOutOfRange_TurnsToNearest()
        {
            using var sim = HandUseWorld(AroundContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, AreaContent.Spin);
            var (nearest, _) = TwoRatsInRange(sim);
            var outOfRange = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.Queue(new ManualAttackRequest { Character = hero, Target = outOfRange });
            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, AreaContent.Spin);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(nearest));
        }

        [Test]
        public void HandUse_AreaSkill_NoOrder_TurnsToNearest()
        {
            using var sim = HandUseWorld(AroundContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, AreaContent.Spin);
            var (nearest, _) = TwoRatsInRange(sim);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, AreaContent.Spin);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(nearest));
        }

        /// <summary>A skill on every enemy around its user (Plan 06 M6) needs somebody near, and is used as soon as anybody is.</summary>
        [Test]
        public void HandUse_AreaSkill_NobodyNear_SaysSo()
        {
            const string skill = AreaContent.Spin;
            using var sim = HandUseWorld(AroundContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, skill);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.Tick();

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "No target in range.");
            AssertNotUsed(sim, hero, skill);

            sim.Teleport(rat, new float2(3f, 1.5f));
            sim.Tick();
            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, skill);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rat), "the view turns to it");
        }

        /// <summary>One that only pushes says the same (Plan 06 M8).</summary>
        [Test]
        public void HandUse_Wave_NobodyNear_SaysSo()
        {
            using var sim = HandUseWorld(new PushContent().Add(Content()));
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, PushContent.Wave);
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.Tick();

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "No target in range.");
            AssertNotUsed(sim, hero, PushContent.Wave);
        }

        /// <summary>A group skill targets its user, so a hand use needs nobody within its Range (battle_cry: 6).</summary>
        [Test]
        public void HandUse_GroupSkill_NobodyNear_StillUsed_BuffsUser()
        {
            using var sim = HandUseWorld();
            var hero = sim.Hire("hero", "warrior");
            var friend = sim.Hire("friend", "warrior");
            Send(sim, "arena", hero, friend);
            // Centers 7 apart on both axes: edges about 9.3 apart, past 6.
            sim.Teleport(hero, new float2(1.5f, 1.5f));
            sim.Teleport(friend, new float2(8.5f, 8.5f));
            PutSkill(sim, hero, Slot, "battle_cry");

            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, "battle_cry");
            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, friend, "battle_cry_fx"), Is.False);
        }

        [Test]
        public void UseSlot_Consumable_UsesOneItem()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 3);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(2));
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.True);
        }

        [Test]
        public void UseSlot_ItemRanOut_Refused()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "None left.");
        }

        [Test]
        public void UseSlot_ItemGoneWhilePending_Refused()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 1);
            uint landed = StartSwing(sim, hero);

            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the use waits");
            sim.Unload(hero);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(0), "precondition: unloaded");
            TickUntil(sim, landed);

            AssertRefused(sim, hero, "None left.");
        }

        /// <summary>Waiting wouldn't help, so it isn't "Not ready yet.".</summary>
        [Test]
        public void UseSlot_ItemRanOut_OnCooldown_NoneLeft()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            SetCooling(sim, hero, "drink_rage", 100);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "None left.");
        }

        [Test]
        public void UseSlot_ItemGoneAndOnCooldownWhilePending_NoneLeft()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 1);
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();
            sim.Unload(hero);
            SetCooling(sim, hero, "drink_rage", 100);

            TickUntil(sim, landed);

            AssertRefused(sim, hero, "None left.");
        }

        /// <summary>
        /// The last command wins: an order drops the skill that waits for a cast, and is carried out right after it; also when it
        /// comes in the tick after the cast landed, in which the skill would go.
        /// </summary>
        [Test]
        public void SkillWaits_NewOrder_DropsTheSkill([Values("move", "follow", "attack", "two moves")] string kind, [Values] bool isCastOver)
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = sim.Hire("hero", "warrior");
            var friend = sim.Hire("friend", "warrior");
            Send(sim, "arena", hero, friend);
            sim.Teleport(friend, new float2(1.5f, 6.5f));
            var rat = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            PutSkill(sim, hero, Slot, "drink_rage");
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();
            if (isCastOver)
            {
                TickUntil(sim, landed - 1);
            }

            Assert.That((IsWaiting(sim, hero), sim.EntityManager.IsComponentEnabled<Swing>(hero)), Is.EqualTo((true, !isCastOver)), "precondition: it waits");
            float start = sim.LocalPosition(hero).y;

            switch (kind)
            {
                case "follow":
                    sim.OrderManualFollow(hero, friend);
                    break;

                case "attack":
                    sim.OrderManualAttack(hero, rat);
                    break;

                case "two moves":
                    sim.OrderManualMove(hero, new float2(6.5f, 1.5f));
                    sim.OrderManualMove(hero, new float2(1.5f, 6.5f));
                    break;

                default:
                    sim.OrderManualMove(hero, new float2(1.5f, 6.5f));
                    break;
            }

            AssertDropped(sim, hero);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.EqualTo(!isCastOver), "the cast goes on, and nothing new starts");
            TickUntil(sim, landed);
            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True, "and lands");
            sim.Tick(5);
            Assert.That(sim.LocalPosition(hero).y, Is.GreaterThan(start + 0.3f), "on its way at once");
            AssertNotUsed(sim, hero, "drink_rage");
        }

        /// <summary>Also the one that waits for a basic attack, which the move breaks off, or for the end of a push.</summary>
        [Test]
        public void SkillWaits_ForBlowOrPush_MoveOrder_DropsTheSkill([Values] bool isPush)
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            if (isPush)
            {
                sim.Queue(new PushRequest { Target = hero, Direction = new float2(1f, 0f), Distance = 2f });
                sim.Tick();
            }
            else
            {
                StartSwing(sim, hero);
                MakeBasicAttack(sim, hero);
            }

            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: it waits");

            sim.OrderManualMove(hero, _inTheOpen);

            AssertDropped(sim, hero);
            sim.Tick(80);
            AssertNotUsed(sim, hero, "drink_rage");
            Assert.That(math.distance(sim.LocalPosition(hero), _inTheOpen), Is.LessThan(0.15f));
        }

        /// <summary>The push is over, and the skill would go in the tick the order comes in.</summary>
        [Test]
        public void SkillWaited_PushJustOver_MoveOrder_DropsTheSkill()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            sim.Queue(new PushRequest { Target = hero, Direction = new float2(1f, 0f), Distance = 2f });
            sim.Tick();
            Click(sim, hero, Slot);
            for (int i = 0; i < 60 && sim.EntityManager.IsComponentEnabled<Push>(hero); i++)
            {
                sim.Tick();
            }

            Assert.That((sim.EntityManager.IsComponentEnabled<Push>(hero), IsWaiting(sim, hero)), Is.EqualTo((false, true)), "precondition: it waited for the push, which is over");

            sim.OrderManualMove(hero, _inTheOpen);

            AssertDropped(sim, hero);
            sim.Tick(80);
            AssertNotUsed(sim, hero, "drink_rage");
            Assert.That(math.distance(sim.LocalPosition(hero), _inTheOpen), Is.LessThan(0.15f));
        }

        /// <summary>
        /// Requests carry no order of arrival: of a use and an order in one tick the order counts as the later one, so it drops a
        /// busy character's skill; a free one uses it first, then walks.
        /// </summary>
        [Test]
        public void SkillAndMoveOrder_SameTick_OnlyFreeCharacterUses([Values] bool isBusy, [Values] bool isUseFirst)
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            uint free = isBusy ? StartSwing(sim, hero) : sim.CurrentTick;
            var order = new ManualMoveRequest { Character = hero, Position = sim.ToWorld("arena", _inTheOpen) };
            if (isUseFirst)
            {
                Click(sim, hero, Slot);
                sim.Queue(order);
            }
            else
            {
                sim.Queue(order);
                Click(sim, hero, Slot);
            }

            sim.Tick();

            if (isBusy)
            {
                AssertDropped(sim, hero);
                TickUntil(sim, free);
                AssertNotUsed(sim, hero, "drink_rage");
            }
            else
            {
                AssertUsedNow(sim, hero, "drink_rage");
            }

            sim.Tick(80);
            Assert.That(math.distance(sim.LocalPosition(hero), _inTheOpen), Is.LessThan(0.15f));
        }

        /// <summary>The skill is the later command: it goes right after the cast, and then the hero walks.</summary>
        [Test]
        public void SkillAfterMoveOrder_DuringCast_UsedThenWalks()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            uint landed = StartSwing(sim, hero);
            sim.OrderManualMove(hero, _inTheOpen);
            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: it waits");

            TickUntil(sim, landed);

            AssertUsedNow(sim, hero, "drink_rage");
            sim.Tick(80);
            Assert.That(math.distance(sim.LocalPosition(hero), _inTheOpen), Is.LessThan(0.15f));
        }

        /// <summary>
        /// A potion takes no time, so an order leaves it waiting. The move order breaks off the basic attack it waits for, and leaves a
        /// skill alone; either way it is drunk before the walk.
        /// </summary>
        [Test]
        public void PotionWaits_MoveOrder_DrunkThenWalks([Values] bool isBasicAttack)
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 1);
            uint landed = StartSwing(sim, hero);
            if (isBasicAttack)
            {
                MakeBasicAttack(sim, hero);
            }

            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the use waits");
            Assert.That(sim.CurrentTick + 1, Is.LessThan(landed), "precondition: the swing doesn't end by itself");

            sim.OrderManualMove(hero, new float2(1.5f, 2.5f));

            if (!isBasicAttack)
            {
                Assert.That((IsWaiting(sim, hero), sim.EntityManager.IsComponentEnabled<Swing>(hero)), Is.EqualTo((true, true)), "the skill goes on");
                TickUntil(sim, landed);
            }

            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move));
            sim.Tick(20);
            Assert.That(sim.LocalPosition(hero).y, Is.GreaterThan(2.3f), "then it walks");
        }

        /// <summary>
        /// A move order ends when its character stands still with its body over the point, stuck there; one that swings stands
        /// still too, but isn't stuck, and goes on to the point.
        /// </summary>
        [Test]
        public void UseSlot_BodyOverItsPoint_MoveOrderCarriedOutAfter()
        {
            var content = SlowContent();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MoveSpeed = 20;
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "battle_cry");
            var point = new float2(2.5f, 1.5f);
            sim.OrderManualMove(hero, point);
            for (int tick = 0; tick < 100 && math.distance(sim.LocalPosition(hero), point) > 0.25f; tick++)
            {
                sim.Tick();
            }

            Click(sim, hero, Slot);
            sim.Tick();
            AssertUsedNow(sim, hero, "battle_cry");
            Assert.That(math.distance(sim.LocalPosition(hero), point), Is.InRange(0.12f, 0.29f), "precondition: its body is over the point, its center not there");

            for (int i = 0; i <= SwingTicks; i++)
            {
                sim.Tick();
                Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move), $"remembered, tick {i}");
            }

            sim.Tick(15);
            Assert.That(math.distance(sim.LocalPosition(hero), point), Is.LessThan(0.101f), "carried out");
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        /// <summary>A waiting use outlasts the order beside it: a potion one given after it, a skill one given before it.</summary>
        [Test]
        public void UseWaits_AttackTargetDies_StillUsed([Values] bool isSkill)
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            uint landed = StartSwing(sim, hero);
            if (isSkill)
            {
                PutSkill(sim, hero, Slot, "drink_rage");
                sim.OrderManualAttack(hero, rat);
                Click(sim, hero, Slot);
                sim.Tick();
            }
            else
            {
                PutItem(sim, hero, Slot, "rage_potion");
                sim.Give(hero, "rage_potion", 1);
                Click(sim, hero, Slot);
                sim.Tick();
                sim.OrderManualAttack(hero, rat);
            }

            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Attack), "precondition: it is to attack the rat");
            sim.RequestDamage(rat, 1000);
            sim.Tick(2);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None), "precondition: the rat is dead");
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the use still waits");
            TickUntil(sim, landed);

            AssertUsedNow(sim, hero, "drink_rage");
        }

        [Test]
        public void UseSlot_SwingingSkill_MoveOrder_LandsThenWalks()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            uint landed = StartSwing(sim, hero);
            uint ready = new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(hero)).GetReadyTick(new ContentId("battle_cry"));

            var place = sim.LocalPosition(hero);
            sim.OrderManualMove(hero, new float2(1.5f, 2.5f));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True);
            TickUntil(sim, landed - 1);
            Assert.That(sim.LocalPosition(hero), Is.EqualTo(place), "it stands until the impact");
            sim.Tick(2);

            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True, "the effect");
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(hero)).GetReadyTick(new ContentId("battle_cry")), Is.EqualTo(ready).And.GreaterThan(sim.CurrentTick), "the cooldown is spent once");
            Assert.That(IsWaiting(sim, hero), Is.False, "and it is not tried again");
            Assert.That(sim.LocalPosition(hero).y, Is.GreaterThan(place.y), "on its way");
        }

        /// <summary>Only clicks of one tick count as a double click; a second one in the next tick is a use of its own.</summary>
        [Test]
        public void UseSlot_TwiceInConsecutiveTicks_SecondRefused()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 3);

            Click(sim, hero, Slot);
            sim.Tick();
            AssertUsedNow(sim, hero, "drink_rage");
            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "Not ready yet.");
            sim.Tick(40);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(2), "one potion, also once the cooldown is over");
        }

        [Test]
        public void UseSlot_NewerUse_ReplacesPending()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            PutSkill(sim, hero, OtherSlot, "second_wind");
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the first use waits");

            Click(sim, hero, OtherSlot);
            TickUntil(sim, landed);
            AssertUsedNow(sim, hero, "second_wind");
            sim.Tick(2);

            AssertNotUsed(sim, hero, "drink_rage");
        }

        /// <summary>What the player asked for is done, whatever the view shows by then.</summary>
        [Test]
        public void UseSlot_GroupUnwatchedWhilePending_UsedAfterTheSwing()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the use waits");

            sim.Observe(Entity.Null);
            Assert.That(IsWaiting(sim, hero), Is.True);
            TickUntil(sim, landed);

            AssertUsedNow(sim, hero, "drink_rage");
        }

        /// <summary>The player clicks on what the last tick showed: a character that died in it.</summary>
        [Test]
        public void UseSlot_CharacterDiedSameTick_Refused()
        {
            using var sim = HandUseWorld();
            var hero = HeroWithFriend(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: it died");

            Click(sim, hero, Slot);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(new[] { "Character is dead." }));
        }

        [Test]
        public void UseSlot_DiesWhilePending_Dropped()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = HeroWithFriend(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the use waits");

            sim.RequestDamage(hero, 100000);
            sim.Tick();
            sim.Rejoin(GroupOf(sim, hero));
            Assert.That(sim.EntityManager.HasComponent<ManualOrder>(hero), Is.True, "precondition: it is back");
            Assert.That(IsWaiting(sim, hero), Is.False);
            TickUntil(sim, landed + 2);

            AssertNotUsed(sim, hero, "drink_rage");
        }

        [Test]
        public void UseSlot_SlotChangedSinceSeen_Refused()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = Slot, SkillId = new ContentId("second_wind") });
            sim.Tick();

            AssertRefused(sim, hero, "The skill bar changed.");
            AssertNotUsed(sim, hero, "drink_rage");
        }

        /// <summary>It names nothing, so only the range check refuses it like this: an empty slot has its own reason.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void UseSlot_NoSuchSlot_Refused(bool isPastEnd)
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            int slot = isPastEnd ? sim.EntityManager.GetBuffer<SkillBarSlot>(hero, true).Length : -1;

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = slot });
            sim.Tick();

            AssertRefused(sim, hero, "The skill bar changed.");
        }

        /// <summary>An empty slot names nothing to use, so it must not wipe a use that waits.</summary>
        [Test]
        public void UseSlot_EmptySlot_RefusedAndKeepsPending()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();

            Click(sim, hero, OtherSlot);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(new[] { "The skill bar slot is empty." }));
            Assert.That(IsWaiting(sim, hero), Is.True);
        }

        /// <summary>
        /// A skill whose requirements are not met says only that (Yura, 2026-12-20, M2 answer 6), also while it cools down:
        /// waiting wouldn't help. Whirlwind tied to swords and axes, the hero holding none.
        /// </summary>
        [Test]
        public void HandUse_RequirementsNotMet_SaysSo([Values] bool isCooling)
        {
            var content = new TestContent().CreateWithBoundWhirlwind();
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "whirlwind");
            if (isCooling)
            {
                SetCooling(sim, hero, "whirlwind", 100);
            }

            TwoRatsInRange(sim);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "Requirements not met.");
            AssertNotUsed(sim, hero, "whirlwind");
        }

        /// <summary>
        /// A ready skill the hero has too little mana for is refused with its reason; while it cools down too, the cooldown is
        /// the reason (mana comes back by itself, so waiting helps against both).
        /// </summary>
        [Test]
        public void HandUse_NoMana_SaysSo([Values] bool isCooling)
        {
            using var sim = HandUseWorld(CostlyWhirlwind(Content()));
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "whirlwind");
            sim.SetMana(hero, 7);
            if (isCooling)
            {
                SetCooling(sim, hero, "whirlwind", 100);
            }

            TwoRatsInRange(sim);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, isCooling ? "Not ready yet." : "Not enough mana.");
            AssertNotUsed(sim, hero, "whirlwind");
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(7));
        }

        /// <summary>
        /// A use waits for the swing in progress; a stance's drain takes of the mana it had when it was clicked before its
        /// turn: refused with the same words.
        /// </summary>
        [Test]
        public void WaitingUse_ManaSpentMeanwhile_RefusedWithWords()
        {
            var content = new ToggleContent().Create();
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = SwingTicks;
            using var sim = HandUseWorld(CostlyWhirlwind(content));
            var hero = Hero(sim);
            var (rat, _) = TwoRatsInRange(sim);
            PutSkill(sim, hero, Slot, "whirlwind");
            sim.SetKnownLevel(hero, ToggleContent.Berserker, 1);
            PutSkill(sim, hero, OtherSlot, ToggleContent.Berserker);
            sim.SwitchToggle(hero, ToggleContent.Berserker, true);
            // The drain comes once a second, on the ticks divisible by 10: here four ticks after the click's.
            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            while (sim.CurrentTick % ticksPerSecond != 4)
            {
                sim.Tick();
            }

            sim.SetMana(hero, 8);
            uint landed = StartSwing(sim, hero);

            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: enough mana, so the use waits");
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero), Is.EqualTo(new Mana { Current = 8 }), "precondition: nothing taken yet");
            TickUntil(sim, landed - 1);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero), Is.EqualTo(new Mana { Current = 7, Fraction = 50 }), "precondition: the stance's drain");
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: still waiting");
            TickUntil(sim, landed);

            AssertRefused(sim, hero, "Not enough mana.");
            AssertNotUsed(sim, hero, "whirlwind");
        }

        /// <summary>
        /// A rage potion (level 3) used by hand on a hero with a level 5 Battle cry of its group (ExclusiveContent): the
        /// player reads why, and neither the potion nor its cooldown is spent. A Battle cry used by hand on a group whose
        /// only member holds the rage potion's is refused with the same words.
        /// </summary>
        [Test]
        public void HandUse_StrongerEffect_SaysSo([Values] bool isItem)
        {
            using var sim = HandUseWorld(new ExclusiveContent().Create());
            var hero = Hero(sim);
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(hero);
            if (isItem)
            {
                effects.Add(new ActiveEffect { EffectId = new ContentId("battle_cry_fx"), Source = hero, Level = 5, PowerPercent = 200, RemainingTicks = 100 });
                PutItem(sim, hero, Slot, "rage_potion");
                sim.Give(hero, "rage_potion", 1);
            }
            else
            {
                effects.Add(new ActiveEffect { EffectId = new ContentId("rage_fx"), Source = hero, Level = 3, PowerPercent = 100, RemainingTicks = 200 });
                PutSkill(sim, hero, Slot, "battle_cry");
            }

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "A stronger or longer effect of this kind is active.");
            AssertNotUsed(sim, hero, isItem ? "drink_rage" : "battle_cry");
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(isItem ? 1 : 0));
            var skill = new ContentId(isItem ? "drink_rage" : "battle_cry");
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(hero)).IsReady(skill, sim.CurrentTick), Is.True, "no cooldown spent");
        }

        /// <summary>
        /// A level 3 Battle cry by hand over a fresh rage potion's effect (level 3 too, the shipped and test durations 100
        /// against 200 ticks): the longer one stays (Yura, 2026-12-22), so the cry is refused with the same words.
        /// </summary>
        [Test]
        public void HandUse_EqualLevelShorter_SaysSo()
        {
            using var sim = HandUseWorld(new ExclusiveContent().Create());
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 1);
            Click(sim, hero, Slot);
            sim.Tick();
            var rage = sim.EntityManager.GetBuffer<ActiveEffect>(hero).AsNativeArray().ToArray().Single(effect => effect.EffectId == new ContentId("rage_fx"));
            Assert.That((rage.Level, rage.RemainingTicks > 100), Is.EqualTo((ExclusiveContent.PotionPriority, true)), "precondition: a fresh potion");
            sim.SetKnownLevel(hero, "battle_cry", 3);
            PutSkill(sim, hero, Slot, "battle_cry");

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "A stronger or longer effect of this kind is active.");
            AssertNotUsed(sim, hero, "battle_cry");
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(hero)).IsReady(new ContentId("battle_cry"), sim.CurrentTick), Is.True, "no cooldown spent");
        }

        /// <summary>A skill removed from content since the slot was filled.</summary>
        [Test]
        public void UseSlot_UnknownSkill_RefusedWithReason()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "no_such_skill");

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "This slot can't be used.");
        }

        /// <summary>An item removed from content since the slot was filled: the count is asked first, as for any item.</summary>
        [Test]
        public void UseSlot_UnknownItem_RefusedWithReason([Values] bool isHeld)
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "no_such_item");
            if (isHeld)
            {
                sim.Put(sim.InventoryOf(hero), 0, "no_such_item", 1);
            }

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, isHeld ? "This slot can't be used." : "None left.");
        }

        [Test]
        public void UseSlot_TwiceSameTick_OnceUsed_NoMessage()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 3);

            Click(sim, hero, Slot);
            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That(Rejections(sim), Is.Empty);
            sim.Tick(40);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(2), "one potion, also once the cooldown is over");
        }

        [Test]
        public void UseSlot_RefusedTwiceSameTick_OneMessage()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");

            Click(sim, hero, Slot);
            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "None left.");
        }

        /// <summary>Requests are handled in slot order, whatever the order of the clicks.</summary>
        [Test]
        public void UseSlot_TwoSlotsSameTick_LowerSlotUsed([Values(false, true)] bool reversed)
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            PutSkill(sim, hero, OtherSlot, "second_wind");

            Click(sim, hero, reversed ? OtherSlot : Slot);
            Click(sim, hero, reversed ? Slot : OtherSlot);
            sim.Tick();

            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That(Rejections(sim), Is.EqualTo(new[] { "Already using a slot." }));
        }

        [Test]
        public void UseSlot_OnAutobattle_Refused()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            sim.SetControlMode(hero, ControlMode.Auto);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "Character is not under manual control.");
            AssertNotUsed(sim, hero, "drink_rage");
        }

        [Test]
        public void SwitchToAuto_DropsPendingUse()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            uint landed = StartSwing(sim, hero);
            Click(sim, hero, Slot);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the use waits");

            sim.SetControlMode(hero, ControlMode.Auto);
            Assert.That(IsWaiting(sim, hero), Is.False);
            sim.SetControlMode(hero, ControlMode.Manual);
            TickUntil(sim, landed + 2);

            AssertNotUsed(sim, hero, "drink_rage");
        }

        [Test]
        public void UseSlot_NotWatchedGroup_Refused()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            sim.Observe(Entity.Null);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "Character's group is not observed.");
        }

        [Test]
        public void UseSlot_InHub_Refused()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            sim.Recall(GroupOf(sim, hero));

            Click(sim, hero, Slot);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(new[] { "Character is not in a location." }));
        }

        [Test]
        public void UseSlot_KeepsAttackOrder_ResumesAfter()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            var (nearest, _) = TwoRatsInRange(sim);
            SetCooling(sim, hero, "slash", 0);
            sim.Queue(new ManualAttackRequest { Character = hero, Target = nearest });

            Click(sim, hero, Slot);
            sim.Tick();
            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).Target), Is.EqualTo((ManualOrderKind.Attack, nearest)));
            sim.Tick();

            AssertUsedNow(sim, hero, "slash");
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(nearest));
        }

        /// <summary>A leader's attack order stays its focus group's target in the tick the leader uses a slot.</summary>
        [Test]
        public void UseSlot_FocusLeader_GroupKeepsItsTarget()
        {
            using var sim = HandUseWorld();
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            Send(sim, "arena", leader, member);
            sim.SetGroupTargetMode(GroupOf(sim, leader), GroupTargetMode.Focus);
            sim.SetAutoAttack(member, true);
            sim.SetControlMode(member, ControlMode.Auto);
            PutSkill(sim, leader, Slot, "drink_rage");
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(3.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(3.5f, 4.5f));
            var ordered = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.Queue(new ManualAttackRequest { Character = leader, Target = ordered });
            Click(sim, leader, Slot);
            sim.Tick();

            AssertUsedNow(sim, leader, "drink_rage");
            Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(member).TargetPosition, Is.EqualTo(sim.EntityManager.GetComponentData<LocalTransform>(ordered).Position.xy));
        }

        /// <summary>
        /// A leader that walks to use a slot on somebody else keeps its attack order, and with it its focus group's target in every
        /// tick; its group goes for that one without a pause.
        /// </summary>
        [Test]
        public void WalkingLeader_FocusGroupKeepsItsTarget()
        {
            using var sim = HandUseWorld(CostlyMend());
            var leader = sim.Hire("leader", "warrior");
            var named = sim.Hire("named", "warrior");
            var member = sim.Hire("member", "warrior");
            Send(sim, "arena", leader, named, member);
            sim.SetGroupTargetMode(GroupOf(sim, leader), GroupTargetMode.Focus);
            PutSkill(sim, leader, Slot, "mend");
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(named, new float2(8.5f, 1.5f));
            sim.Teleport(member, new float2(1.5f, 3.5f));
            sim.SpawnEnemy("rat", "arena", new float2(3.5f, 4.5f));
            var ordered = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 9.5f));
            sim.SetAutoAttack(member, true);
            sim.SetControlMode(member, ControlMode.Auto);
            sim.OrderManualAttack(leader, ordered);
            var target = sim.EntityManager.GetComponentData<LocalTransform>(ordered).Position.xy;

            Click(sim, leader, Slot, UnitAim(named));
            int mana = sim.EntityManager.GetComponentData<Mana>(leader).Current;
            WalkUntilUsed(sim, leader, "mend", mana, eachTick: () =>
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(member), Is.True);
                Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(member).TargetPosition, Is.EqualTo(target));
            });

            Assert.That((OrderOf(sim, leader).Kind, OrderOf(sim, leader).Target), Is.EqualTo((ManualOrderKind.Attack, ordered)));
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(leader).TargetPosition, Is.EqualTo(target), "the order goes on");
        }

        /// <summary>A member that keeps to its leader sets out once while the leader walks to use a slot, and stops once.</summary>
        [Test]
        public void WalkingLeader_FollowerDoesNotJitter()
        {
            using var sim = HandUseWorld(CostlyMend());
            var named = sim.Hire("named", "warrior");
            var leader = sim.Hire("leader", "warrior");
            var follower = sim.Hire("follower", "warrior");
            Send(sim, "field", leader, named, follower);
            PutSkill(sim, leader, Slot, "mend");
            sim.Teleport(leader, new float2(3.5f, 1.5f));
            sim.Teleport(follower, new float2(1.5f, 1.5f));
            sim.Teleport(named, new float2(18.5f, 1.5f));
            sim.SetSearchRadius(follower, 1f);
            sim.SetControlMode(follower, ControlMode.Auto);
            int mana = sim.EntityManager.GetComponentData<Mana>(leader).Current;
            bool wasWalking = false;
            int changes = 0;

            Click(sim, leader, Slot, UnitAim(named));
            WalkUntilUsed(sim, leader, "mend", mana, eachTick: CountChange);
            for (int i = 0; i < 40; i++)
            {
                sim.Tick();
                CountChange();
            }

            Assert.That(changes, Is.EqualTo(2), "it set out and stopped");

            void CountChange()
            {
                bool isWalking = sim.EntityManager.IsComponentEnabled<MoveIntent>(follower);
                changes += isWalking != wasWalking ? 1 : 0;
                wasWalking = isWalking;
            }
        }

        /// <summary>The walk autobattle left behind ends in the very tick the player takes over with a slot.</summary>
        [Test]
        public void UseSlot_TakenOverSameTick_StandsStill()
        {
            using var sim = HandUseWorld();
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            // Beyond the auto-attack's radius under manual control.
            sim.SetAutoAttack(hero, true);
            sim.SetControlMode(hero, ControlMode.Auto);
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True, "precondition: autobattle walks");

            sim.Queue(new SetControlModeRequest { Character = hero, Mode = ControlMode.Manual });
            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, "drink_rage");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
        }

        [Test]
        public void SameSeed_SameResult_WithHandUses()
        {
            ulong first = RunField(usesSlots: true);

            Assert.That(RunField(usesSlots: true), Is.EqualTo(first));
            Assert.That(RunField(usesSlots: false), Is.Not.EqualTo(first), "the hand uses did something");
        }

        /// <summary>A hero on manual control and one on autobattle in the field for 400 ticks; the state hash at the end.</summary>
        private ulong RunField(bool usesSlots)
        {
            using var sim = new SimTestWorld(AroundContent(), seed: 5);
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");
            Send(sim, "field", hero, other);
            sim.SetAutoAttack(other, true);
            sim.SetControlMode(other, ControlMode.Auto);
            PutSkill(sim, hero, 0, "battle_cry");
            PutSkill(sim, hero, 1, AreaContent.Spin);
            PutSkill(sim, hero, 2, "mend");
            PutItem(sim, hero, 3, "rage_potion");
            sim.Give(hero, "rage_potion", 5);
            sim.OrderManualMove(hero, new float2(10.5f, 9.5f));
            for (int tick = 0; tick < 400; tick++)
            {
                if (usesSlots && tick % 15 == 0)
                {
                    int slot = tick / 15 % 4;
                    // The heal names the other one: out of reach the hero walks to it.
                    Click(sim, hero, slot, slot == 2 ? UnitAim(other) : default);
                }

                sim.Tick();
            }

            return new SimStateHasher().Hash(sim);
        }

        [Test]
        public void HandUse_NamedBody_RaisedThoughAnotherIsNearer()
        {
            using var sim = HandUseWorld(RaisingContent());
            var (raiser, _, named) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(5.5f, 1.5f));

            Click(sim, raiser, Slot, new SkillAim { Kind = AimKind.Unit, Unit = named });
            sim.Tick();

            AssertUsedNow(sim, raiser, ReviveContent.Resurrection);
            Assert.That(SwingOf(sim, raiser).Target, Is.EqualTo(named));
        }

        /// <summary>
        /// The named body is binding: out of range the hero walks up to it, past the one in range, and the mana or the scroll goes
        /// only when the raising starts.
        /// </summary>
        [Test]
        public void HandUse_NamedBody_OutOfRange_WalksUpAndRaises([Values] bool isScroll)
        {
            using var sim = HandUseWorld(RaisingContent());
            var (raiser, _, named) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(8.5f, 1.5f));
            int mana = PutRaising(sim, raiser, isScroll);

            Click(sim, raiser, Slot, UnitAim(named));
            WalkUntilUsed(sim, raiser, isScroll ? ReviveContent.ReadScroll : ReviveContent.Resurrection, mana, isScroll ? 1 : 0);

            Assert.That((SwingOf(sim, raiser).Target, sim.CountOf(raiser, ReviveContent.Scroll)), Is.EqualTo((named, 0)));
            Assert.That(sim.EntityManager.GetComponentData<Mana>(raiser).Current, Is.EqualTo(isScroll ? mana : mana - ReviveContent.ManaCost));
        }

        /// <summary>Two walk to one body: the nearer reads its scroll, and the other one stops with the reason as the body gets up.</summary>
        [Test]
        public void HandUse_TwoWalkToOneBody_SecondKeepsItsScroll()
        {
            using var sim = HandUseWorld(RaisingContent());
            var (farther, _, named) = RaiserAndTwoDead(sim, new float2(1.5f, 8.5f), new float2(8.5f, 1.5f));
            var nearer = sim.FindCharacter("friend");
            sim.Teleport(nearer, new float2(4.5f, 2.5f));
            foreach (var raiser in new[] { farther, nearer })
            {
                PutRaising(sim, raiser, isScroll: true);
                Click(sim, raiser, Slot, UnitAim(named));
            }

            sim.Tick();
            Assert.That((IsWaiting(sim, nearer), IsWaiting(sim, farther)), Is.EqualTo((true, true)), "precondition: both walk");
            for (int i = 0; i < 40 && IsWaiting(sim, farther); i++)
            {
                sim.Tick();
            }

            AssertRefused(sim, farther, NoLonger);
            Assert.That((sim.CountOf(nearer, ReviveContent.Scroll), sim.CountOf(farther, ReviveContent.Scroll)), Is.EqualTo((0, 1)));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(farther), Is.False, "it stands");
        }

        [Test]
        public void WalkToBody_ScrollGone_NoneLeft()
        {
            using var sim = HandUseWorld(RaisingContent());
            var (raiser, _, named) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(8.5f, 1.5f));
            PutRaising(sim, raiser, isScroll: true);
            Click(sim, raiser, Slot, UnitAim(named));
            sim.Tick(3);
            Assert.That(IsWaiting(sim, raiser), Is.True, "precondition: on its way");

            var inventory = sim.EntityManager.GetBuffer<InventorySlot>(raiser);
            for (int i = 0; i < inventory.Length; i++)
            {
                inventory[i] = default;
            }

            sim.Tick();

            AssertRefused(sim, raiser, "None left.");
            AssertNotUsed(sim, raiser, ReviveContent.ReadScroll);
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(raiser), Is.False, "it stands");
        }

        /// <summary>A dead member of another group in range can't be raised, and nobody of the own group is in its place.</summary>
        [Test]
        public void HandUse_NamedBody_OfAnotherGroup_RefusedAndNothingSpent([Values] bool isScroll)
        {
            using var sim = HandUseWorld(RaisingContent());
            var stranger = sim.Hire("stranger", "warrior");
            Send(sim, "arena", stranger);
            var (raiser, _, _) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(3.5f, 1.5f));
            sim.Teleport(stranger, new float2(2.5f, 2.5f));
            sim.RequestDamage(stranger, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(stranger), Is.True, "precondition: it lies there");
            int mana = PutRaising(sim, raiser, isScroll);

            Click(sim, raiser, Slot, UnitAim(stranger));
            sim.Tick();

            AssertNamedRefused(sim, raiser, isScroll, mana, NoLonger);
        }

        /// <summary>
        /// The use waits for a swing and another one raises the named member meanwhile (the request is what a cast ends in): it
        /// stands when the swing is over, or is just getting up. The other body in range is not taken in its place.
        /// </summary>
        [Test]
        public void WaitingUse_NamedMemberRaisedMeanwhile_RefusedAndNothingSpent([Values] bool isScroll, [Values] bool standsAlready)
        {
            const int LongSwing = 20;
            var content = RaisingContent();
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = LongSwing;
            using var sim = HandUseWorld(content);
            var (raiser, _, named) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(3.5f, 1.5f));
            int mana = PutRaising(sim, raiser, isScroll);
            uint landed = StartSwing(sim, raiser);
            Click(sim, raiser, Slot, new SkillAim { Kind = AimKind.Unit, Unit = named });
            // A rise takes 10 ticks.
            TickUntil(sim, landed - (standsAlready ? 15u : 5u));
            Assert.That(IsWaiting(sim, raiser), Is.True, "precondition: it waits for the swing");
            sim.Queue(new ReviveRequest { Character = named, Percent = 30 });

            TickUntil(sim, landed);

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(named), Is.EqualTo(!standsAlready), "precondition: whether it stands already");
            AssertNamedRefused(sim, raiser, isScroll, mana, NoLonger);
        }

        /// <summary>
        /// The raiser is out of the named body's range once its swing is over: it walks there, or, with an order given meanwhile,
        /// is refused, and the other body in range is not raised instead.
        /// </summary>
        [Test]
        public void WaitingUse_NamedBodyOutOfRangeMeanwhile_WalksUnlessOrdered([Values] bool isOrderedScroll)
        {
            var content = RaisingContent();
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = SwingTicks;
            using var sim = HandUseWorld(content);
            var (raiser, near, named) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(5.5f, 1.5f));
            int mana = PutRaising(sim, raiser, isOrderedScroll);
            uint landed = StartSwing(sim, raiser);
            Click(sim, raiser, Slot, new SkillAim { Kind = AimKind.Unit, Unit = named });
            sim.Tick();
            var place = new float2(1.5f, isOrderedScroll ? 2.5f : 5.5f);
            sim.Teleport(raiser, place);
            Assert.That(math.distance(place, new float2(2.5f, 1.5f)), Is.LessThan(isOrderedScroll ? ReviveContent.ScrollRange : ReviveContent.Range), "precondition: the other body stays in range");
            Assert.That(math.distance(place, new float2(5.5f, 1.5f)), Is.GreaterThan((isOrderedScroll ? ReviveContent.ScrollRange : ReviveContent.Range) + 0.3f), "precondition: the named one doesn't");

            if (isOrderedScroll)
            {
                sim.OrderManualAttack(raiser, sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.4f)));
            }

            TickUntil(sim, landed);

            if (isOrderedScroll)
            {
                AssertNamedRefused(sim, raiser, isScroll: true, mana, TooFar);
            }
            else
            {
                Assert.That(IsWaiting(sim, raiser), Is.True, "precondition: it walks");
                WalkUntilUsed(sim, raiser, ReviveContent.Resurrection, mana);
                Assert.That(SwingOf(sim, raiser).Target, Is.EqualTo(named));
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(near), Is.True);
        }

        /// <summary>The body the player names is taken though another member raises it and a free one lies there.</summary>
        [Test]
        public void HandUse_NamedBodyBeingRaised_StillTaken()
        {
            using var sim = HandUseWorld(RaisingContent());
            var (raiser, _, named) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(5.5f, 1.5f));
            StartRaising(sim, "friend", named);

            Click(sim, raiser, Slot, new SkillAim { Kind = AimKind.Unit, Unit = named });
            sim.Tick();

            AssertUsedNow(sim, raiser, ReviveContent.Resurrection);
            Assert.That(SwingOf(sim, raiser).Target, Is.EqualTo(named));
        }

        /// <summary>A use that names nobody raises nobody, though bodies lie in range: the reason is said, nothing is spent, nobody walks.</summary>
        [Test]
        public void Raising_NamesNobody_RefusedAndNothingSpent([Values] bool isScroll, [Values(AimKind.None, AimKind.Unit)] AimKind kind)
        {
            using var sim = HandUseWorld(RaisingContent());
            var (raiser, _, _) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(3.2f, 1.5f));
            int mana = PutRaising(sim, raiser, isScroll);

            Click(sim, raiser, Slot, new SkillAim { Kind = kind });
            sim.Tick();

            AssertNamedRefused(sim, raiser, isScroll, mana, "Nobody to raise here.");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(raiser), Is.False);
        }

        /// <summary>A scroll picks its target as the skill does: the named body, and one scroll goes.</summary>
        [Test]
        public void HandUse_Scroll_NamedBody_OneUsedUp()
        {
            using var sim = HandUseWorld(RaisingContent());
            var (raiser, _, named) = RaiserAndTwoDead(sim, new float2(2.5f, 1.5f), new float2(3.5f, 1.5f));
            PutItem(sim, raiser, Slot, ReviveContent.Scroll);
            sim.Give(raiser, ReviveContent.Scroll, 2);

            Click(sim, raiser, Slot, new SkillAim { Kind = AimKind.Unit, Unit = named });
            sim.Tick();

            AssertUsedNow(sim, raiser, ReviveContent.ReadScroll);
            Assert.That((SwingOf(sim, raiser).Target, sim.CountOf(raiser, ReviveContent.Scroll)), Is.EqualTo((named, 1)));
        }

        /// <summary>The ally the player names is healed though another one in range is more wounded, also when it needs no healing.</summary>
        [Test]
        public void HandUse_NamedAlly_HealedThoughAnotherIsMoreWounded([Values] bool isAtFullHealth)
        {
            using var sim = HandUseWorld(CostlyMend());
            var (healer, _, named) = HealerAndTwo(sim);
            if (isAtFullHealth)
            {
                SetHealth(sim, named, 100, 100);
            }

            Click(sim, healer, Slot, UnitAim(named));
            sim.Tick();

            AssertUsedNow(sim, healer, "mend");
            Assert.That((SwingOf(sim, healer).Target, SwingOf(sim, healer).Aim.Kind), Is.EqualTo((named, AimKind.Unit)));
        }

        /// <summary>
        /// Once the cast has begun the heal lands on the named ally though it left the reach; one that died meanwhile is lost to it,
        /// also when a Rejoin has it back, alive and in reach, by the impact.
        /// </summary>
        [Test]
        public void HandUse_NamedAlly_LostDuringCast_HealedUnlessItDied([Values] bool isDead)
        {
            var content = CostlyMend();
            content.Skills.Find(skill => skill.Key == "mend").ImpactTicks = SwingTicks;
            using var sim = HandUseWorld(content);
            var (healer, mostWounded, named) = HealerAndTwo(sim);
            Click(sim, healer, Slot, UnitAim(named));
            sim.Tick();
            AssertUsedNow(sim, healer, "mend");
            uint impact = SwingOf(sim, healer).ImpactTick;

            if (isDead)
            {
                sim.RequestDamage(named, 100000);
                sim.Tick();
                sim.Rejoin(GroupOf(sim, named));
                Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(named), Is.False, "precondition: it is back");
                sim.Teleport(named, new float2(2.5f, 1.5f));
                SetHealth(sim, named, 50, 100);
            }
            else
            {
                sim.Teleport(named, new float2(8.5f, 8.5f));
            }

            Assert.That(sim.CurrentTick, Is.LessThan(impact), "precondition: still casting");
            int before = HealthOf(sim, named);
            TickUntil(sim, impact + 1);

            Assert.That(HealthOf(sim, named) > before, Is.EqualTo(!isDead));
            Assert.That(HealthOf(sim, mostWounded), Is.EqualTo(20), "nobody else");
        }

        [Test]
        public void HandUse_NamedAlly_TheUserItself()
        {
            using var sim = HandUseWorld(CostlyMend());
            var (healer, _, _) = HealerAndTwo(sim);

            Click(sim, healer, Slot, UnitAim(healer));
            sim.Tick();

            AssertUsedNow(sim, healer, "mend");
            Assert.That(SwingOf(sim, healer).Target, Is.EqualTo(healer));
        }

        /// <summary>Out of reach the healer walks to the named ally, past the more wounded one, also while that one walks away.</summary>
        [Test]
        public void HandUse_NamedAlly_OutOfReach_WalksUpAndHeals([Values] bool isLeaving)
        {
            using var sim = HandUseWorld(CostlyMend());
            var (healer, _, named) = HealerAndTwo(sim);
            sim.Teleport(named, new float2(6.5f, 1.5f));
            if (isLeaving)
            {
                sim.AddModifier(named, StatType.MoveSpeed, -60);
                sim.OrderManualMove(named, new float2(9.4f, 1.5f));
            }

            int mana = sim.EntityManager.GetComponentData<Mana>(healer).Current;
            Click(sim, healer, Slot, UnitAim(named));
            WalkUntilUsed(sim, healer, "mend", mana);

            Assert.That(SwingOf(sim, healer).Target, Is.EqualTo(named));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(named), Is.EqualTo(isLeaving), "precondition: whether it still walks");
            Assert.That(sim.EntityManager.GetComponentData<Mana>(healer).Current, Is.EqualTo(mana - 8));
        }

        /// <summary>The named ally dies on the way: the healer stops, and the wounded one in range is not healed in its place.</summary>
        [Test]
        public void WalkToAlly_DiesOnTheWay_RefusedAndNothingSpent()
        {
            using var sim = HandUseWorld(CostlyMend());
            var (healer, _, named) = HealerAndTwo(sim);
            sim.Teleport(named, new float2(8.5f, 1.5f));
            Click(sim, healer, Slot, UnitAim(named));
            sim.Tick(2);
            Assert.That((IsWaiting(sim, healer), sim.EntityManager.IsComponentEnabled<MoveIntent>(healer)), Is.EqualTo((true, true)), "precondition: on its way");

            sim.RequestDamage(named, 100000);
            sim.Tick();
            var place = sim.LocalPosition(healer);
            sim.Tick();

            AssertMendRefused(sim, healer, OnlyMembers);
            sim.Tick(3);
            Assert.That(math.distance(sim.LocalPosition(healer), place), Is.LessThan(0.01f), "it stands");
        }

        /// <summary>
        /// A named ally is binding: whatever keeps the skill from it, the wounded one in range is not healed in its place. The attack
        /// order of the same tick is the later one, so nobody walks to the one out of reach.
        /// </summary>
        [Test]
        public void HandUse_NamedAlly_NotToBeHealed_RefusedAndNothingSpent([Values] Unhealable reason)
        {
            using var sim = HandUseWorld(CostlyMend());
            Entity stranger = default;
            if (reason == Unhealable.OfAnotherGroup || reason == Unhealable.OfAnotherGroupElsewhere)
            {
                stranger = sim.Hire("stranger", "warrior");
                Send(sim, reason == Unhealable.OfAnotherGroup ? "arena" : "field", stranger);
            }

            var (healer, _, named) = HealerAndTwo(sim);
            var ordered = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.Tick();
            switch (reason)
            {
                case Unhealable.Dead:
                    sim.RequestDamage(named, 100000);
                    sim.Tick();
                    Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(named), Is.True, "precondition: it died");
                    break;

                case Unhealable.OutOfReach:
                    sim.Teleport(named, new float2(1.5f, 6.5f));
                    break;

                case Unhealable.AnEnemy:
                    named = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 1.5f));
                    sim.Tick();
                    break;

                default:
                    named = stranger;
                    break;
            }

            if (reason == Unhealable.OfAnotherGroup)
            {
                sim.Teleport(stranger, new float2(2.5f, 2.5f));
            }

            sim.Queue(new ManualAttackRequest { Character = healer, Target = ordered });
            Click(sim, healer, Slot, UnitAim(named));
            sim.Tick();

            AssertMendRefused(sim, healer, reason == Unhealable.OutOfReach ? "Out of range." : OnlyMembers);
            Assert.That((OrderOf(sim, healer).Kind, OrderOf(sim, healer).Target), Is.EqualTo((ManualOrderKind.Attack, ordered)), "the order stays");
        }

        /// <summary>With no ally named the game picks none, neither the most wounded nor the user.</summary>
        [Test]
        public void HandUse_NoAllyNamed_RefusedAndNothingSpent([Values(AimKind.None, AimKind.Unit, AimKind.Place)] AimKind kind)
        {
            using var sim = HandUseWorld(CostlyMend());
            var (healer, _, _) = HealerAndTwo(sim);

            Click(sim, healer, Slot, new SkillAim { Kind = kind });
            sim.Tick();

            AssertMendRefused(sim, healer, "Not ready yet.");
        }

        /// <summary>
        /// The use waits for a swing and the named ally dies or walks off meanwhile: refused, or the healer walks after it; nobody else
        /// is healed.
        /// </summary>
        [Test]
        public void WaitingUse_NamedAllyLostMeanwhile_WalksOnlyToTheLiving([Values] bool isDead)
        {
            var content = CostlyMend();
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = SwingTicks;
            using var sim = HandUseWorld(content);
            var (healer, _, named) = HealerAndTwo(sim);

            LoseWhileWaiting(sim, healer, UnitAim(named), isDead);

            if (isDead)
            {
                AssertMendRefused(sim, healer, OnlyMembers);
                return;
            }

            Assert.That(IsWaiting(sim, healer), Is.True, "precondition: it walks");
            WalkUntilUsed(sim, healer, "mend", sim.EntityManager.GetComponentData<Mana>(healer).Current);
            Assert.That(SwingOf(sim, healer).Target, Is.EqualTo(named));
        }

        /// <summary>Refused with the reason and not remembered: nothing is used after the stun either.</summary>
        [Test]
        public void Stunned_SkillByHand_SaysStunned()
        {
            using var sim = HandUseWorld(StunningContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, "drink_rage");
            sim.LandEffect(hero, StunContent.Stunned);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "Stunned.");
            sim.Tick(StunContent.StunnedTicks + 5);
            AssertNotUsed(sim, hero, "drink_rage");
        }

        [Test]
        public void Stunned_PotionByHand_NotUsed_SaysStunned()
        {
            using var sim = HandUseWorld(StunningContent());
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.Give(hero, "rage_potion", 1);
            sim.LandEffect(hero, StunContent.Stunned);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "Stunned.");
            sim.Tick(StunContent.StunnedTicks + 5);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(1));
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.False);
        }

        /// <summary>The end of the stun wouldn't help.</summary>
        [Test]
        public void Stunned_NoPotionLeft_SaysNoneLeft()
        {
            using var sim = HandUseWorld(StunningContent());
            var hero = Hero(sim);
            PutItem(sim, hero, Slot, "rage_potion");
            sim.LandEffect(hero, StunContent.Stunned);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "None left.");
        }

        [Test]
        public void StunnedOnCooldown_SaysStunned()
        {
            using var sim = HandUseWorld(StunningContent());
            var hero = Hero(sim);
            PutCoolingSkill(sim, hero, Slot, "drink_rage", 100);
            sim.LandEffect(hero, StunContent.Stunned);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertRefused(sim, hero, "Stunned.");
        }

        /// <summary>A use that waits for a swing's end, or walks to its target, when the stun lands.</summary>
        [Test]
        public void WaitingUse_StunLands_Dropped([Values] bool isWalking)
        {
            using var sim = HandUseWorld(new StunContent().Add(isWalking ? ShotContent() : SlowContent()));
            var hero = Hero(sim);
            string skill = isWalking ? ShootContent.Shoot : "drink_rage";
            PutSkill(sim, hero, Slot, skill);
            var aim = default(SkillAim);
            if (isWalking)
            {
                aim = UnitAim(sim.SpawnEnemy("rat", "arena", _behindTree));
                sim.Tick();
            }
            else
            {
                StartSwing(sim, hero);
            }

            Click(sim, hero, Slot, aim);
            sim.Tick();
            sim.LandEffect(hero, StunContent.Stunned);
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: the use waits");

            sim.Tick();

            AssertRefused(sim, hero, "Stunned.");
            sim.Tick(StunContent.StunnedTicks + 5);
            AssertNotUsed(sim, hero, skill);
            Assert.That(math.distance(sim.LocalPosition(hero), _behindTree), Is.GreaterThan(3f), "nor does it walk on");
        }

        /// <summary>Unlike a stun, a push that lands on the walk to the target only holds the use up.</summary>
        [Test]
        public void WalkingUse_PushLands_GoesOnAfter()
        {
            using var sim = HandUseWorld(ShotContent());
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ShootContent.Shoot);
            var rat = sim.SpawnEnemy("rat", "arena", _behindTree);
            sim.Tick();
            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).IsWalkingToUse, Is.True, "precondition: it walks to its target");

            // Away from the target, the tree still between the two.
            sim.Queue(new PushRequest { Target = hero, Direction = new float2(-1f, 0f), Distance = 1f });
            sim.Tick();
            float x = sim.LocalPosition(hero).x;
            Assert.That(sim.EntityManager.IsComponentEnabled<Push>(hero), Is.True, "precondition: pushed");
            for (int tick = 0; tick < 10 && sim.EntityManager.IsComponentEnabled<Push>(hero); tick++)
            {
                sim.Tick();
                Assert.That(IsWaiting(sim, hero), Is.True, $"the use stays, tick {tick}");
                Assert.That(Rejections(sim), Is.Empty, $"tick {tick}");
            }

            Assert.That(sim.LocalPosition(hero).x, Is.LessThan(x - 0.5f), "precondition: thrown back");
            AssertNotUsed(sim, hero, ShootContent.Shoot);
            WalkUntilUsed(sim, hero, ShootContent.Shoot, sim.EntityManager.GetComponentData<Mana>(hero).Current);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rat));
        }

        [Test]
        public void MoveOrderWhileStunned_WalksAfter()
        {
            using var sim = HandUseWorld(StunningContent());
            var hero = Hero(sim);
            var place = sim.LocalPosition(hero);
            sim.LandEffect(hero, StunContent.Stunned);

            sim.OrderManualMove(hero, _inTheOpen);

            Assert.That(Rejections(sim), Is.Empty);
            sim.Tick(StunContent.StunnedTicks - 1);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f), "stunned to the end");
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move));
            sim.Tick(10);
            Assert.That(sim.LocalPosition(hero).y, Is.GreaterThan(place.y + 0.5f), "on its way");
        }

        /// <summary>The order waits for the cast, which something else breaks off: it is carried out all the same.</summary>
        [Test]
        public void MoveOrderDuringCast_CastBroken_WalksAfter([Values] bool isPush)
        {
            using var sim = HandUseWorld(new StunContent().Add(SlowContent()));
            var hero = Hero(sim);
            StartSwing(sim, hero);
            sim.OrderManualMove(hero, _inTheOpen);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it casts on");

            if (isPush)
            {
                sim.Queue(new PushRequest { Target = hero, Direction = new float2(1f, 0f), Distance = 1f });
                sim.Tick();
            }
            else
            {
                sim.LandEffect(hero, StunContent.Stunned);
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "precondition: broken off");
            sim.Tick(StunContent.StunnedTicks + 80);
            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.False, "precondition: it never landed");
            Assert.That(math.distance(sim.LocalPosition(hero), _inTheOpen), Is.LessThan(0.15f));
        }

        /// <summary>
        /// A move order that waited for a cast goes with the switch to autobattle, and so does its walk, also when the character
        /// uses a looped skill at once instead of deciding where to go.
        /// </summary>
        [Test]
        public void MoveOrderDuringCast_SwitchedToAutobattle_NoStepThere()
        {
            using var sim = HandUseWorld(SlowContent());
            var hero = Hero(sim);
            uint landed = StartSwing(sim, hero);
            sim.PutOnBar(hero, OtherSlot, "drink_rage", isLooped: true);
            sim.OrderManualMove(hero, _inTheOpen);
            var place = sim.LocalPosition(hero);
            TickUntil(sim, landed - 1);

            sim.SetControlMode(hero, ControlMode.Auto);

            AssertUsedNow(sim, hero, "drink_rage");
            sim.Tick(5);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.001f));
        }

        /// <summary>The farther of two: left to itself the hero would strike the nearest.</summary>
        [Test]
        public void AttackOrderWhileStunned_AttacksAfter()
        {
            using var sim = HandUseWorld(StunningContent());
            var hero = Hero(sim);
            var (_, farther) = TwoRatsInRange(sim);
            sim.LandEffect(hero, StunContent.Stunned);

            sim.OrderManualAttack(hero, farther);

            Assert.That(Rejections(sim), Is.Empty);
            uint started = SwingOf(sim, hero).StartTick;
            sim.Tick(StunContent.StunnedTicks - 1);
            Assert.That(SwingOf(sim, hero).StartTick, Is.EqualTo(started), "nothing while stunned");
            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).Target), Is.EqualTo((ManualOrderKind.Attack, farther)));
            Assert.That(sim.SkillsSwung(hero, 5), Is.Not.Empty, "free again");
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(farther));
        }

        [Test]
        public void LastOrderWins([Values] bool isMoveLast)
        {
            using var sim = HandUseWorld(StunningContent());
            var hero = Hero(sim);
            var place = sim.LocalPosition(hero);
            // Its way goes to the right, the move's up.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 1.5f));
            sim.LandEffect(hero, StunContent.Stunned);

            if (isMoveLast)
            {
                sim.OrderManualAttack(hero, rat);
                sim.OrderManualMove(hero, _inTheOpen);
            }
            else
            {
                sim.OrderManualMove(hero, _inTheOpen);
                sim.OrderManualAttack(hero, rat);
            }

            sim.Tick(StunContent.StunnedTicks + 10);

            var way = sim.LocalPosition(hero) - place;
            Assert.That(isMoveLast ? way.y : way.x, Is.GreaterThan(0.5f), "the last one's way");
            Assert.That(math.abs(isMoveLast ? way.x : way.y), Is.LessThan(0.2f), "not the other's");
        }

        /// <summary>
        /// The use of <see cref="Slot"/> on this ally waits for a swing, and the ally dies or walks off meanwhile; until the swing is over.
        /// </summary>
        private void LoseWhileWaiting(SimTestWorld sim, Entity healer, SkillAim aim, bool isDead)
        {
            uint landed = StartSwing(sim, healer);
            Click(sim, healer, Slot, aim);
            sim.Tick();
            Assert.That(OrderOf(sim, healer).UseAim.Unit, Is.EqualTo(aim.Unit), "precondition: it waits");
            if (isDead)
            {
                sim.RequestDamage(aim.Unit, 100000);
            }
            else
            {
                sim.Teleport(aim.Unit, new float2(1.5f, 6.5f));
            }

            TickUntil(sim, landed);
        }

        /// <summary>
        /// A buff on one ally: a member of the group that holds a stronger one of its kind is refused with the words of that, out of
        /// reach at once too, without a step.
        /// </summary>
        [Test]
        public void HandUse_BuffOnNamedAlly_StrongerActive_SaysSo([Values] bool isInReach)
        {
            using var sim = HandUseWorld(WardContent());
            var (healer, _, named) = HealerAndTwo(sim);
            PutSkill(sim, healer, Slot, Ward);
            sim.EntityManager.GetBuffer<ActiveEffect>(named).Add(new ActiveEffect { EffectId = new ContentId(ExclusiveContent.GuardEffect), Source = named, Level = 5, PowerPercent = 200, RemainingTicks = 100 });
            if (!isInReach)
            {
                sim.Teleport(named, new float2(8.5f, 1.5f));
            }

            Click(sim, healer, Slot, UnitAim(named));
            sim.Tick();

            AssertRefused(sim, healer, TooWeak);
            AssertNotUsed(sim, healer, Ward);
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(healer), Is.False);
        }

        /// <summary>
        /// A Renewal by hand over one that heals more a hit, though of a lower level, is refused like any weaker buff, out of reach
        /// at once too; nothing is spent.
        /// </summary>
        [Test]
        public void HandUse_HealOverTime_StrongerOfLowerLevelActive_SaysSo([Values] bool isInReach)
        {
            using var sim = HandUseWorld(new RenewalContent().Add(new TestContent().Create()));
            var (healer, _, named) = HealerAndTwo(sim);
            sim.Equip(healer, RenewalContent.LightStaff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            sim.SetKnownLevel(healer, RenewalContent.Renewal, 3);
            PutSkill(sim, healer, Slot, RenewalContent.Renewal);
            new ExclusiveBuffStage(sim).AddEffect(named, RenewalContent.RenewalEffect, level: 1, remainingTicks: 100, hitDamage: 14);
            if (!isInReach)
            {
                sim.Teleport(named, new float2(8.5f, 1.5f));
            }

            sim.Tick();
            int mana = sim.EntityManager.GetComponentData<Mana>(healer).Current;
            Click(sim, healer, Slot, UnitAim(named));
            sim.Tick();

            AssertRefused(sim, healer, TooWeak);
            AssertNotUsed(sim, healer, RenewalContent.Renewal);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(healer).Current, Is.EqualTo(mana));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(healer), Is.False);
        }

        /// <summary>
        /// A named ally that knows the skill, at whatever level, and the user itself are refused with the words of that, out of reach at
        /// once too, without a step; nothing is spent (Review Focus 2).
        /// </summary>
        [Test]
        public void HandUse_ManaForOneWhoKnowsTheSkill_SaysSo([Values] bool isOneself, [Values] bool isInReach)
        {
            using var sim = HandUseWorld(new ManaTransferContent().Add(Content()));
            var (giver, _, named) = HealerAndTwo(sim);
            sim.SetKnownLevel(giver, ManaTransferContent.Transfer, 1);
            sim.SetKnownLevel(named, ManaTransferContent.Transfer, 3);
            PutSkill(sim, giver, Slot, ManaTransferContent.Transfer);
            if (!isInReach)
            {
                sim.Teleport(named, new float2(8.5f, 1.5f));
            }

            sim.Tick();
            int mana = sim.EntityManager.GetComponentData<Mana>(giver).Current;
            Click(sim, giver, Slot, UnitAim(isOneself ? giver : named));
            sim.Tick();

            AssertRefused(sim, giver, "Not on one who knows this skill.");
            AssertNotUsed(sim, giver, ManaTransferContent.Transfer);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(giver).Current, Is.EqualTo(mana));
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(giver)).IsReady(new ContentId(ManaTransferContent.Transfer), sim.CurrentTick), Is.True, "no cooldown");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(giver), Is.False);
        }

        /// <summary>The thresholds are autobattle's: by hand one below its own gives to one with all its mana.</summary>
        [Test]
        public void HandUse_ManaTransfer_AsksForNoThreshold()
        {
            using var sim = HandUseWorld(new ManaTransferContent().Add(Content()));
            var (giver, _, named) = HealerAndTwo(sim);
            sim.SetKnownLevel(giver, ManaTransferContent.Transfer, 1);
            PutSkill(sim, giver, Slot, ManaTransferContent.Transfer);
            sim.SetMana(giver, ManaTransferContent.ManaCost);

            Click(sim, giver, Slot, UnitAim(named));
            sim.Tick();

            AssertUsedNow(sim, giver, ManaTransferContent.Transfer);
        }

        /// <summary>By hand a group heal asks for no wounded: a healthy hero alone uses it.</summary>
        [Test]
        public void HandUse_GroupHeal_AsksForNobodyInNeed()
        {
            using var sim = HandUseWorld(new ManaTransferContent().Add(Content()));
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, ManaTransferContent.GroupHeal);

            Click(sim, hero, Slot);
            sim.Tick();

            AssertUsedNow(sim, hero, ManaTransferContent.GroupHeal);
        }

        /// <summary>One of another group is no ally for a buff either; it would take this one.</summary>
        [Test]
        public void HandUse_BuffOnStranger_OnlyMembers()
        {
            using var sim = HandUseWorld(WardContent());
            var stranger = sim.Hire("stranger", "warrior");
            Send(sim, "arena", stranger);
            var (healer, _, _) = HealerAndTwo(sim);
            sim.Teleport(stranger, new float2(2.5f, 2.5f));
            PutSkill(sim, healer, Slot, Ward);

            Click(sim, healer, Slot, UnitAim(stranger));
            sim.Tick();

            AssertRefused(sim, healer, OnlyMembers);
            AssertNotUsed(sim, healer, Ward);
        }

        /// <summary><see cref="ExclusiveContent"/> with a buff on one ally within 3, and nothing more.</summary>
        private ContentDefinitions WardContent()
        {
            var content = new ExclusiveContent().Create();
            content.Skills.Add(new SkillDefinition { Key = Ward, Target = SkillTarget.Ally, Range = 3f, CooldownTicks = 30, Effect = ExclusiveContent.GuardEffect });
            return content;
        }

        /// <summary>Two named allies are told apart by their PersistentId, and a use that names nobody is refused beside one that names one.</summary>
        [Test]
        public void HandUse_NamedAllies_SameTick_OrderedByAim([Values] bool isOtherNamed, [Values] bool isReversed)
        {
            using var sim = HandUseWorld(CostlyMend());
            var (healer, mostWounded, named) = HealerAndTwo(sim);
            var aims = new[] { UnitAim(named), isOtherNamed ? UnitAim(mostWounded) : default };

            Click(sim, healer, Slot, aims[isReversed ? 1 : 0]);
            Click(sim, healer, Slot, aims[isReversed ? 0 : 1]);
            sim.Tick();

            AssertUsedNow(sim, healer, "mend");
            Assert.That(SwingOf(sim, healer).Target, Is.EqualTo(named));
            Assert.That(Rejections(sim), Is.EqualTo(new[] { isOtherNamed ? "Already using a slot." : "Not ready yet." }));
        }

        /// <summary>Why the skill can't heal the unit the player named.</summary>
        public enum Unhealable
        {
            Dead,
            OutOfReach,
            OfAnotherGroup,
            OfAnotherGroupElsewhere,
            AnEnemy,
        }

        /// <summary>
        /// A hero at the arena's entry with mend in <see cref="Slot"/> and two members of its group in the skill's range: the most
        /// wounded of the three, and the one to name, which has the lower id.
        /// </summary>
        private (Entity Healer, Entity MostWounded, Entity Named) HealerAndTwo(SimTestWorld sim)
        {
            var named = sim.Hire("named", "warrior");
            var mostWounded = sim.Hire("most wounded", "warrior");
            var healer = sim.Hire("healer", "warrior");
            Send(sim, "arena", healer, mostWounded, named);
            sim.Teleport(healer, new float2(1.5f, 1.5f));
            sim.Teleport(mostWounded, new float2(1.5f, 2.5f));
            sim.Teleport(named, new float2(2.5f, 1.5f));
            SetHealth(sim, mostWounded, 20, 100);
            SetHealth(sim, named, 50, 100);
            PutSkill(sim, healer, Slot, "mend");
            return (healer, mostWounded, named);
        }

        /// <summary>Refused for this reason: nobody is healed, and the mana and the cooldown are kept.</summary>
        private void AssertMendRefused(SimTestWorld sim, Entity healer, string reason)
        {
            AssertRefused(sim, healer, reason);
            AssertNotUsed(sim, healer, "mend");
            Assert.That(sim.EntityManager.GetComponentData<Mana>(healer).Current, Is.EqualTo(sim.EntityManager.GetComponentData<FinalStats>(healer).Value.MaxMana), "no mana");
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(healer)).IsReady(new ContentId("mend"), sim.CurrentTick), Is.True, "no cooldown");
        }

        private SkillAim UnitAim(Entity unit)
        {
            return new SkillAim { Kind = AimKind.Unit, Unit = unit };
        }

        /// <summary>The test content and "mend", a skill that heals an ally within 3.</summary>
        private ContentDefinitions Content()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "mend", Target = SkillTarget.Ally, Range = 3f, CooldownTicks = 30, HealPercent = 10 });
            return content;
        }

        /// <summary>The content and "lunge", a blow at an enemy from 2 to <see cref="LungeRange"/> away.</summary>
        private ContentDefinitions LungeContent()
        {
            var content = Content();
            content.Skills.Add(new SkillDefinition { Key = Lunge, Target = SkillTarget.Enemy, MinRange = 2f, Range = LungeRange, CooldownTicks = 30, DamagePercent = 100 });
            return content;
        }

        /// <summary>
        /// The content with the charge and <see cref="ShootContent.Shoot"/>, and a tree on the line from the entry to
        /// <see cref="_behindTree"/>.
        /// </summary>
        private ContentDefinitions BlockedContent()
        {
            return new ChargeContent().Add(new StunContent().Add(ShotContent()));
        }

        /// <summary>The content and the area skills, of which <see cref="AreaContent.Spin"/> strikes all around its user.</summary>
        private ContentDefinitions AroundContent()
        {
            return new AreaContent().Add(Content());
        }

        private ContentDefinitions RaisingContent()
        {
            return new ReviveContent().Add(Content());
        }

        private ContentDefinitions StunningContent()
        {
            return new StunContent().Add(Content());
        }

        /// <summary>The content with a battle cry that swings for SwingTicks.</summary>
        private ContentDefinitions SlowContent()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = SwingTicks;
            return content;
        }

        /// <summary>The content with a whirlwind that costs 8 mana.</summary>
        private ContentDefinitions CostlyWhirlwind(ContentDefinitions content)
        {
            content.Skills.Find(skill => skill.Key == "whirlwind").ManaCost = 8;
            return content;
        }

        /// <summary>The content with a mend that costs 8 mana.</summary>
        private ContentDefinitions CostlyMend()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == "mend").ManaCost = 8;
            return content;
        }

        /// <summary>A test world in which enemies don't decide.</summary>
        private SimTestWorld HandUseWorld(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content, enemyDecisions: false);
        }

        private Entity Hero(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            Send(sim, "arena", hero);
            return hero;
        }

        /// <summary>A hero whose group lives on when it dies.</summary>
        private Entity HeroWithFriend(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            Send(sim, "arena", hero, sim.Hire("friend", "warrior"));
            return hero;
        }

        /// <summary>
        /// A hero at the arena's entry with the resurrection in <see cref="Slot"/>, and two dead members of its group whose bodies
        /// lie at these places; the first has the lower id and the earlier place in the group. Two friends beside the hero know the
        /// skill too and do nothing by themselves.
        /// </summary>
        private (Entity Raiser, Entity First, Entity Second) RaiserAndTwoDead(SimTestWorld sim, float2 firstPlace, float2 secondPlace)
        {
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");
            var raiser = sim.Hire("raiser", "warrior");
            var friends = new[] { sim.Hire("friend", "warrior"), sim.Hire("other friend", "warrior") };
            // The test config allows 4; a test may have sent one more.
            sim.ActiveCharacterLimit = 6;
            Send(sim, "arena", first, second, raiser, friends[0], friends[1]);
            Assert.That(GroupOf(sim, raiser), Is.Not.EqualTo(Entity.Null), "precondition: the five are a group");
            foreach (var hero in new[] { raiser, friends[0], friends[1] })
            {
                sim.SetKnownLevel(hero, ReviveContent.Resurrection, 1);
                sim.Equip(hero, ReviveContent.Staff, 0);
                PutSkill(sim, hero, Slot, ReviveContent.Resurrection);
            }

            sim.Teleport(first, firstPlace);
            sim.Teleport(second, secondPlace);
            sim.RequestDamage(first, 100000);
            sim.RequestDamage(second, 100000);
            sim.Tick();
            sim.Teleport(raiser, new float2(1.5f, 1.5f));
            sim.Teleport(friends[0], new float2(1.5f, 2.5f));
            sim.Teleport(friends[1], new float2(1.5f, 3.5f));
            Assert.That(new[] { first, second }.All(hero => sim.EntityManager.IsComponentEnabled<Fallen>(hero)), Is.True, "precondition: both dead");
            return (raiser, first, second);
        }

        /// <summary>The resurrection, or one scroll of it, in <see cref="Slot"/>; returns the raiser's mana.</summary>
        private int PutRaising(SimTestWorld sim, Entity raiser, bool isScroll)
        {
            if (isScroll)
            {
                PutItem(sim, raiser, Slot, ReviveContent.Scroll);
                sim.Give(raiser, ReviveContent.Scroll, 1);
            }

            return sim.EntityManager.GetComponentData<Mana>(raiser).Current;
        }

        /// <summary>Nobody is raised, and the mana, the cooldown and the scroll are kept.</summary>
        private void AssertNamedRefused(SimTestWorld sim, Entity raiser, bool isScroll, int mana, string reason)
        {
            string skill = isScroll ? ReviveContent.ReadScroll : ReviveContent.Resurrection;
            AssertRefused(sim, raiser, reason);
            AssertNotUsed(sim, raiser, skill);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(raiser).Current, Is.GreaterThanOrEqualTo(mana));
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(raiser)).IsReady(new ContentId(skill), sim.CurrentTick), Is.True, "no cooldown");
            Assert.That(sim.CountOf(raiser, ReviveContent.Scroll), Is.EqualTo(isScroll ? 1 : 0));
        }

        /// <summary>One of <see cref="RaiserAndTwoDead"/>'s friends starts to raise the dead member.</summary>
        private void StartRaising(SimTestWorld sim, string friend, Entity dead)
        {
            var hero = sim.FindCharacter(friend);
            Click(sim, hero, Slot, new SkillAim { Kind = AimKind.Unit, Unit = dead });
            sim.Tick();
            AssertUsedNow(sim, hero, ReviveContent.Resurrection);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(dead), "precondition: it raises that one");
        }

        /// <summary>
        /// Sends the characters to the location as one watched group, all under manual control from their first tick there
        /// and with empty skill bars.
        /// </summary>
        private void Send(SimTestWorld sim, string locationKey, params Entity[] characters)
        {
            var group = sim.CreateGroup(characters);
            foreach (var character in characters)
            {
                sim.SetAutoAttack(character, false);
                sim.SetControlMode(character, ControlMode.Manual);
                var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bar[slot] = default;
                }
            }

            sim.Observe(group);
            sim.SendGroup(group, locationKey);
        }

        private void PutSkill(SimTestWorld sim, Entity character, int slot, string skillKey)
        {
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
            bar[slot] = new SkillBarSlot { SkillId = new ContentId(skillKey) };
        }

        private void PutItem(SimTestWorld sim, Entity character, int slot, string itemKey)
        {
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
            bar[slot] = new SkillBarSlot { ItemId = new ContentId(itemKey) };
        }

        /// <summary>Puts the skill on the bar, ready again <paramref name="ticks"/> ticks from now; returns the tick it is ready in.</summary>
        private uint PutCoolingSkill(SimTestWorld sim, Entity character, int slot, string skillKey, int ticks)
        {
            PutSkill(sim, character, slot, skillKey);
            return SetCooling(sim, character, skillKey, ticks);
        }

        /// <summary>
        /// The content with <see cref="ShootContent.Shoot"/>, a skill that flies 7 tiles, and a tree on the line from the entry to
        /// <see cref="_behindTree"/>.
        /// </summary>
        private ContentDefinitions ShotContent()
        {
            var content = new ShootContent().Add(Content());
            content.Locations.Find(location => location.Key == "arena").BlockedCells.Add(new int2(3, 1));
            return content;
        }

        private uint SetCooling(SimTestWorld sim, Entity character, string skillKey, int ticks)
        {
            uint ready = sim.CurrentTick + (uint)ticks;
            new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(character)).SetReadyTick(new ContentId(skillKey), ready);
            return ready;
        }

        /// <summary>Queues the use of the slot as the player sees it now.</summary>
        private void Click(SimTestWorld sim, Entity character, int slot, SkillAim aim = default)
        {
            var seen = sim.EntityManager.GetBuffer<SkillBarSlot>(character)[slot];
            sim.Queue(new UseSkillBarSlotRequest { Character = character, Slot = slot, SkillId = seen.SkillId, ItemId = seen.ItemId, Aim = aim });
        }

        /// <summary>
        /// Starts a swing that takes SwingTicks (a hand-used battle cry of <see cref="SlowContent"/>); returns the first
        /// tick the character can act in after it.
        /// </summary>
        private uint StartSwing(SimTestWorld sim, Entity character)
        {
            PutSkill(sim, character, SwingSlot, "battle_cry");
            Click(sim, character, SwingSlot);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(character), Is.True, "precondition: it swings");
            return SwingOf(sim, character).ImpactTick + 1;
        }

        /// <summary>
        /// Ticks until the character uses the skill: it walks in every tick before, with nothing said and the mana, the cooldown and
        /// the scrolls of a resurrection kept.
        /// </summary>
        private void WalkUntilUsed(SimTestWorld sim, Entity character, string skillKey, int mana, int scrolls = 0, Action? eachTick = null)
        {
            var skill = new ContentId(skillKey);
            int walked = 0;
            for (; walked < 100; walked++)
            {
                sim.Tick();
                eachTick?.Invoke();
                if (SwingOf(sim, character).SkillId == skill)
                {
                    break;
                }

                Assert.That(Rejections(sim), Is.Empty, $"tick {walked}");
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(character), Is.True, $"it walks, tick {walked}");
                Assert.That((sim.EntityManager.GetComponentData<Mana>(character).Current, sim.CountOf(character, ReviveContent.Scroll)), Is.EqualTo((mana, scrolls)));
                Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(character)).IsReady(skill, sim.CurrentTick), Is.True, "no cooldown yet");
            }

            Assert.That(walked, Is.GreaterThan(0), "it had to walk");
            AssertUsedNow(sim, character, skillKey);
            Assert.That(IsWaiting(sim, character), Is.False, "used once");
        }

        private void TickUntil(SimTestWorld sim, uint tick)
        {
            while (sim.CurrentTick < tick)
            {
                sim.Tick();
            }
        }

        /// <summary>
        /// Two rats within whirlwind's reach of the hero, one tick old (the sensor reads the last physics step); the
        /// farther one has the lower id.
        /// </summary>
        private (Entity Nearest, Entity Farther) TwoRatsInRange(SimTestWorld sim)
        {
            var farther = sim.SpawnEnemy("rat", "arena", new float2(2.45f, 1.5f));
            var nearest = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 2.3f));
            sim.Tick();
            return (nearest, farther);
        }

        private void SetHealth(SimTestWorld sim, Entity character, int current, int max)
        {
            var stats = sim.EntityManager.GetComponentData<FinalStats>(character);
            stats.Value.MaxHp = PointReads.Hundredths(max);
            sim.EntityManager.SetComponentData(character, stats);
            sim.EntityManager.SetHealth(character, current);
        }

        private int HealthOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.HealthOf(character);
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(character);
        }

        /// <summary>Its swing is a basic attack from here on.</summary>
        private void MakeBasicAttack(SimTestWorld sim, Entity character)
        {
            var swing = SwingOf(sim, character);
            swing.SkillId = new ContentId("slash");
            sim.EntityManager.SetComponentData(character, swing);
        }

        /// <summary>The waiting use went without a word.</summary>
        private void AssertDropped(SimTestWorld sim, Entity character)
        {
            Assert.That(Rejections(sim), Is.Empty);
            Assert.That(IsWaiting(sim, character), Is.False, "nothing waits");
        }

        private bool IsWaiting(SimTestWorld sim, Entity character)
        {
            return OrderOf(sim, character).HasUse;
        }

        /// <summary>The character's last swing; it keeps its values once it has landed.</summary>
        private Swing SwingOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<Swing>(character);
        }

        private void AssertUsedNow(SimTestWorld sim, Entity character, string skillKey)
        {
            var swing = SwingOf(sim, character);
            Assert.That((swing.SkillId, swing.StartTick), Is.EqualTo((new ContentId(skillKey), sim.CurrentTick)), $"{skillKey} used in this tick; refusals: {string.Join(" ", Rejections(sim))}");
        }

        /// <summary>The character's latest skill is not this one.</summary>
        private void AssertNotUsed(SimTestWorld sim, Entity character, string skillKey)
        {
            Assert.That(SwingOf(sim, character).SkillId, Is.Not.EqualTo(new ContentId(skillKey)), $"{skillKey} used");
        }

        /// <summary>Neither its run nor its blow has started, and nothing is spent.</summary>
        private void AssertNotCharged(SimTestWorld sim, Entity character, string skillKey)
        {
            AssertNotUsed(sim, character, skillKey);
            Assert.That(sim.EntityManager.IsComponentEnabled<Charge>(character), Is.False);
            Assert.That(new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(character)).IsReady(new ContentId(skillKey), sim.CurrentTick), Is.True, "no cooldown");
        }

        /// <summary>
        /// The hero uses the skill, given a minimum of 2, on a rat right across cell (3, 1), their edges 1.4 apart: refused at once
        /// with these words, nothing spent, and it stands.
        /// </summary>
        private void AssertRefusedBesideCell(ContentDefinitions content, string skill, string words)
        {
            content.Skills.Find(definition => definition.Key == skill).MinRange = 2f;
            using var sim = HandUseWorld(content);
            var hero = Hero(sim);
            PutSkill(sim, hero, Slot, skill);
            sim.Teleport(hero, new float2(2.5f, 1.5f));
            var rat = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 1.5f));
            sim.Tick();
            var place = sim.LocalPosition(hero);
            int mana = sim.EntityManager.GetComponentData<Mana>(hero).Current;

            Click(sim, hero, Slot, UnitAim(rat));
            sim.Tick();

            AssertRefused(sim, hero, words);
            sim.Tick(10);
            AssertNotCharged(sim, hero, skill);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.GreaterThanOrEqualTo(mana), "no mana spent");
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f), "it stands");
        }

        private void AssertRefused(SimTestWorld sim, Entity character, string reason)
        {
            Assert.That(Rejections(sim), Is.EqualTo(new[] { reason }));
            Assert.That(IsWaiting(sim, character), Is.False);
        }

        /// <summary>The reasons of the newest tick's refusals.</summary>
        private string[] Rejections(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == id);
        }
    }
}
