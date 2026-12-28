using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A character on autobattle that goes round something after its target remembers it until it gets there (ChaseMemory), as enemies
    /// do (<see cref="ChaseMemoryTests"/>). Here the rat stands still at its home, and the hero across the wall looks 5 tiles far: it
    /// sees the rat from where it stands, and on its way round it is up to 10 tiles off.
    /// </summary>
    public sealed class ChaseAutobattleTests : ChaseFixture
    {
        private const float SearchDistance = 5f;
        /// <summary>The warrior's slash.</summary>
        private const float SlashRange = 0.5f;
        /// <summary>Of the rat: nobody kills it but a test.</summary>
        private const int SturdyHp = 1_000_000;
        private const string BattleCry = "battle_cry";
        /// <summary>Farther than the hero looks, and enough to reach over the stream on a part of the way.</summary>
        private const float ShotRange = 8f;
        /// <summary>Behind the leader, with the same way ahead.</summary>
        private static readonly float2 BehindAcross = new float2(4.5f, 10.5f);
        /// <summary>Beside the wall and below the rat, 4.95 tiles from it, edge to edge. From here the way round leads down, away from it.</summary>
        private static readonly float2 EdgeStart = Home - new float2(0.72f, math.sqrt(1f - 0.72f * 0.72f)) * 5.55f;

        [Test]
        public void Defend_RoundAWall_Arrives()
        {
            AssertArrivesRoundAWall(GroupTargetMode.Defend);
        }

        [Test]
        public void Focus_RoundAWall_Arrives()
        {
            AssertArrivesRoundAWall(GroupTargetMode.Focus);
        }

        [Test]
        public void Spread_RoundAWall_Arrives()
        {
            AssertArrivesRoundAWall(GroupTargetMode.Spread);
        }

        /// <summary>
        /// The rat stands within the last step of the hero's search distance, and the way round starts away from it: after that one step
        /// the hero no longer sees it, and goes on.
        /// </summary>
        [Test]
        public void LastStepOfSight_WayRoundStartsAway_Arrives()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (hero, rat) = PutAtTheEdgeOfSight(sim);
            sim.Tick();
            Assert.That(IsAfter(sim, hero, rat), Is.True, "precondition: it sets out");
            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(SearchDistance), "precondition: it no longer sees the rat");

            TickUntilHit(sim, rat);
        }

        [Test]
        public void LastStepOfSight_TargetDiesInThatTick_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (hero, rat) = PutAtTheEdgeOfSight(sim);
            sim.RequestDamage(rat, SturdyHp);
            sim.Tick();
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(rat), "precondition: it set out");

            sim.Tick();

            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
        }

        /// <summary>What ends a chase ends one that has only begun: here the player takes over in between.</summary>
        [Test]
        public void LastStepOfSight_ManualControlInBetween_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (hero, rat) = PutAtTheEdgeOfSight(sim);
            sim.Observe(GroupOf(sim, hero));
            sim.Teleport(hero, EdgeStart);
            sim.EntityManager.SetComponentData(hero, default(ChasedTarget));
            sim.EntityManager.SetComponentData(hero, default(PathState));
            sim.Tick();
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(rat), "precondition: it set out");

            // Under the player's control it attacks nobody by itself; not by request, which ends a chase too.
            sim.EntityManager.SetComponentData(hero, new AutoAttack { IsOn = false });
            sim.SetControlMode(hero, ControlMode.Manual);
            AssertForgotten(sim, hero, rat);
            sim.EntityManager.SetComponentData(hero, new AutoAttack { IsOn = true });
            sim.SetControlMode(hero, ControlMode.Auto);

            AssertForgotten(sim, hero, rat);
        }

        /// <summary>The rat gets far away once only the memory holds it: the hero walks what it had left, and a step, then it stands.</summary>
        [Test]
        public void TargetGetsAway_GivenUp()
        {
            using var sim = NewSimWithStandingRats(WithWall(BigField));
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            float walkLeft = ChaseOf(sim, hero).WalkLeft;
            Assert.That(walkLeft, Is.GreaterThan(SearchDistance), "precondition: a long way");
            sim.Teleport(rat, new float2(38.5f, 38.5f));

            float walked = 0f;
            for (int tick = 0; tick < LongEnough; tick++)
            {
                var before = sim.LocalPosition(hero);
                sim.Tick();
                if (!IsAfter(sim, hero, rat))
                {
                    break;
                }

                walked += math.distance(before, sim.LocalPosition(hero));
            }

            AssertForgotten(sim, hero, rat);
            Assert.That(walked, Is.InRange(walkLeft * 0.8f, walkLeft + Step));
        }

        /// <summary>Once its blow reached the rat the chase is over: the rat is left alone when it gets away.</summary>
        [Test]
        public void Arrived_Forgets()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilHit(sim, rat);

            sim.Teleport(rat, new float2(1.5f, 18.5f));
            sim.Tick();

            AssertForgotten(sim, hero, rat);
        }

        /// <summary>
        /// The leader sees 3 tiles and stands behind the member. The rat is within the member's leash to it, 5 + 4, until the leader is
        /// somewhere else.
        /// </summary>
        [Test]
        public void Member_RememberedBeyondTheLeash_TurnsBack()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (leader, member) = Pair(sim, GroupTargetMode.Defend, leaderDistance: 3f, memberDistance: SearchDistance);
            sim.Teleport(leader, new float2(3.5f, 10.5f));
            sim.Teleport(member, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, member, rat);

            sim.Teleport(leader, new float2(1.5f, 18.5f));
            Assert.That(EdgeDistance(sim, leader, rat), Is.GreaterThan(SearchDistance + sim.GetSingleton<DecisionRules>().RegroupDistance), "precondition: beyond the leash");
            sim.Tick();

            AssertForgotten(sim, member, rat);
            Assert.That(IsAfter(sim, member, leader), Is.True, "back to its leader");
        }

        /// <summary>The player takes over halfway round, with an order or without: given back, the hero doesn't take the old target up.</summary>
        [Test]
        public void ManualControlOnTheWay_WinsAndForgets([Values] bool withOrder)
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Observe(GroupOf(sim, hero));
            TickUntilOnlyRemembered(sim, hero, rat);

            sim.SetControlMode(hero, ControlMode.Manual);
            AssertForgotten(sim, hero, rat);
            if (withOrder)
            {
                var place = new float2(1.5f, 3.5f);
                sim.OrderManualMove(hero, place);
                Assert.That(math.distance(MoveTarget(sim, hero), sim.ToWorld(Field, place)), Is.LessThan(0.01f), "it goes where it is told");
            }

            sim.SetControlMode(hero, ControlMode.Auto);

            AssertForgotten(sim, hero, rat);
        }

        /// <summary>
        /// Under manual control and without an order (AutoAttack): the way round leads out of the auto-attack radius.
        /// </summary>
        [Test]
        public void AutoAttack_RoundAWall_Arrives()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            sim.SetControlMode(hero, ControlMode.Manual);
            var rat = sim.TickUntilEnemyIn(Field);

            TickUntilOnlyRemembered(sim, hero, rat, sim.GetSingleton<DecisionRules>().AutoAttackRadius);

            TickUntilHit(sim, rat);
        }

        /// <summary>
        /// The order ends the chase of the auto-attack: a skill that lets the hero walk up again doesn't bring it back.
        /// </summary>
        [Test]
        public void AutoAttack_MoveOrderOnTheWay_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (hero, rat) = AutoAttackerOnlyRemembering(sim);
            sim.PutOnBar(hero, 1, BattleCry);

            sim.OrderManualMove(hero, sim.LocalPosition(hero) - new float2(1f, 0f));
            sim.Tick(20);
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = new ContentId(BattleCry) });
            Assert.That(sim.SkillsSwung(hero, 20), Is.EqualTo(new[] { new ContentId(BattleCry) }), "precondition: used");

            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None), "precondition: it arrived");
            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(sim.GetSingleton<DecisionRules>().AutoAttackRadius), "precondition");
            AssertForgotten(sim, hero, rat);
        }

        /// <summary>A walk for a hand use isn't paid from the chase, so it ends it; a use from the spot doesn't.</summary>
        [Test]
        public void AutoAttack_HandUseOnTheWay_OnlyAWalkForgets([Values] bool isWalked)
        {
            const string bolt = "bolt";
            var content = WithWall();
            content.Skills.Add(new SkillDefinition { Key = bolt, Target = SkillTarget.Enemy, Range = 1f, CooldownTicks = 10, DamagePercent = 100 });
            content.Classes.Find(definition => definition.Key == "warrior").Skills.Add(bolt);
            using var sim = NewSimWithStandingRats(content);
            var (hero, rat) = AutoAttackerOnlyRemembering(sim);
            string skill = isWalked ? bolt : BattleCry;
            sim.PutOnBar(hero, 1, skill);
            // Killed by the blow, so nothing but the memory is left to go after.
            var beside = isWalked ? sim.SpawnEnemy("rat", Field, sim.LocalPosition(hero) - new float2(3f, 0f)) : Entity.Null;
            if (isWalked)
            {
                sim.EntityManager.SetHealth(beside, 1);
            }

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = new ContentId(skill), Aim = isWalked ? new SkillAim { Kind = AimKind.Unit, Unit = beside } : default });
            var swung = sim.SkillsSwung(hero, 20);

            Assert.That(swung, Is.EqualTo(new[] { new ContentId(skill) }), "precondition: used");
            Assert.That(sim.EntityManager.Exists(beside), Is.False, "precondition: dead");
            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(sim.GetSingleton<DecisionRules>().AutoAttackRadius), "precondition");
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(isWalked ? Entity.Null : rat));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.EqualTo(!isWalked));
        }

        /// <summary>
        /// The box ends the chase it began, also while the hero does something else; autobattle's own chase it leaves to its next decision.
        /// </summary>
        [Test]
        public void AutoAttackSwitchedOff_ForgetsItsOwnChase([Values] ControlMode mode)
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            sim.SetControlMode(hero, mode);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            sim.DisableSystem<CharacterDecisionSystem>();

            sim.SetAutoAttack(hero, false);

            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(mode == ControlMode.Manual ? Entity.Null : rat));
        }

        /// <summary>One that looks less far gives up what it no longer looks for; one that looks farther goes on.</summary>
        [Test]
        public void SearchDistanceMadeSmaller_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);

            sim.SetSearchRadius(hero, SearchDistance + 0.5f);
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(rat), "made larger");
            Assert.That(IsAfter(sim, hero, rat), Is.True, "made larger");
            sim.SetSearchRadius(hero, SearchDistance);

            AssertForgotten(sim, hero, rat);
        }

        /// <summary>The largest of a tick's requests is what is set, so a smaller one beside it changes nothing.</summary>
        [Test]
        public void SearchDistance_SmallerAndSameInOneTick_GoesOn()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);

            sim.Queue(new SetSearchRadiusRequest { Character = hero, Value = SearchDistance });
            sim.Queue(new SetSearchRadiusRequest { Character = hero, Value = SearchDistance - 1f });
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<SearchRadius>(hero).Value, Is.EqualTo(SearchDistance), "precondition");
            Assert.That(IsAfter(sim, hero, rat), Is.True);
        }

        /// <summary>The same for the mode: the last one in the requests' order is what is set.</summary>
        [Test]
        public void GroupMode_OtherAndSameInOneTick_GoesOn()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var group = GroupOf(sim, hero);
            sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);

            sim.Queue(new SetGroupTacticsRequest { Group = group, Mode = GroupTargetMode.Focus });
            sim.Queue(new SetGroupTacticsRequest { Group = group, Mode = GroupTargetMode.Spread });
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<GroupTactics>(group).Mode, Is.EqualTo(GroupTargetMode.Spread), "precondition");
            Assert.That(IsAfter(sim, hero, rat), Is.True);
        }

        [Test]
        public void GroupModeChanged_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (leader, member) = Pair(sim, GroupTargetMode.Defend, SearchDistance, memberDistance: SearchDistance + 1f);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, member, rat, SearchDistance + 1f);
            TickUntilOnlyRemembered(sim, leader, rat);

            sim.SetGroupTargetMode(GroupOf(sim, leader), GroupTargetMode.Defend);
            Assert.That(IsAfter(sim, leader, rat) && IsAfter(sim, member, rat), Is.True, "nothing changed");
            sim.SetGroupTargetMode(GroupOf(sim, leader), GroupTargetMode.Spread);

            AssertForgotten(sim, leader, rat);
            AssertForgotten(sim, member, rat);
        }

        /// <summary>A search that fails on the way drops the target, and it doesn't come back once its wait is over.</summary>
        [Test]
        public void TargetDropped_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);

            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            sim.Teleport(rat, Home + new float2(3f, 0f));
            for (int tick = 0; tick < 10 && !HasPathFailed(sim, hero); tick++)
            {
                sim.Tick();
            }

            Assert.That(HasPathFailed(sim, hero), Is.True, "precondition: the search failed");
            sim.SetSearchBudget(budget);
            sim.Tick();

            AssertForgotten(sim, hero, rat);
            sim.Tick(sim.GetSingleton<DecisionRules>().UnreachableRetryTicks + 1);
            AssertForgotten(sim, hero, rat);
        }

        [Test]
        public void TargetDies_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);

            sim.RequestDamage(rat, SturdyHp);
            sim.Tick(2);

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition");
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
        }

        [Test]
        public void Recalled_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            var group = GroupOf(sim, hero);

            sim.Recall(group);
            sim.SendGroup(group, Field);
            sim.Tick();

            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(SearchDistance), "precondition: it doesn't see the rat");
            AssertForgotten(sim, hero, rat);
        }

        /// <summary>
        /// Another enemy is picked, and the one across is forgotten for it: also in a tick in which the hero goes for loot, since
        /// nobody is within LootSafeRadius.
        /// </summary>
        [Test]
        public void AnotherPicked_ForgetsTheFirst([Values] bool withLoot)
        {
            const float distance = 6f;
            using var sim = NewSimWithStandingRats(WithWall(BigField));
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.LessThan(5.5f), "precondition: the other is not near");
            var hero = Solo(sim, distance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat, distance);
            var place = sim.LocalPosition(hero);
            // 5.7 from it, edge to edge.
            var other = sim.SpawnEnemy("rat", Field, place + new float2(-2f, math.sqrt(6.3f * 6.3f - 4f)));
            if (withLoot)
            {
                sim.DropItem("rat_tail", 1, Field, place + new float2(-3f, 0f));
            }

            sim.Tick();
            Assert.That(IsAfter(sim, hero, other), Is.EqualTo(!withLoot), "precondition: it goes for the other, or for the loot");
            sim.EntityManager.DestroyEntity(other);
            sim.Tick();

            Assert.That(IsAfter(sim, hero, rat), Is.False);
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(Entity.Null));
        }

        /// <summary>With no enemy near the hero picks loot up as ever, then it goes on.</summary>
        [Test]
        public void LootOnTheWay_AsToday()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(sim.GetSingleton<SimConfig>().LootSafeRadius), "precondition: no enemy is near");
            var tail = sim.DropItem("rat_tail", 1, Field, sim.LocalPosition(hero) + new float2(-3f, 0f));

            sim.Tick(20);

            Assert.That(sim.EntityManager.Exists(tail), Is.False);
            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
            Assert.That(IsAfter(sim, hero, rat), Is.True);
            TickUntilHit(sim, rat);
        }

        /// <summary>A buff that costs mana waits for a target, and a remembered one is one: it goes off on the way, and the hero arrives.</summary>
        [Test]
        public void CostlyBuffOnTheWay_Used_StillArrives()
        {
            var content = WithWall();
            content.Skills.Find(skill => skill.Key == BattleCry).ManaCost = 12;
            using var sim = NewSimWithStandingRats(content);
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            int mana = sim.EntityManager.GetComponentData<Mana>(hero).Current;

            sim.PutOnBar(hero, 0, BattleCry, isLooped: true);
            sim.Tick(2);

            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(mana - 12));
            TickUntilHit(sim, rat);
        }

        /// <summary>
        /// Only the reach the hero fights at ends the chase. An arrow over the stream, from farther than the hero looks, leaves it on
        /// its way.
        /// </summary>
        [Test]
        public void SkillOnTheWay_StillArrives()
        {
            using var sim = NewSimWithStandingRats(new ShootContent().Add(WithStream(), ShotRange));
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            Assert.That(EdgeDistance(sim, hero, rat), Is.LessThan(ShotRange), "precondition");

            sim.PutOnBar(hero, 0, ShootContent.Shoot, isLooped: true);
            TickUntilHit(sim, rat);

            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(SearchDistance), "precondition: hit from afar");
            TickUntilInReach(sim, hero, rat);
        }

        /// <summary>A shot is ready while the hero still swings a buff: it doesn't leave, and the chase goes on.</summary>
        [Test]
        public void SkillReadyWhileBusy_StillRemembers()
        {
            var content = new ShootContent().Add(WithStream(), ShotRange);
            content.Skills.Find(skill => skill.Key == BattleCry).ImpactTicks = 10;
            using var sim = NewSimWithStandingRats(content);
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            sim.PutOnBar(hero, 0, BattleCry, isLooped: true);
            sim.Tick(2);

            sim.PutOnBar(hero, 1, ShootContent.Shoot, isLooped: true);
            sim.Tick(2);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: busy");
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).SkillId, Is.EqualTo(new ContentId(BattleCry)), "precondition: with the buff");
            Assert.That(EdgeDistance(sim, hero, rat), Is.LessThan(ShotRange), "precondition: the shot covers the rat");
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(rat));
        }

        /// <summary>One with its auto-attack off fights at its looped shot's reach: there it stands, and the chase is over.</summary>
        [Test]
        public void AutoAttackOff_ArrivesAtItsSkillsReach_Forgets()
        {
            const float range = 3f;
            using var sim = NewSimWithStandingRats(new ShootContent().Add(WithWall(), range, cooldownTicks: 30));
            var hero = Solo(sim, SearchDistance);
            sim.PutOnBar(hero, 0, ShootContent.Shoot, isLooped: true);
            sim.SetAutoAttack(hero, false);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);

            TickUntilHit(sim, rat);

            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(range - 2f * Step, range), "it stands at its reach");
            AssertForgotten(sim, hero, rat);
        }

        /// <summary>Without a looped attack skill it goes after nobody any more once the auto-attack is off.</summary>
        [Test]
        public void AutoAttackSwitchedOff_NoAttackSkill_Forgotten()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);

            sim.SetAutoAttack(hero, false);

            AssertForgotten(sim, hero, rat);
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
        }

        /// <summary>The hero may walk on in the tick it uses a buff in, so that step is paid for too.</summary>
        [Test]
        public void BuffOnTheWay_TickIsPaidFor()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var hero = Solo(sim, SearchDistance);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            var battleCry = new ContentId(BattleCry);
            sim.PutOnBar(hero, 0, BattleCry, isLooped: true);
            float walkLeft = ChaseOf(sim, hero).WalkLeft;

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(hero).AsNativeArray().Any(cooldown => cooldown.SkillId == battleCry), Is.True, "precondition: used in this tick");
            Assert.That(ChaseOf(sim, hero).WalkLeft, Is.EqualTo(walkLeft - Step).Within(0.01f));
        }

        /// <summary>With no enemy near the hero goes to a dead member it can raise, then on after the rat.</summary>
        [Test]
        public void BodyToRaiseOnTheWay_RaisedThenGoesOn()
        {
            using var sim = NewSimWithStandingRats(new ReviveContent().Add(WithWall()));
            var (hero, member) = Pair(sim, GroupTargetMode.Defend, SearchDistance, memberDistance: 3f);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat);
            sim.Teleport(member, sim.LocalPosition(hero) - new float2(4f, 0f));
            sim.RequestDamage(member, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(member), Is.True, "precondition: dead");
            sim.Give(hero, ReviveContent.Scroll, 1);
            sim.PutOnBar(hero, 0, itemKey: ReviveContent.Scroll, isLooped: true);
            float walkLeft = ChaseOf(sim, hero).WalkLeft;

            sim.Tick();
            Assert.That(IsAfter(sim, hero, rat), Is.False, "it goes to the body");
            Assert.That(ChaseOf(sim, hero).WalkLeft, Is.EqualTo(walkLeft), "which costs the chase nothing");
            sim.Tick(30);

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(member), Is.False, "raised");
            TickUntilInReach(sim, hero, rat);
        }

        /// <summary>The member has a rat of its own beside it, yet goes for the one only its leader's memory holds.</summary>
        [Test]
        public void LeaderRemembers_FocusFollows()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (leader, member) = Pair(sim, GroupTargetMode.Focus, SearchDistance, memberDistance: 15f);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, leader, rat);

            sim.Teleport(member, new float2(15.5f, 15.5f));
            sim.SpawnEnemy("rat", Field, new float2(18.5f, 15.5f));
            sim.Tick();

            Assert.That(IsAfter(sim, leader, rat), Is.True, "precondition");
            Assert.That(IsAfter(sim, member, rat), Is.True);
        }

        /// <summary>The rat the leader remembers is the member's nearest, and it takes the other one.</summary>
        [Test]
        public void Spread_RememberedIsClaimed()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (leader, member) = Pair(sim, GroupTargetMode.Spread, SearchDistance, memberDistance: 15f);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, leader, rat);

            sim.Teleport(member, new float2(14.5f, 10.5f));
            var other = sim.SpawnEnemy("rat", Field, new float2(14.5f, 16.5f));
            sim.Tick();

            Assert.That(IsAfter(sim, leader, rat), Is.True, "precondition");
            Assert.That(IsAfter(sim, member, other), Is.True);
        }

        /// <summary>With its auto-attack off and no skill to attack with the leader keeps no enemy from the member, one it remembers neither.</summary>
        [Test]
        public void Spread_RememberedByWhoAttacksNobody_NotClaimed()
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (leader, member) = Pair(sim, GroupTargetMode.Spread, SearchDistance, memberDistance: 15f);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, leader, rat);

            sim.Teleport(member, new float2(14.5f, 10.5f));
            sim.SpawnEnemy("rat", Field, new float2(14.5f, 16.5f));
            sim.SetAutoAttack(leader, false);

            Assert.That(IsAfter(sim, member, rat), Is.True);
        }

        /// <summary>
        /// A world in which the enemies stand, after its first tick. The warriors start without Battle cry on their bars: a test that
        /// wants a buff puts it there.
        /// </summary>
        private SimTestWorld NewSimWithStandingRats(ContentDefinitions content)
        {
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = SturdyHp;
            content.Classes.Find(definition => definition.Key == "warrior").Skills.Remove(BattleCry);
            return new SimTestWorld(content, enemyDecisions: false, ticks: 1);
        }

        private Entity Solo(SimTestWorld sim, float searchDistance)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetSearchRadius(hero, searchDistance);
            sim.SendGroup(sim.CreateGroup(hero), Field);
            sim.Teleport(hero, Across);
            return hero;
        }

        /// <summary>
        /// Under manual control in the watched group, on its way round with the rat out of the auto-attack radius.
        /// </summary>
        private (Entity Hero, Entity Rat) AutoAttackerOnlyRemembering(SimTestWorld sim)
        {
            var hero = Solo(sim, SearchDistance);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.Observe(GroupOf(sim, hero));
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOnlyRemembered(sim, hero, rat, sim.GetSingleton<DecisionRules>().AutoAttackRadius);
            return (hero, rat);
        }

        /// <summary>The hero beside the wall, where it has not yet seen the rat across.</summary>
        private (Entity Hero, Entity Rat) PutAtTheEdgeOfSight(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetSearchRadius(hero, SearchDistance);
            sim.SendGroup(sim.CreateGroup(hero), Field);
            var rat = sim.TickUntilEnemyIn(Field);
            Assert.That(ChaseOf(sim, hero).Unit, Is.EqualTo(Entity.Null), "precondition: from the entry it doesn't see the rat");
            sim.Teleport(hero, EdgeStart);
            Assert.That(EdgeDistance(sim, hero, rat), Is.InRange(SearchDistance - Step, SearchDistance), "precondition: within the last step of its search distance");
            return (hero, rat);
        }

        /// <summary>A leader across the wall from the rat and a member behind it.</summary>
        private (Entity Leader, Entity Member) Pair(SimTestWorld sim, GroupTargetMode mode, float leaderDistance, float memberDistance)
        {
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            sim.SetSearchRadius(leader, leaderDistance);
            sim.SetSearchRadius(member, memberDistance);
            var group = sim.CreateGroup(leader, member);
            sim.SetGroupTargetMode(group, mode);
            sim.SendGroup(group, Field);
            sim.Teleport(leader, Across);
            sim.Teleport(member, BehindAcross);
            return (leader, member);
        }

        /// <summary>
        /// In defend and focus the member may get there by following its leader, so this proves the leader's memory; the tests of the
        /// leash and of the mode prove a member's.
        /// </summary>
        private void AssertArrivesRoundAWall(GroupTargetMode mode)
        {
            using var sim = NewSimWithStandingRats(WithWall());
            var (leader, member) = Pair(sim, mode, SearchDistance, SearchDistance + 1f);
            var rat = sim.TickUntilEnemyIn(Field);
            float farthest = 0f;
            for (int tick = 0; tick < LongEnough && !(IsInReach(sim, leader, rat) && IsInReach(sim, member, rat)); tick++)
            {
                sim.Tick();
                farthest = math.max(farthest, EdgeDistance(sim, leader, rat));
            }

            string places = $"the leader is at {sim.LocalPosition(leader)}, the member at {sim.LocalPosition(member)}, at most {farthest:F1} from the rat";
            TestContext.WriteLine(places);
            Assert.That(IsInReach(sim, leader, rat) && IsInReach(sim, member, rat), Is.True, places);
            Assert.That(farthest, Is.GreaterThan(SearchDistance + 1f), "precondition: the way leads out of their search distance");
        }

        /// <summary>Until the rat is a tile farther than the character looks, and the character still goes after it.</summary>
        private void TickUntilOnlyRemembered(SimTestWorld sim, Entity character, Entity rat, float searchDistance = SearchDistance)
        {
            for (int tick = 0; tick < 60 && EdgeDistance(sim, character, rat) <= searchDistance + 1f; tick++)
            {
                sim.Tick();
            }

            Assert.That(EdgeDistance(sim, character, rat), Is.GreaterThan(searchDistance + 1f), $"precondition: out of its search distance; it is at {sim.LocalPosition(character)}");
            Assert.That(IsAfter(sim, character, rat), Is.True, "precondition: on its way round");
        }

        private void TickUntilHit(SimTestWorld sim, Entity rat)
        {
            for (int tick = 0; tick < LongEnough && sim.EntityManager.HealthInHundredths(rat) == PointReads.Hundredths(SturdyHp); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(PointReads.Hundredths(SturdyHp)), "it arrives");
        }

        private void TickUntilInReach(SimTestWorld sim, Entity character, Entity rat)
        {
            for (int tick = 0; tick < LongEnough && !IsInReach(sim, character, rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsInReach(sim, character, rat), Is.True, $"it arrives; it is at {sim.LocalPosition(character)}");
        }

        private void AssertForgotten(SimTestWorld sim, Entity character, Entity rat)
        {
            Assert.That(IsAfter(sim, character, rat), Is.False, "it goes after the rat no more");
            Assert.That(ChaseOf(sim, character).Unit, Is.EqualTo(Entity.Null));
        }

        private bool IsInReach(SimTestWorld sim, Entity character, Entity rat)
        {
            return EdgeDistance(sim, character, rat) <= SlashRange;
        }

        /// <summary>It walks to where the unit was when it decided, or to the stand it holds for it (ChosenStand).</summary>
        private bool IsAfter(SimTestWorld sim, Entity character, Entity unit)
        {
            var stand = sim.EntityManager.GetComponentData<ChosenStand>(character);
            var place = stand.Answer == StandAnswer.Stand && stand.Target == unit
                ? stand.Place
                : sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(character)
                && math.distance(MoveTarget(sim, character), place) < Step + 0.01f;
        }

        private bool HasPathFailed(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<PathState>(character).PathFailed;
        }

        private float2 MoveTarget(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<MoveIntent>(character).TargetPosition;
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }
    }
}
