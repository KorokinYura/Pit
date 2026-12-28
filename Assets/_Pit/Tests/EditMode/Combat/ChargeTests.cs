using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Effects;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// The warrior's charge (Plan 06 M8): a use that runs its user straight at the target, through whoever stands between, and
    /// strikes on arrival. One started in tick T moves its user from T + 1 on, a tile a tick. The hero starts at the left of the
    /// arena's middle row, bodies are 0.3 in radius, and nobody decides but where a test says so.
    /// </summary>
    public sealed class ChargeTests : ControlFixture
    {
        private const string Charge = ChargeContent.Charge;
        private const string Whirlwind = "whirlwind";
        private const string Slash = "slash";
        private const string Potion = "rage_potion";
        /// <summary>Physics keeps a body out of a wall but for this much.</summary>
        private const float Slop = 0.03f;
        private const float BodySize = 0.3f;
        private const float ArenaSize = 10f;
        private const int WarriorMana = 100;
        /// <summary>More than any charge of these tests takes, with its blow.</summary>
        private const int LongEnough = 20;
        private const WeaponType SwordsAndAxes = WeaponType.OneHandedSword | WeaponType.TwoHandedSword | WeaponType.OneHandedAxe | WeaponType.TwoHandedAxe;
        private readonly float2 _start = new float2(1.5f, 5.5f);
        private readonly float2 _up = new float2(0f, 1f);

        public enum Ending
        {
            Arrives,
            TargetDies,
            TimeRunsOut,
            Stunned,
            Pushed,
        }

        /// <summary>5 tiles, a tile a tick: there after 5 ticks, and the blow starts in the one after.</summary>
        [Test]
        public void RunsAtItsSpeed_ThenHitsAndStuns()
        {
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 5f);

            for (int tick = 1; tick <= 4; tick++)
            {
                sim.Tick();
                Assert.That(math.distance(sim.LocalPosition(hero), _start + new float2(tick, 0f)), Is.LessThan(0.02f), $"tick {tick}");
                Assert.That(IsCharging(sim, hero), Is.True, $"tick {tick}");
            }

            Assert.That(4 + TicksUntilSwing(sim, hero), Is.InRange(5, 6));
            Assert.That(IsCharging(sim, hero), Is.False, "it is over");
            Assert.That(math.distance(sim.LocalPosition(hero), _start + new float2(5f, 0f)), Is.LessThan(0.05f), "at the target's edge");
            var blow = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That((blow.SkillId, blow.Target, blow.Aim.NamedUnit, blow.Level), Is.EqualTo((new ContentId(Charge), rat, rat, 1)));
            Assert.That((blow.StartTick, blow.ImpactTick), Is.EqualTo((sim.CurrentTick, sim.CurrentTick + ChargeContent.ImpactTicks)));

            sim.Tick(ChargeContent.ImpactTicks - 1);
            Assert.That((Lost(sim, rat), IsStunned(sim, rat)), Is.EqualTo((0, false)), "it is still to land");
            sim.Tick();

            Assert.That((Lost(sim, rat), IsStunned(sim, rat), IsSwinging(sim, hero)), Is.EqualTo((Damage, true, false)));
        }

        [Test]
        public void CooldownAndManaSpentAtStart()
        {
            using var sim = NewSim(ChargingContent());
            var (hero, _) = Charging(sim, 5f);

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(ReadyTick(sim, hero), Is.EqualTo(sim.CurrentTick + ChargeContent.Cooldown));
            Assert.That(ManaOf(sim, hero), Is.EqualTo(WarriorMana - ChargeContent.ManaCost));
            uint ready = ReadyTick(sim, hero);

            sim.Tick(LongEnough);

            Assert.That((ReadyTick(sim, hero), ManaOf(sim, hero)), Is.EqualTo((ready, WarriorMana - ChargeContent.ManaCost)), "once");
        }

        [Test]
        public void ThroughOtherUnits_OnlyTargetHit()
        {
            using var sim = NewSim(ChargingContent());
            var hero = Runner(sim);
            var rats = Rats(sim, Ahead(5f), _start + new float2(2.5f, 0.1f), _start + new float2(4f, -0.2f));
            Use(sim, hero, Charge, rats[0]);

            Assert.That(TicksUntilSwing(sim, hero), Is.InRange(5, 6), "nobody holds it up");
            sim.Tick(ChargeContent.ImpactTicks);

            Assert.That(rats.Select(rat => (Lost(sim, rat), IsStunned(sim, rat))), Is.EqualTo(new[] { (Damage, true), (0, false), (0, false) }));
            Assert.That(math.distance(sim.LocalPosition(rats[1]), _start + new float2(2.5f, 0.1f)), Is.LessThan(0.01f), "nor is anyone moved");
            Assert.That(math.distance(sim.LocalPosition(rats[2]), _start + new float2(4f, -0.2f)), Is.LessThan(0.01f));
        }

        /// <summary>It runs after the target, and the blow lands though that walks on while it is swung.</summary>
        [Test]
        public void TargetWalksAway_StillHit()
        {
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 2.5f);
            var place = sim.LocalPosition(rat);
            sim.OrderMove(rat, new float2(9.5f, 8.5f));

            TicksUntilSwing(sim, hero);
            Assert.That(math.distance(sim.LocalPosition(rat), place), Is.GreaterThan(0.7f), "precondition: it walks");
            sim.Tick(ChargeContent.ImpactTicks);

            Assert.That((Lost(sim, rat), IsStunned(sim, rat)), Is.EqualTo((Damage, true)));
        }

        [Test]
        public void BlockedByTree_Refused()
        {
            using var sim = NewSim(WithTree(ChargingContent(), new int2(4, 5)));
            var hero = Runner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();

            Use(sim, hero, Charge, rat);

            AssertNotStarted(sim, hero, SkillUseResult.NoClearLine);
        }

        /// <summary>Deep water on the straight way: a shot would fly over it, feet don't.</summary>
        [Test]
        public void Charge_AcrossWater_Refused()
        {
            using var sim = NewSim(WithWater(ChargingContent(), new int2(4, 5)));
            var hero = Runner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();

            Use(sim, hero, Charge, rat);

            var line = new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
            Assert.That(line.IsClear(sim.ToWorld(Arena, _start), sim.ToWorld(Arena, Ahead(5f))), Is.True, "precondition: a shot would fly");
            AssertNotStarted(sim, hero, SkillUseResult.NoClearLine);
        }

        /// <summary>A shot would fly past the tree's corner; a body 0.3 in radius doesn't fit.</summary>
        [Test]
        public void CornerCutsBody_RayClear_Refused()
        {
            using var sim = NewSim(WithTree(ChargingContent(), new int2(4, 5)));
            var hero = Runner(sim);
            var above = new float2(0f, 0.65f);
            sim.Teleport(hero, _start + above);
            var rat = Rats(sim, Ahead(5f) + above).Single();

            Use(sim, hero, Charge, rat);

            var line = new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
            Assert.That(line.IsClear(sim.ToWorld(Arena, _start + above), sim.ToWorld(Arena, Ahead(5f) + above)), Is.True, "precondition: a shot would fly");
            AssertNotStarted(sim, hero, SkillUseResult.NoClearLine);
        }

        /// <summary>The way ends at the target's edge, so what stands right behind the target is not in it.</summary>
        [Test]
        public void TargetAtWall_Allowed([Values] bool isTree)
        {
            using var sim = NewSim(isTree ? WithTree(ChargingContent(), new int2(8, 5)) : ChargingContent());
            var hero = Runner(sim);
            float wall = isTree ? 8f : ArenaSize;
            sim.Teleport(hero, new float2(wall - 6f, 5.5f));
            var rat = Rats(sim, new float2(wall - BodySize, 5.5f)).Single();

            Use(sim, hero, Charge, rat);

            AssertStartedAndLands(sim, hero, rat);
        }

        [Test]
        public void UserAlongWall_Allowed()
        {
            using var sim = NewSim(ChargingContent());
            var hero = Runner(sim);
            sim.Teleport(hero, new float2(1.5f, BodySize));
            var rat = Rats(sim, new float2(7.1f, BodySize)).Single();

            Use(sim, hero, Charge, rat);

            AssertStartedAndLands(sim, hero, rat);
        }

        [Test]
        public void TargetDies_EndsWithoutHit()
        {
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 5f);
            var other = Rats(sim, _start + new float2(2.5f, 1f)).Single();
            sim.Tick(2);
            sim.RequestDamage(rat, 1_000_000);
            sim.Tick();

            sim.Tick();

            Assert.That((IsCharging(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((false, false)));
            AssertStandsWithoutHit(sim, hero, other);
        }

        /// <summary>A wall no way leads through comes between them on the way: twice the time the way takes, and it gives up.</summary>
        [Test]
        public void TargetBehindWall_EndsInTime()
        {
            AssertHeldUntilTimeRunsOut(WithWall(ChargingContent()));
        }

        /// <summary>The same with deep water: the runner stops at the shore.</summary>
        [Test]
        public void TargetWalksBehindWater_BodyStops()
        {
            AssertHeldUntilTimeRunsOut(WithWater(ChargingContent(), Column(8)));
        }

        [Test]
        public void StunnedOnTheWay_Ends()
        {
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 5f);
            sim.Tick(2);
            Land(sim, hero, Stun);
            var place = sim.LocalPosition(hero);

            sim.Tick();

            Assert.That((IsStunned(sim, hero), IsCharging(sim, hero)), Is.EqualTo((true, false)));
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f), "it stops where the stun caught it");
            AssertStandsWithoutHit(sim, hero, rat);
        }

        /// <summary>The shorter push flies for one tick alone, over before anyone could see it.</summary>
        [Test]
        public void PushedOnTheWay_Ends([Values(0.5f, 2.5f)] float distance)
        {
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 5f);
            sim.Tick(2);
            Push(sim, hero, distance);
            sim.Tick();
            var place = sim.LocalPosition(hero);

            sim.Tick();
            Assert.That(IsCharging(sim, hero), Is.False);
            sim.Tick(PushContent.WaveTicks);

            Assert.That(math.distance(sim.LocalPosition(hero), place + distance * _up), Is.LessThan(0.05f), "it goes the push's way alone");
            AssertStandsWithoutHit(sim, hero, rat);
        }

        /// <summary>The stun or the push lands in the very tick the charge arrives in, right after its blow has started.</summary>
        [Test]
        public void ControlLandsAsItArrives_NoHit([Values] bool isPush)
        {
            int arrival = TicksToArrive(5f);
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 5f);
            sim.Tick(arrival - 1);
            Assert.That((IsCharging(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((true, false)), "precondition: a tick before it arrives");
            if (isPush)
            {
                Push(sim, hero, 1f);
            }
            else
            {
                Request(sim, hero, Stun);
            }

            sim.Tick();

            var blow = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That((blow.SkillId, blow.StartTick), Is.EqualTo((new ContentId(Charge), sim.CurrentTick)), "precondition: the blow started now");
            Assert.That((sim.EntityManager.IsComponentEnabled<Push>(hero), IsStunned(sim, hero)), Is.EqualTo((isPush, !isPush)), "precondition: it landed");
            Assert.That((IsCharging(sim, hero), IsSwinging(sim, hero), CollidesWithUnits(sim, hero)), Is.EqualTo((false, false, true)));
            sim.Tick(PushContent.WaveTicks);
            AssertStandsWithoutHit(sim, hero, rat);
            Assert.That(CollidesWithUnits(sim, hero), Is.True);
        }

        [Test]
        public void MoveOrder_RunsOnAndStrikes_ThenWalks()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();
            sim.Tick();
            ChargeByHand(sim, hero, rat);
            Assert.That(IsCharging(sim, hero), Is.True, "precondition");
            uint ready = ReadyTick(sim, hero);
            sim.Tick(2);
            var place = sim.LocalPosition(hero);
            var point = new float2(2.5f, 2.5f);

            sim.OrderManualMove(hero, point);

            Assert.That(IsCharging(sim, hero), Is.True);
            Assert.That(sim.LocalPosition(hero).x - place.x, Is.EqualTo(1f).Within(0.02f), "a step of its run");
            TicksUntilSwing(sim, hero);
            sim.OrderManualMove(hero, point);
            Assert.That(IsSwinging(sim, hero), Is.True, "nor does an order break the blow");
            sim.Tick(ChargeContent.ImpactTicks);
            Assert.That((Lost(sim, rat), IsStunned(sim, rat), ReadyTick(sim, hero)), Is.EqualTo((Damage, true, ready)));
            Assert.That(CollidesWithUnits(sim, hero), Is.True);
            sim.Tick(60);
            Assert.That(math.distance(sim.LocalPosition(hero), point), Is.LessThan(0.15f), "it arrived");
        }

        [Test]
        public void StopOnTheWay_StandsWithoutABlow()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();
            sim.Tick();
            ChargeByHand(sim, hero, rat);
            uint ready = ReadyTick(sim, hero);
            sim.Tick(2);
            Assert.That(IsCharging(sim, hero), Is.True, "precondition");
            var place = sim.LocalPosition(hero);

            sim.OrderManualStop(hero);
            Assert.That((IsCharging(sim, hero), CollidesWithUnits(sim, hero)), Is.EqualTo((false, true)));
            sim.Tick(LongEnough);

            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f), "it stands");
            Assert.That((Lost(sim, rat), IsStunned(sim, rat), ReadyTick(sim, hero)), Is.EqualTo((0, false, ready)));
        }

        [Test]
        public void RecalledOnTheWay_NothingLeft()
        {
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 5f);
            sim.Tick(2);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;

            sim.Recall(group);

            Assert.That((sim.EntityManager.HasComponent<Charge>(hero), sim.EntityManager.HasComponent<Swing>(hero)), Is.EqualTo((false, false)), "in the hub");
            sim.SendGroup(group, Arena);
            Assert.That((IsCharging(sim, hero), CollidesWithUnits(sim, hero)), Is.EqualTo((false, true)));
            sim.Tick(LongEnough);
            Assert.That(Lost(sim, rat), Is.Zero);
        }

        [Test]
        public void DiesOnTheWay_NoHit()
        {
            using var sim = NewSim(ChargingContent());
            var (hero, rat) = Charging(sim, 5f);
            sim.Tick(2);
            sim.RequestDamage(hero, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");

            sim.Tick(LongEnough);
            Assert.That(Lost(sim, rat), Is.Zero);
            sim.Queue(new ReviveRequest { Character = hero, Percent = 30 });
            sim.Tick(12);

            Assert.That((IsCharging(sim, hero), CollidesWithUnits(sim, hero)), Is.EqualTo((false, true)), "it gets up free");
            sim.Tick(LongEnough);
            Assert.That(Lost(sim, rat), Is.Zero);
        }

        /// <summary>A move order's end: MoveOrder_Ends_CooldownSpent.</summary>
        [Test]
        public void AfterAnyEnd_CollidesWithUnits([Values] Ending ending)
        {
            using var sim = NewSim(ending == Ending.TimeRunsOut ? WithWall(ChargingContent()) : ChargingContent());
            var (hero, rat) = Charging(sim, 3.4f);
            Assert.That(CollidesWithUnits(sim, hero), Is.False, "from its first tick on");
            sim.Tick();
            switch (ending)
            {
                case Ending.TargetDies:
                    sim.RequestDamage(rat, 1_000_000);
                    break;
                case Ending.TimeRunsOut:
                    sim.Teleport(rat, new float2(9.5f, 5.5f));
                    break;
                case Ending.Stunned:
                    Request(sim, hero, Stun);
                    break;
                case Ending.Pushed:
                    Push(sim, hero, 1f);
                    break;
            }

            for (int tick = 0; tick < LongEnough && IsCharging(sim, hero); tick++)
            {
                Assert.That(CollidesWithUnits(sim, hero), Is.False, $"on its way, tick {tick}");
                sim.Tick();
            }

            Assert.That((IsCharging(sim, hero), CollidesWithUnits(sim, hero)), Is.EqualTo((false, true)));
            Assert.That(IsSwinging(sim, hero), Is.EqualTo(ending == Ending.Arrives));
        }

        /// <summary>The runner stops among the crowd, over one of it: they part, and nobody is pressed into the wall behind.</summary>
        [Test]
        public void IntoCrowd_PushedApart_NobodyInWall()
        {
            using var sim = NewSim(ChargingContent());
            var hero = Runner(sim);
            sim.Teleport(hero, new float2(3f, 5.5f));
            var target = Rats(sim, new float2(8.9f, 5.5f)).Single();
            var crowd = Rats(sim, (from x in new[] { 8.2f, 8.9f, 9.6f } from y in new[] { 4.8f, 5.5f, 6.2f } where x != 8.9f || y != 5.5f select new float2(x, y)).ToArray());
            var everyone = crowd.Append(target).Append(hero).ToArray();
            Use(sim, hero, Charge, target);

            // Looked at before each tick: physics starts to part them in the very tick the charge ends.
            float closest = float.MaxValue;
            while (IsCharging(sim, hero))
            {
                closest = crowd.Min(rat => EdgeGap(sim, hero, rat));
                sim.Tick();
            }

            Assert.That((IsSwinging(sim, hero), closest < -0.2f), Is.EqualTo((true, true)), "precondition: it arrived, over one of them");
            // Read after the arrival's own physics step, which has already parted them a part of the way.
            Assert.That(crowd.Min(rat => EdgeGap(sim, hero, rat)), Is.LessThan(-0.05f), "precondition: they still overlap once it has arrived");
            for (int tick = 0; tick < LongEnough; tick++)
            {
                sim.Tick();
                foreach (var unit in everyone)
                {
                    Assert.That(math.cmax(sim.LocalPosition(unit)), Is.LessThan(ArenaSize - BodySize + 2f * Slop), $"tick {tick}");
                }
            }

            foreach (var unit in everyone)
            {
                foreach (var other in everyone.Where(other => other != unit))
                {
                    Assert.That(EdgeGap(sim, unit, other), Is.GreaterThan(-0.05f), "they stand apart");
                }
            }
        }

        /// <summary>It collides with nobody, but what looks for units around still finds it.</summary>
        [Test]
        public void SensorsFindCharging()
        {
            var content = new AreaContent().Add(ChargingContent());
            Skill(content, AreaContent.Spin).Range = 3f;
            using var sim = NewSim(content);
            var (hero, _) = Charging(sim, 5f);
            var beside = Rats(sim, _start + new float2(2.5f, 1.5f)).Single();
            sim.Tick(2);

            sim.OrderSkill(beside, AreaContent.Spin, hero);
            sim.Tick();

            Assert.That(IsCharging(sim, hero), Is.True, "precondition: on its way");
            Assert.That(Lost(sim, hero), Is.GreaterThan(0));
        }

        [Test]
        public void ControlImmuneTarget_HitNotStunned()
        {
            var content = ChargingContent();
            content.Enemies.Find(enemy => enemy.Key == "rat").IsControlImmune = true;
            using var sim = NewSim(content);
            var (hero, rat) = Charging(sim, 5f);

            TicksUntilSwing(sim, hero);
            sim.Tick(ChargeContent.ImpactTicks);

            Assert.That((Lost(sim, rat), IsStunned(sim, rat)), Is.EqualTo((Damage, false)));
        }

        [Test]
        public void SlowedUser_SameSpeed()
        {
            using var sim = NewSim(ChargingContent());
            var hero = Runner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();
            sim.AddModifier(hero, StatType.MoveSpeed, -50);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.MoveSpeed, Is.EqualTo(50), "precondition");
            Use(sim, hero, Charge, rat);

            sim.Tick(3);

            Assert.That(math.distance(sim.LocalPosition(hero), _start + new float2(3f, 0f)), Is.LessThan(0.02f));
        }

        [Test]
        public void PotionByHandOnTheWay_WaitsThenGoes()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();
            sim.PutOnBar(hero, 1, itemKey: Potion);
            sim.Give(hero, Potion, 1);
            sim.Tick();
            ChargeByHand(sim, hero, rat);
            sim.Tick();

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, ItemId = new ContentId(Potion) });
            sim.Tick();
            int waited = 0;
            for (; waited < LongEnough && (IsCharging(sim, hero) || IsSwinging(sim, hero)); waited++)
            {
                Assert.That((OrderOf(sim, hero).HasUse, sim.CountOf(hero, Potion)), Is.EqualTo((true, 1)), $"it waits, tick {waited}");
                sim.Tick();
            }

            Assert.That(waited, Is.GreaterThan(ChargeContent.ImpactTicks), "precondition: through the way and the blow");
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage), "the charge landed");
            sim.Tick();
            Assert.That((OrderOf(sim, hero).HasUse, sim.CountOf(hero, Potion)), Is.EqualTo((false, 0)), "it goes");
        }

        /// <summary>The potion waits through the charge and its blow, and goes before the walk.</summary>
        [Test]
        public void PotionWaits_MoveOrder_DrunkAfterTheBlow_ThenWalks()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();
            sim.PutOnBar(hero, 1, itemKey: Potion);
            sim.Give(hero, Potion, 1);
            sim.Tick();
            ChargeByHand(sim, hero, rat);
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, ItemId = new ContentId(Potion) });
            sim.Tick();
            Assert.That((IsCharging(sim, hero), OrderOf(sim, hero).HasUse, sim.CountOf(hero, Potion)), Is.EqualTo((true, true, 1)), "precondition: it waits");

            sim.OrderManualMove(hero, new float2(2.5f, 2.5f));

            Assert.That((IsCharging(sim, hero), OrderOf(sim, hero).HasUse), Is.EqualTo((true, true)), "it still waits");
            TicksUntilSwing(sim, hero);
            sim.Tick(ChargeContent.ImpactTicks);
            Assert.That((Lost(sim, rat), sim.CountOf(hero, Potion)), Is.EqualTo((Damage, 1)), "the blow landed first");
            var place = sim.LocalPosition(hero);
            sim.Tick();
            var swing = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That((swing.ItemId, swing.StartTick), Is.EqualTo((new ContentId(Potion), sim.CurrentTick)), "its swing started now");
            Assert.That((OrderOf(sim, hero).HasUse, sim.CountOf(hero, Potion)), Is.EqualTo((false, 0)));
            sim.Tick(LongEnough);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.GreaterThan(1f), "then it walks");
        }

        /// <summary>The skill that waits for the charge goes with the order: the blow lands, then the hero walks without it.</summary>
        [Test]
        public void SkillWaits_MoveOrder_DroppedAndTheBlowLands()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();
            sim.PutOnBar(hero, 1, "drink_rage");
            sim.Tick();
            ChargeByHand(sim, hero, rat);
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = new ContentId("drink_rage") });
            sim.Tick();
            Assert.That((IsCharging(sim, hero), OrderOf(sim, hero).HasUse), Is.EqualTo((true, true)), "precondition: it waits");

            sim.OrderManualMove(hero, new float2(2.5f, 2.5f));

            Assert.That((IsCharging(sim, hero), OrderOf(sim, hero).HasUse), Is.EqualTo((true, false)), "only the skill is dropped");
            Assert.That(sim.RejectionReasons(), Is.Empty);
            TicksUntilSwing(sim, hero);
            sim.Tick(ChargeContent.ImpactTicks);
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage), "the blow landed");
            var place = sim.LocalPosition(hero);
            sim.Tick(LongEnough);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).SkillId, Is.EqualTo(new ContentId(Charge)), "nothing used after it");
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.GreaterThan(1f), "it walks");
        }

        [Test]
        public void AttackOrderOnTheWay_CarriedOutAfter()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rats = Rats(sim, Ahead(5f), _start + new float2(3f, 3f));
            sim.Tick();
            ChargeByHand(sim, hero, rats[0]);
            sim.Tick();

            sim.OrderManualAttack(hero, rats[1]);

            Assert.That(IsCharging(sim, hero), Is.True, "it runs on");
            TicksUntilSwing(sim, hero);
            sim.Tick(ChargeContent.ImpactTicks);
            Assert.That((Lost(sim, rats[0]), IsStunned(sim, rats[0]), Lost(sim, rats[1])), Is.EqualTo((Damage, true, 0)));
            sim.Tick(40);
            Assert.That(Lost(sim, rats[1]), Is.GreaterThan(0), "then the other one");
        }

        [Test]
        public void SwitchToAutobattleOnTheWay_RunsOn()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();
            sim.Tick();
            ChargeByHand(sim, hero, rat);
            sim.Tick();

            sim.SetControlMode(hero, ControlMode.Auto);

            Assert.That(IsCharging(sim, hero), Is.True);
            TicksUntilSwing(sim, hero);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).SkillId, Is.EqualTo(new ContentId(Charge)));
            sim.Tick(ChargeContent.ImpactTicks);
            Assert.That((Lost(sim, rat), IsStunned(sim, rat)), Is.EqualTo((Damage, true)));
        }

        [TestCase(2, ChargeContent.Range, ChargeContent.SecondLevelRange)]
        [TestCase(3, ChargeContent.SecondLevelRange, ChargeContent.ThirdLevelRange)]
        public void Level2And3_ReachFarther_SameDamage(int level, float previousRange, float range)
        {
            using var sim = NewSim(ChargingContent());
            var hero = Runner(sim);
            sim.Teleport(hero, new float2(0.5f, 5.5f));
            var rat = Rats(sim, new float2(0.5f + 2f * BodySize + range - 0.1f, 5.5f)).Single();
            Assert.That(range - 0.1f, Is.GreaterThan(previousRange), "precondition: only this level reaches it");
            sim.SetKnownLevel(hero, Charge, level - 1);
            Use(sim, hero, Charge, rat);
            AssertNotStarted(sim, hero, SkillUseResult.OutOfRange);

            sim.SetKnownLevel(hero, Charge, level);
            Use(sim, hero, Charge, rat);

            AssertStartedAndLands(sim, hero, rat);
        }

        /// <summary>From too far away it walks up to the range, and charges from there.</summary>
        [Test]
        public void Autobattle_UsesInItsBand_ByHandToo([Values] bool isByHand, [Values(4f, 7.2f)] float distance)
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = isByHand ? OrderedRunner(sim) : AutobattleRunner(sim, Charge);
            var rat = Rats(sim, Ahead(distance)).Single();
            sim.Tick();
            if (isByHand && !IsCharging(sim, hero))
            {
                ChargeByHand(sim, hero, rat);
            }

            AssertChargesFrom(sim, hero, rat, math.min(distance, ChargeContent.Range));
        }

        /// <summary>From a tile away it isn't even tried, and nobody steps back for it.</summary>
        [Test]
        public void Autobattle_TooNear_NextSlot()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = AutobattleRunner(sim, Charge, Whirlwind);
            Rats(sim, Ahead(1f));

            var swung = sim.SkillsSwung(hero, 40);

            Assert.That(swung, Has.Member(new ContentId(Whirlwind)).And.Member(new ContentId(Slash)));
            Assert.That(IsCoolingDown(sim, hero, Charge), Is.False, "never used");
            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(_start.x - 0.05f), "nor does it step back");
        }

        [Test]
        public void ByHand_Far_WalksUpThenCharges()
        {
            using var sim = OrdersSim(ChargingContent());
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(7.2f)).Single();
            sim.Tick();

            ChargeByHand(sim, hero, rat);

            Assert.That((IsCharging(sim, hero), OrderOf(sim, hero).IsWalkingToUse), Is.EqualTo((false, true)), "it walks first");
            Assert.That(ManaOf(sim, hero), Is.EqualTo(WarriorMana), "nothing spent yet");
            AssertChargesFrom(sim, hero, rat, ChargeContent.Range);
            Assert.That(OrderOf(sim, hero).HasUse, Is.False, "used once");
            AssertStartedAndLands(sim, hero, rat);
        }

        /// <summary>
        /// Past the range, with a pond or a grove of the same cells on the straight way: it walks round it, through the range with
        /// the way still blocked, and charges once its body fits through.
        /// </summary>
        [Test]
        public void ByHand_FarBehindWaterOrTrees_WalksRoundThenCharges([Values] bool isWater)
        {
            var blocked = (from x in new[] { 4, 5 } from y in new[] { 4, 5, 6 } select new int2(x, y)).ToArray();
            var content = ChargingContent();
            if (isWater)
            {
                WithWater(content, blocked);
            }
            else
            {
                content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(blocked);
            }

            using var sim = OrdersSim(content);
            var hero = OrderedRunner(sim);
            var rat = Rats(sim, Ahead(7.2f)).Single();
            sim.Tick();
            ChargeByHand(sim, hero, rat);
            Assert.That(OrderOf(sim, hero).IsWalkingToUse, Is.True, "precondition: out of range");

            bool wasHeldInRange = false;
            for (int tick = 0; tick < 100 && !IsCharging(sim, hero); tick++)
            {
                wasHeldInRange |= OrderOf(sim, hero).IsWayBlocked;
                sim.Tick();
                var cell = (int2)math.floor(sim.LocalPosition(hero));
                Assert.That(blocked, Has.No.Member(cell), $"tick {tick}");
            }

            Assert.That(wasHeldInRange, Is.True, "in range it walked on, the way blocked");
            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertStartedAndLands(sim, hero, rat);
        }

        [Test]
        public void NoSwordOrAxe_Refused()
        {
            var content = ChargingContent();
            Skill(content, Charge).Weapons = SwordsAndAxes;
            using var sim = NewSim(content);
            var hero = Runner(sim);
            var rat = Rats(sim, Ahead(5f)).Single();

            Use(sim, hero, Charge, rat);
            AssertNotStarted(sim, hero, SkillUseResult.RequirementsNotMet);

            sim.Equip(hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Use(sim, hero, Charge, rat);
            Assert.That(IsCharging(sim, hero), Is.True);
        }

        [Test]
        public void SameSeed_SameResult()
        {
            ulong first = Brawl(seed: 7);

            Assert.That(Brawl(seed: 7), Is.EqualTo(first));
            Assert.That(Brawl(seed: 8), Is.Not.EqualTo(first), "the seed matters: a crit");
        }

        /// <summary>Two warriors that loop the charge among rats that crit and knock them back; the state after 20 seconds.</summary>
        private ulong Brawl(uint seed)
        {
            var content = new PushContent().Add(ChargingContent());
            Skill(content, Charge).CooldownTicks = 30;
            Skill(content, Charge).ManaCost = 0;
            Skill(content, Charge).Raises.Clear();
            Skill(content, PushContent.Shove).PushDistance = 3f;
            Skill(content, PushContent.Shove).CooldownTicks = 40;
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.BasicCritChance, rat.Stats.BasicCritPower) = (500, 200);
            rat.Skills.Add(PushContent.Shove);
            using var sim = new SimTestWorld(content, seed, ticks: 1);
            var heroes = new[] { "first", "second" }.Select(name => sim.Hire(name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Arena);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], new float2(1.5f, 4.5f + 2f * i));
                sim.PutOnBar(heroes[i], 0, Charge, isLooped: true);
            }

            Rats(sim, new float2(6.5f, 4.5f), new float2(6.5f, 6.5f), new float2(8.5f, 5.5f));
            int charging = 0;
            for (int tick = 0; tick < 200; tick++)
            {
                sim.Tick();
                charging += heroes.Count(hero => IsCharging(sim, hero));
            }

            Assert.That(charging, Is.GreaterThan(10), "precondition: they charge again and again");
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>The stuns too, and the charge for the hero.</summary>
        private ContentDefinitions ChargingContent()
        {
            return new ChargeContent().Add(StunningContent());
        }

        private ContentDefinitions WithTree(ContentDefinitions content, int2 cell)
        {
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(cell);
            return content;
        }

        /// <summary>The arena's column 8 walled off from edge to edge.</summary>
        private ContentDefinitions WithWall(ContentDefinitions content)
        {
            foreach (var cell in Column(8))
            {
                WithTree(content, cell);
            }

            return content;
        }

        private ContentDefinitions WithWater(ContentDefinitions content, params int2[] cells)
        {
            new TestContent().AddLow(content.Locations.Find(location => location.Key == Arena), cells);
            return content;
        }

        /// <summary>The arena's cells of this column, from edge to edge.</summary>
        private int2[] Column(int x)
        {
            return Enumerable.Range(0, (int)ArenaSize).Select(y => new int2(x, y)).ToArray();
        }

        /// <summary>The point on the runner's row this far ahead of it, from edge to edge.</summary>
        private float2 Ahead(float distance)
        {
            return _start + new float2(2f * BodySize + distance, 0f);
        }

        /// <summary>The hero at the start of its run.</summary>
        private Entity Runner(SimTestWorld sim)
        {
            var hero = Hero(sim);
            sim.Teleport(hero, _start);
            return hero;
        }

        /// <summary>A hero in the tick its charge at a rat this far ahead starts.</summary>
        private (Entity Hero, Entity Rat) Charging(SimTestWorld sim, float distance)
        {
            var hero = Runner(sim);
            var rat = Rats(sim, Ahead(distance)).Single();
            Use(sim, hero, Charge, rat);
            Assert.That((IsCharging(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((true, false)), "precondition: it charges");
            Assert.That(math.distance(sim.LocalPosition(hero), _start), Is.LessThan(0.01f), "precondition: it sets out in the next tick");
            return (hero, rat);
        }

        /// <summary>
        /// A world where the enemies don't decide, and the characters only once the runner is ready (<see cref="OrderedRunner"/>,
        /// <see cref="AutobattleRunner"/>): a new hire would shout on arrival, and hit harder for it.
        /// </summary>
        private SimTestWorld OrdersSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, decisions: false, ticks: 1);
        }

        /// <summary>The runner of a watched group, under the player's orders, with the charge first on its bar.</summary>
        private Entity OrderedRunner(SimTestWorld sim)
        {
            var hero = Runner(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.PutOnBar(hero, 0, Charge);
            sim.EnableSystem<CharacterDecisionSystem>();
            return hero;
        }

        /// <summary>The runner on autobattle with these skills looped.</summary>
        private Entity AutobattleRunner(SimTestWorld sim, params string[] looped)
        {
            var hero = Runner(sim);
            for (int slot = 0; slot < looped.Length; slot++)
            {
                sim.PutOnBar(hero, slot, looped[slot], isLooped: true);
            }

            sim.EnableSystem<CharacterDecisionSystem>();
            return hero;
        }

        /// <summary>The player uses the charge on this one, and the tick that handles it.</summary>
        private void ChargeByHand(SimTestWorld sim, Entity hero, Entity target)
        {
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 0, SkillId = new ContentId(Charge), Aim = new SkillAim { Kind = AimKind.Unit, Unit = target } });
            sim.Tick();
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: not refused");
        }

        /// <summary>Runs the charge until its blow starts; how many ticks it took.</summary>
        private int TicksUntilSwing(SimTestWorld sim, Entity hero)
        {
            for (int tick = 1; tick <= LongEnough; tick++)
            {
                sim.Tick();
                if (IsSwinging(sim, hero))
                {
                    return tick;
                }
            }

            throw new AssertionException("The charge never arrived.");
        }

        /// <summary>The same for a charge at a rat this far ahead, in a world of its own.</summary>
        private int TicksToArrive(float distance)
        {
            using var sim = NewSim(ChargingContent());
            var (hero, _) = Charging(sim, distance);
            return TicksUntilSwing(sim, hero);
        }

        /// <summary>The charge starts at this distance or a step of the walk nearer, in this tick or one after.</summary>
        private void AssertChargesFrom(SimTestWorld sim, Entity hero, Entity rat, float distance)
        {
            for (int tick = 0; tick < 2 * LongEnough && !IsCharging(sim, hero); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsCharging(sim, hero), Is.True);
            Assert.That(EdgeGap(sim, hero, rat), Is.InRange(distance - 0.3f, distance + 0.01f));
        }

        /// <summary>In a world whose column 8 is blocked, the target is suddenly behind it; the charge is held up there for 4 ticks, twice.</summary>
        private void AssertHeldUntilTimeRunsOut(ContentDefinitions content)
        {
            using var sim = NewSim(content);
            var (hero, rat) = Charging(sim, 3.4f);
            sim.Tick();
            sim.Teleport(rat, new float2(9.5f, 5.5f));

            for (int tick = 2; tick < 8; tick++)
            {
                sim.Tick();
                Assert.That(IsCharging(sim, hero), Is.True, $"tick {tick}");
                Assert.That(sim.LocalPosition(hero).x, Is.LessThan(8f - BodySize + Slop), $"tick {tick}");
            }

            sim.Tick();

            Assert.That((IsCharging(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((false, false)), "4 ticks, twice");
            AssertStandsWithoutHit(sim, hero, rat);
        }

        private void AssertStartedAndLands(SimTestWorld sim, Entity hero, Entity rat)
        {
            Assert.That((Result(sim, hero), IsCharging(sim, hero)), Is.EqualTo((SkillUseResult.Used, true)));
            TicksUntilSwing(sim, hero);
            sim.Tick(ChargeContent.ImpactTicks);
            Assert.That((Lost(sim, rat), IsStunned(sim, rat)), Is.EqualTo((Damage, true)));
        }

        private void AssertNotStarted(SimTestWorld sim, Entity hero, SkillUseResult result)
        {
            Assert.That((Result(sim, hero), IsCharging(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((result, false, false)));
            Assert.That((IsCoolingDown(sim, hero, Charge), ManaOf(sim, hero)), Is.EqualTo((false, WarriorMana)), "nothing spent");
        }

        /// <summary>The charge is over for good: the hero goes nowhere, the rat is unhurt, and the cooldown stays spent.</summary>
        private void AssertStandsWithoutHit(SimTestWorld sim, Entity hero, Entity rat)
        {
            sim.Tick();
            var place = sim.LocalPosition(hero);
            for (int tick = 0; tick < LongEnough; tick++)
            {
                sim.Tick();
                Assert.That((IsCharging(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((false, false)), $"tick {tick}");
            }

            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.01f), "it stands");
            Assert.That((Lost(sim, rat), IsCoolingDown(sim, hero, Charge)), Is.EqualTo((0, true)));
        }

        /// <summary>Requests a push upward for the next tick, as a skill's hit would.</summary>
        private void Push(SimTestWorld sim, Entity target, float distance)
        {
            sim.Queue(new PushRequest { Target = target, Direction = _up, Distance = distance });
        }

        /// <summary>From edge to edge; negative while the two overlap.</summary>
        private float EdgeGap(SimTestWorld sim, Entity unit, Entity other)
        {
            return math.distance(sim.LocalPosition(unit), sim.LocalPosition(other)) - 2f * BodySize;
        }

        private bool IsCharging(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Charge>(unit);
        }

        private bool CollidesWithUnits(SimTestWorld sim, Entity unit)
        {
            var filter = sim.EntityManager.GetComponentData<PhysicsCollider>(unit).Value.Value.GetCollisionFilter();
            Assert.That((filter.BelongsTo, filter.CollidesWith & CollisionLayers.StopsBodies), Is.EqualTo((CollisionLayers.Player, CollisionLayers.StopsBodies)), "always its team's, and stopped by walls and water");
            return (filter.CollidesWith & (CollisionLayers.Player | CollisionLayers.Enemy)) != 0;
        }

        private uint ReadyTick(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(hero).AsNativeArray().ToArray().Single(cooldown => cooldown.SkillId == new ContentId(Charge)).ReadyTick;
        }

        private int ManaOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Mana>(hero).Current;
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(unit);
        }
    }
}
