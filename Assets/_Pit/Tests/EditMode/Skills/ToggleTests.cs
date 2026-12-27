using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Tests.Skills
{
    /// <summary>
    /// Toggle skills (Plan 06 M4 Task 5) on the toggle content: the switch is the player's and is kept, the effect works only
    /// in a location while the mana lasts. A level 1 warrior has 12 Attack, 300 Defense and 100 mana, 10 ticks make a second
    /// and nothing regenerates. Nobody decides unless a test says so.
    /// </summary>
    public sealed class ToggleTests
    {
        private const string Berserker = ToggleContent.Berserker;
        private const string BerserkerEffect = ToggleContent.BerserkerEffect;
        private const string Guard = ToggleContent.Guard;
        private const string GuardEffect = ToggleContent.GuardEffect;
        private const string BladeFocus = ToggleContent.BladeFocus;
        private const int Second = 10;
        private const int MainHand = 0;
        // Berserker's, guard's and blade focus's slots on a KnowingHero's bar.
        private const int BerserkerSlot = 10;
        private const int GuardSlot = 11;
        private const int BladeFocusSlot = 12;

        [Test]
        public void SwitchOn_EffectSameTick()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);

            sim.SwitchToggle(hero, Berserker, true);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            var effect = Effects(sim, hero).Single();
            Assert.That((effect.EffectId, effect.Source, effect.RemainingTicks, effect.Level, effect.PowerPercent), Is.EqualTo((new ContentId(BerserkerEffect), hero, ActiveEffect.Endless, 1, 100)));
            Assert.That((Stats(sim, hero).Attack, Stats(sim, hero).Defense), Is.EqualTo((15, 240)), "+25% of 12, −20% of 300");
        }

        /// <summary>A toggle switches at once: no swing starts and no cooldown is set.</summary>
        [Test]
        public void SwitchOn_NoSwingNoCooldown()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);

            sim.SwitchToggle(hero, Berserker, true);

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(hero).Length, Is.Zero);
        }

        [Test]
        public void SwitchOff_EffectAndModifiersGone()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1), "precondition");

            sim.SwitchToggle(hero, Berserker, false);

            AssertNothingWorks(sim, hero);
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        /// <summary>The newest switch wins, whatever the levels.</summary>
        [Test]
        public void SwitchOn_OtherOfGroupOff([Values(1, 3)] int berserkerLevel)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SetKnownLevel(hero, Berserker, berserkerLevel);
            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(Effects(sim, hero).Single().Level, Is.EqualTo(berserkerLevel), "precondition");

            sim.SwitchToggle(hero, Guard, true);

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Guard, false) }));
            Assert.That(Effects(sim, hero).Select(effect => effect.EffectId), Is.EqualTo(new[] { new ContentId(GuardEffect) }), "one effect left");
            var stats = sim.EntityManager.GetComponentData<FinalStats>(hero).Value;
            Assert.That((stats.Attack, stats.Defense), Is.EqualTo((1020, 39000)), "−15% of 12, +30% of 300, in hundredths");
        }

        /// <summary>A toggle without a group excludes nothing.</summary>
        [Test]
        public void SwitchOn_NoGroup_BesideTheStance()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.SwitchToggle(hero, Berserker, true);

            sim.SwitchToggle(hero, BladeFocus, true);

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false), (BladeFocus, false) }));
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(2));
        }

        /// <summary>A second click of the same way changes nothing: the toggle stays as it was, asleep too.</summary>
        [Test]
        public void SwitchOnTwice_SwitchOffTwice_RepeatChangesNothing()
        {
            using var sim = ToggleWorld();
            var hero = HeroAsleep(sim);

            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, true) }), "still asleep");

            sim.SwitchToggle(hero, Berserker, false);
            sim.SwitchToggle(hero, Berserker, false);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        /// <summary>
        /// Two stances pressed within one tick: the one pressed last stays, whatever their ids and whichever request entity
        /// comes first.
        /// </summary>
        [Test]
        public void SameTick_LastPressWins([Values(Berserker, Guard)] string last, [Values] bool isReversed)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            string first = last == Berserker ? Guard : Berserker;
            var requests = new[] { Request(hero, first, true, 7), Request(hero, last, true, 8) };
            foreach (var request in isReversed ? requests.Reverse() : requests)
            {
                sim.Queue(request);
            }

            sim.Tick();

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (last, false) }));
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1));
        }

        /// <summary>The same through the sender the bar uses, which numbers the presses.</summary>
        [Test]
        public void SameTick_Sent_LastPressWins([Values(Berserker, Guard)] string last)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            var sender = new CharacterCommandSender(new SimRequestWriter(sim.World));

            sender.SwitchToggle(hero, new ContentId(last == Berserker ? Guard : Berserker), true);
            sender.SwitchToggle(hero, new ContentId(last), true);
            sim.Tick();

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (last, false) }));
        }

        /// <summary>
        /// A toggle on no slot could not be switched off by the player, so it goes off with its slot, awake or asleep, and
        /// its effect in the same tick.
        /// </summary>
        [Test]
        public void SlotCleared_SwitchedOff([Values] bool isAsleep)
        {
            using var sim = ToggleWorld();
            var hero = isAsleep ? HeroAsleep(sim) : HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, isAsleep) }), "precondition");

            sim.SetSkillBarSlot(hero, BerserkerSlot, null, null, false);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.Empty);
            AssertNothingWorks(sim, hero);
        }

        /// <summary>Something else put into its slot takes it off the bar too; the character's other toggle, still on it, works on.</summary>
        [Test]
        public void SlotOverwritten_SwitchedOff_OtherToggleKept([Values] bool isItem)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.SwitchToggle(hero, Berserker, true);
            sim.SwitchToggle(hero, BladeFocus, true);

            sim.SetSkillBarSlot(hero, BerserkerSlot, isItem ? null : "battle_cry", isItem ? "rage_potion" : null, true);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, false) }));
            Assert.That(Effects(sim, hero).Select(effect => effect.EffectId), Is.EqualTo(new[] { new ContentId(ToggleContent.BladeFocusEffect) }));
        }

        /// <summary>Each character's bar is checked, not only that of the tick's last request.</summary>
        [Test]
        public void SlotsClearedInOneTick_TwoCharacters_BothSwitchedOff()
        {
            using var sim = ToggleWorld();
            var heroes = new[] { KnowingHero(sim, "a"), KnowingHero(sim, "b") };
            foreach (var hero in heroes)
            {
                sim.SwitchToggle(hero, Berserker, true);
                Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }), "precondition");
            }

            foreach (var hero in heroes)
            {
                sim.Queue(new SetSkillBarSlotRequest { Character = hero, Slot = BerserkerSlot });
            }

            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, heroes[0]), Is.Empty);
            Assert.That(Toggles(sim, heroes[1]), Is.Empty);
        }

        /// <summary>
        /// In the hub, where a toggle has no effect, and while dead, when the switch itself is refused, its slot can be cleared
        /// too.
        /// </summary>
        [Test]
        public void SlotCleared_NotAUnit_SwitchedOff([Values] bool isDead)
        {
            using var sim = ToggleWorld();
            var hero = KnowingHero(sim, "a");
            sim.SwitchToggle(hero, Berserker, true);
            if (isDead)
            {
                sim.SendGroup(sim.CreateGroup(hero, sim.Hire("b", "warrior")), "arena");
                sim.RequestDamage(hero, 100000);
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: dead");
            }

            AssertOnWithoutEffect(sim, hero);

            sim.SetSkillBarSlot(hero, BerserkerSlot, null, null, false);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        /// <summary>A move to an empty slot, one request, and a swap with a filled one, also onto another page: it works on.</summary>
        [Test]
        public void SlotMovedOrSwapped_StaysOn([Values(0, 25)] int to, [Values] bool isSwap)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            var effect = Effects(sim, hero).Single();
            sim.SetSkillBarSlot(hero, to, null, isSwap ? "rage_potion" : null, false);

            if (isSwap)
            {
                sim.SwapSkillBarSlots(hero, BerserkerSlot, to);
            }
            else
            {
                sim.SetSkillBarSlot(hero, to, Berserker, null, false);
            }

            Assert.That(sim.RejectionReasons(), Is.Empty);
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            Assert.That((bar[to].SkillId, bar[BerserkerSlot].SkillId.IsNone), Is.EqualTo((new ContentId(Berserker), true)), "precondition: moved");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(Effects(sim, hero).Single(), Is.EqualTo(effect), "the same effect, not a new one");
        }

        /// <summary>
        /// Taken off its slot and put on another one in one tick, by two requests: it is on the bar at the tick's end, so it
        /// stays on, also when it was on no slot between the two (the lower slot is handled first).
        /// </summary>
        [Test]
        public void SlotClearedAndSetInOneTick_StaysOn([Values(0, 25)] int to)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);

            sim.Queue(new SetSkillBarSlotRequest { Character = hero, Slot = BerserkerSlot });
            sim.Queue(new SetSkillBarSlotRequest { Character = hero, Slot = to, SkillId = new ContentId(Berserker) });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1));
        }

        /// <summary>
        /// Only one on the bar can be switched on. A click can still come for one that has just left it, in the same tick:
        /// the bar's requests are handled first.
        /// </summary>
        [Test]
        public void SwitchOn_OffTheBar_Refused([Values] bool isSameTick)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Queue(new SetSkillBarSlotRequest { Character = hero, Slot = BerserkerSlot });
            if (!isSameTick)
            {
                sim.Tick();
            }

            sim.SwitchToggle(hero, Berserker, true);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The skill is not on the skill bar." }));
            Assert.That(Toggles(sim, hero), Is.Empty);
            AssertNothingWorks(sim, hero);
        }

        /// <summary>The switch stays as it is and the stance works on; after the stun the player switches it again.</summary>
        [Test]
        public void ToggleSwitchWhileStunned_Refused([Values] bool isOn)
        {
            using var sim = StunWorld();
            var hero = HeroInArena(sim);
            if (!isOn)
            {
                sim.SwitchToggle(hero, Berserker, true);
            }

            var before = Toggles(sim, hero);
            sim.LandEffect(hero, StunContent.Stunned);

            sim.SwitchToggle(hero, Berserker, isOn);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Stunned." }));
            Assert.That(Toggles(sim, hero), Is.EqualTo(before));
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(isOn ? 12 : 15), "as before the click");
            sim.Tick(StunContent.StunnedTicks);
            sim.SwitchToggle(hero, Berserker, isOn);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero).Length, Is.EqualTo(isOn ? 1 : 0));
        }

        /// <summary>Cleared or overwritten, the slot would switch the stance off.</summary>
        [Test]
        public void WorkingToggleOffBarWhileStunned_Refused([Values] bool isOverwritten)
        {
            using var sim = StunWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            sim.LandEffect(hero, StunContent.Stunned);
            string? skill = isOverwritten ? "battle_cry" : null;

            sim.SetSkillBarSlot(hero, BerserkerSlot, skill, null, false);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Stunned." }));
            Assert.That(sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[BerserkerSlot].SkillId, Is.EqualTo(new ContentId(Berserker)));
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
            sim.Tick(StunContent.StunnedTicks);
            sim.SetSkillBarSlot(hero, BerserkerSlot, skill, null, false);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        /// <summary>A working toggle that only moves stays on, and one that is off has nothing to lose.</summary>
        [Test]
        public void BarWhileStunned_OtherChanges_Done()
        {
            using var sim = StunWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            sim.LandEffect(hero, StunContent.Stunned);

            sim.SetSkillBarSlot(hero, 0, Berserker, null, false);
            Assert.That(sim.RejectionReasons(), Is.Empty, "moved");
            sim.SetSkillBarSlot(hero, GuardSlot, null, null, false);
            Assert.That(sim.RejectionReasons(), Is.Empty, "off, cleared");

            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            Assert.That((bar[0].SkillId, bar[BerserkerSlot].SkillId.IsNone, bar[GuardSlot].SkillId.IsNone), Is.EqualTo((new ContentId(Berserker), true, true)));
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
        }

        /// <summary>
        /// A known limit: requests are judged one by one, in the slots' order, so what comes into the stance's slot in the same tick
        /// that the stance moves out of it is refused; the stance moves and works on.
        /// </summary>
        [Test]
        public void SlotTakenAndToggleMovedInOneTick_Stunned_OnlyTheMoveIsDone()
        {
            using var sim = StunWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            sim.LandEffect(hero, StunContent.Stunned);
            const int To = 25;

            sim.Queue(new SetSkillBarSlotRequest { Character = hero, Slot = BerserkerSlot, SkillId = new ContentId("battle_cry") });
            sim.Queue(new SetSkillBarSlotRequest { Character = hero, Slot = To, SkillId = new ContentId(Berserker) });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Stunned." }));
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            Assert.That((bar[BerserkerSlot].SkillId.IsNone, bar[To].SkillId), Is.EqualTo((true, new ContentId(Berserker))));
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
        }

        [Test]
        public void Drain_HalfPointPerSecond()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            sim.SetMana(hero, 100);

            sim.Tick(Second);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((99, 50)), "one second");

            sim.Tick(9 * Second);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((95, 0)), "ten seconds");
        }

        [Test]
        public void Drain_OfTheKnownLevel()
        {
            var content = new ToggleContent().Create();
            content.Skills.Find(skill => skill.Key == Berserker).Raises[0].ManaDrain = 125;
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = HeroInArena(sim);
            sim.SetKnownLevel(hero, Berserker, 2);
            sim.SwitchToggle(hero, Berserker, true);
            sim.SetMana(hero, 100);

            sim.Tick(2 * Second);

            Assert.That(ManaOf(sim, hero), Is.EqualTo((97, 50)));
        }

        /// <summary>The last drain that can be paid whole is; the next takes nothing, and the toggle sleeps, still switched on.</summary>
        [Test]
        public void ManaOut_FallsAsleep_SwitchKept()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            sim.SetMana(hero, 0, 60);

            sim.Tick(Second);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, 10)), "paid once");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1));

            sim.Tick(Second);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, 10)), "nothing taken");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, true) }));
            AssertNothingWorks(sim, hero);
        }

        /// <summary>Two toggles pay in the order they were switched on: the first works on, the second sleeps.</summary>
        [Test]
        public void ManaForOne_FirstPays_SecondSleeps()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.SwitchToggle(hero, BladeFocus, true);
            sim.SwitchToggle(hero, Berserker, true);
            sim.SetMana(hero, 0, 70);

            sim.Tick(Second);

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, false), (Berserker, true) }));
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, 20)));
        }

        [Test]
        public void Asleep_WakesAtShare()
        {
            using var sim = ToggleWorld();
            var hero = HeroAsleep(sim);

            sim.SetMana(hero, 29, 99);
            sim.Tick();
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, true) }), "below 30% of 100");
            Assert.That(Effects(sim, hero), Is.Empty);

            sim.SetMana(hero, 30);
            sim.Tick();
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(Effects(sim, hero).Single().EffectId, Is.EqualTo(new ContentId(BerserkerEffect)), "in the tick it wakes");

            // Awake, it works on below the share.
            sim.Tick(3 * Second);
            Assert.That(ManaOf(sim, hero).Current, Is.LessThan(30));
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
        }

        /// <summary>The potion's mana comes after the tick's upkeep, so the toggle wakes on the next tick (Review Focus 1).</summary>
        [Test]
        public void Asleep_PotionOverWakeShare_Wakes()
        {
            using var sim = ToggleWorld();
            var hero = HeroAsleep(sim);
            sim.Give(hero, "mana_potion", 1);

            sim.OrderSkill(hero, "drink_mana", hero, "mana_potion");
            sim.Tick();
            Assert.That(ManaOf(sim, hero).Current, Is.EqualTo(40), "precondition: drunk, over the 30");
            sim.Tick();

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1));
        }

        [Test]
        public void Asleep_SwitchOff_StaysOff()
        {
            using var sim = ToggleWorld();
            var hero = HeroAsleep(sim);

            sim.SwitchToggle(hero, Berserker, false);
            sim.SetMana(hero, 100);
            sim.Tick(2 * Second);

            Assert.That(Toggles(sim, hero), Is.Empty);
            AssertNothingWorks(sim, hero);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((100, 0)), "nothing drained");
        }

        [Test]
        public void NoMana_SwitchOff_Works()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1), "precondition");
            sim.SetMana(hero, 0);

            sim.SwitchToggle(hero, Berserker, false);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.Empty);
            AssertNothingWorks(sim, hero);
        }

        /// <summary>
        /// Switching on is never refused for mana, but without one drain's worth the toggle goes on asleep: its effect never
        /// works, not even until the next drain, and nothing is taken.
        /// </summary>
        [TestCase(0)]
        [TestCase(ToggleContent.Drain - 1)]
        public void NoMana_SwitchOn_OnAsleep(int fraction)
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SetMana(hero, 0, fraction);

            sim.SwitchToggle(hero, Berserker, true);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertAsleepForASecond(sim, hero, Berserker);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, fraction)));
        }

        /// <summary>
        /// A toggle starts only with mana for its drain on top of the drains of those switched on before it, which pay first:
        /// two of different groups don't both start on one drain's mana, switched on in one tick or a tick apart.
        /// </summary>
        [Test]
        public void ManaForOneDrain_TwoSwitchedOn_SecondOnAsleep([Values] bool isSameTick)
        {
            using var sim = ToggleWorld();
            var hero = ReadyForTwo(sim, 2 * ToggleContent.Drain - 1);

            SwitchTwoOn(sim, hero, isSameTick);

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false), (BladeFocus, true) }));
            Assert.That(Effects(sim, hero).Select(effect => effect.EffectId), Is.EqualTo(new[] { new ContentId(BerserkerEffect) }));
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, 2 * ToggleContent.Drain - 1)), "nothing taken yet");
        }

        [Test]
        public void ManaForTwoDrains_TwoSwitchedOn_BothWork([Values] bool isSameTick)
        {
            using var sim = ToggleWorld();
            var hero = ReadyForTwo(sim, 2 * ToggleContent.Drain);

            SwitchTwoOn(sim, hero, isSameTick);
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(2));

            TickToSecond(sim);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, 0)), "both paid");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false), (BladeFocus, false) }));
        }

        /// <summary>An earlier toggle that sleeps pays nothing at the next drain, so a later one needs only its own drain's mana.</summary>
        [Test]
        public void ManaForOneDrain_EarlierAsleep_LaterWorks()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.SwitchToggle(hero, BladeFocus, true);
            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
            TickToSecond(sim);
            sim.SetMana(hero, 0, ToggleContent.Drain);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, true) }), "precondition: asleep without its sword");

            sim.SwitchToggle(hero, Berserker, true);

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, true), (Berserker, false) }));
            Assert.That(Effects(sim, hero).Select(effect => effect.EffectId), Is.EqualTo(new[] { new ContentId(BerserkerEffect) }));
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, ToggleContent.Drain)), "nothing taken yet");
        }

        /// <summary>In a drain's own tick the first one's drain is taken before the second is asked, and is not counted twice.</summary>
        [TestCase(2 * ToggleContent.Drain - 1, true)]
        [TestCase(2 * ToggleContent.Drain, false)]
        public void TwoSwitchedOnAtTheDrain_EachPaysOnce(int fraction, bool isSecondAsleep)
        {
            using var sim = ToggleWorld();
            var hero = ReadyForTwo(sim, 0);
            sim.Tick(Second - 1);
            sim.SetMana(hero, fraction / 100, fraction % 100);

            SwitchTwoOn(sim, hero, isSameTick: true);

            Assert.That(sim.CurrentTick % Second, Is.Zero, "precondition: a drain's tick");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false), (BladeFocus, isSecondAsleep) }));
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, isSecondAsleep ? ToggleContent.Drain - 1 : 0)));
        }

        /// <summary>Clicking the two stances in turn without mana, each switching the other off, never brings an effect.</summary>
        [Test]
        public void NoMana_StancesInTurn_NoneWorks()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SetMana(hero, 0);

            foreach (string stance in new[] { Berserker, Guard, Berserker, Guard })
            {
                sim.SwitchToggle(hero, stance, true);
                AssertAsleepForASecond(sim, hero, stance);
            }
        }

        /// <summary>
        /// One drain's mana starts a toggle, and between two drains switching on takes none of it: the next drain does, and
        /// the second it paid for is worked to its end with nothing left.
        /// </summary>
        [Test]
        public void ManaForOneDrain_SwitchOn_WorksForItsSecond()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            TickToSecond(sim);
            sim.SetMana(hero, 0, ToggleContent.Drain);

            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1));
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, ToggleContent.Drain)), "nothing taken yet");

            TickToSecond(sim);
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, 0)), "paid");
            sim.Tick(Second - 1);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }), "to the end of its second");
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1));

            sim.Tick();
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, true) }));
            AssertNothingWorks(sim, hero);
        }

        /// <summary>
        /// Switched on in the very tick of a drain, a toggle with exactly one drain's mana pays it at once and works for the
        /// second that follows, then sleeps: no second is free and none is lost.
        /// </summary>
        [Test]
        public void ManaForOneDrain_SwitchOnAtTheDrain_PaysAtOnce()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            TickToSecond(sim);
            sim.Tick(Second - 1);
            sim.SetMana(hero, 0, ToggleContent.Drain);

            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(sim.CurrentTick % Second, Is.Zero, "precondition: a drain's tick");
            Assert.That(ManaOf(sim, hero), Is.EqualTo((0, 0)), "paid at the switch");
            for (int i = 0; i < Second; i++)
            {
                Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }), $"after {i} ticks");
                Assert.That(Effects(sim, hero).Length, Is.EqualTo(1), $"after {i} ticks");
                sim.Tick();
            }

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, true) }), "the next drain finds nothing");
            AssertNothingWorks(sim, hero);
        }

        /// <summary>A wake share of 0% is met without mana, but waking needs one drain's mana as switching on does.</summary>
        [Test]
        public void Asleep_WakeShareZero_WakesOnlyWithADrainsMana()
        {
            using var sim = ToggleWorld();
            var rules = sim.GetSingleton<RegenRules>();
            rules.ToggleWakePercent = 0;
            sim.SetSingleton(rules);
            var hero = HeroAsleep(sim);

            AssertAsleepForASecond(sim, hero, Berserker);

            sim.SetMana(hero, 0, ToggleContent.Drain);
            sim.Tick();
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }));
            Assert.That(Effects(sim, hero).Length, Is.EqualTo(1));
        }

        /// <summary>A character whose class has no mana at all is at every share of its maximum, yet can't pay.</summary>
        [Test]
        public void NoMaxMana_NeverWorks()
        {
            var content = new ToggleContent().Create();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.BaseStats.MaxMana = 0;
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = HeroInArena(sim);
            Assert.That(Stats(sim, hero).MaxMana, Is.Zero, "precondition");

            sim.SwitchToggle(hero, Berserker, true);

            AssertAsleepForASecond(sim, hero, Berserker);
        }

        /// <summary>Recall and a disband after it take the effect with its modifiers and keep the switch (Review Focus 3).</summary>
        [Test]
        public void Recall_EffectGone_SwitchKept()
        {
            using var sim = ToggleWorld();
            var hero = KnowingHero(sim, "a");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15), "precondition");

            sim.Recall(group);
            AssertOnWithoutEffect(sim, hero);

            sim.Disband(group);
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(Entity.Null), "precondition: disbanded");
            AssertOnWithoutEffect(sim, hero);
        }

        [Test]
        public void Recall_WhileAsleep_ReadsAsOnInHub()
        {
            using var sim = ToggleWorld();
            var hero = HeroAsleep(sim);

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            AssertOnWithoutEffect(sim, hero);
        }

        [Test]
        public void Send_EffectBackFirstTick()
        {
            using var sim = ToggleWorld();
            var hero = KnowingHero(sim, "a");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            sim.SwitchToggle(hero, Berserker, true);
            sim.Recall(group);

            sim.SendGroup(group, "arena");

            Assert.That(Effects(sim, hero).Single().EffectId, Is.EqualTo(new ContentId(BerserkerEffect)));
            Assert.That((Stats(sim, hero).Attack, Stats(sim, hero).Defense), Is.EqualTo((15, 240)));
        }

        /// <summary>
        /// A dead character's toggle stays as it was, asleep too: one a skill raises sleeps on (ReviveTests). A Rejoin brings
        /// full mana and wakes it.
        /// </summary>
        [Test]
        public void Death_EffectGone_Rejoin_Back([Values] bool isAsleep)
        {
            using var sim = ToggleWorld();
            var hero = KnowingHero(sim, "a");
            var group = sim.CreateGroup(hero, sim.Hire("b", "warrior"));
            sim.SendGroup(group, "arena");
            sim.SwitchToggle(hero, Berserker, true);
            if (isAsleep)
            {
                PutToSleep(sim, hero);
            }

            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: dead");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, isAsleep) }));
            Assert.That(EffectPercents(sim, hero), Is.Empty, "no modifier left behind");
            Assert.That((Stats(sim, hero).Attack, Stats(sim, hero).Defense), Is.EqualTo((12, 300)));

            sim.Rejoin(group);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False, "precondition: back");
            Assert.That(Effects(sim, hero).Single().EffectId, Is.EqualTo(new ContentId(BerserkerEffect)), "its first tick back");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        /// <summary>In the hub no toggle sleeps, a dead member's neither.</summary>
        [Test]
        public void Recall_DeadWhileAsleep_ReadsAsOnInHub()
        {
            using var sim = ToggleWorld();
            var hero = HeroAsleep(sim);
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: dead");

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            AssertOnWithoutEffect(sim, hero);
        }

        [Test]
        public void Hub_SwitchOn_NoDrain()
        {
            using var sim = ToggleWorld();
            var hero = KnowingHero(sim, "a");

            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            sim.Tick(20 * Second);

            AssertOnWithoutEffect(sim, hero);
            Assert.That(sim.EntityManager.HasBuffer<ActiveEffect>(hero), Is.False, "no effect exists in the hub");

            sim.SwitchToggle(hero, Guard, true);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Guard, false) }), "the group counts in the hub too");
        }

        /// <summary>Autobattle fights beside a toggle on its bar, looped past the rules here, and never switches or uses it.</summary>
        [Test]
        public void Autobattle_NeverSwitches()
        {
            using var sim = new SimTestWorld(new ToggleContent().Create());
            var hero = HeroInArena(sim);
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            bar[0] = new SkillBarSlot { SkillId = new ContentId(Berserker), IsLooped = true };
            bar[1] = new SkillBarSlot { SkillId = new ContentId("battle_cry"), IsLooped = true };

            sim.Tick(5 * Second);

            Assert.That(Toggles(sim, hero), Is.Empty);
            Assert.That(Effects(sim, hero).Select(effect => effect.EffectId), Is.EqualTo(new[] { new ContentId("battle_cry_fx") }), "it used the next looped slot");
        }

        [Test]
        public void OnAutobattle_Unwatched_Switches()
        {
            using var sim = new SimTestWorld(new ToggleContent().Create());
            var hero = HeroInArena(sim);
            var watched = sim.CreateGroup(sim.Hire("b", "warrior"));
            sim.SendGroup(watched, "arena");
            sim.Observe(watched);
            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Auto), "precondition");

            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(Effects(sim, hero).Any(effect => effect.EffectId == new ContentId(BerserkerEffect)), Is.True);

            sim.SwitchToggle(hero, Berserker, false);
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        [Test]
        public void StacksWithBattleCry()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);

            sim.OrderSkill(hero, "battle_cry", hero);
            sim.Tick();

            Assert.That(Effects(sim, hero).Length, Is.EqualTo(2));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(1740), "12 with +25% and +20%, in hundredths");
        }

        [Test]
        public void Raise_WorkingToggle_StrongerAtOnce()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SetLevel(hero, 3);
            sim.Gold = 1000;
            sim.SwitchToggle(hero, Berserker, true);

            sim.Raise(hero, Berserker);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            var effect = Effects(sim, hero).Single();
            Assert.That((effect.Level, effect.PowerPercent, effect.RemainingTicks), Is.EqualTo((2, 120, ActiveEffect.Endless)));
            Assert.That(EffectPercents(sim, hero), Is.EqualTo(new[] { (StatType.Attack, 30), (StatType.Defense, -24) }), "120% of +25 and −20, once");
        }

        [Test]
        public void WeaponGone_Sleeps()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.SwitchToggle(hero, BladeFocus, true);
            Assert.That(Stats(sim, hero).MaxHp, Is.EqualTo(110), "precondition");

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
            Assert.That(sim.SeenItem(sim.EquipmentOf(hero), MainHand).IsNone, Is.True, "precondition: taken off");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, true) }), "in the tick the sword is gone, whatever the mana");
            Assert.That(Stats(sim, hero).MaxHp, Is.EqualTo(100));
            var mana = ManaOf(sim, hero);
            sim.Tick(2 * Second);
            Assert.That(ManaOf(sim, hero), Is.EqualTo(mana), "asleep, it drains nothing");
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, true) }));

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), MainHand);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, false) }), "the sword is back");
            Assert.That(Stats(sim, hero).MaxHp, Is.EqualTo(110));
        }

        [Test]
        public void Refusals_SayWhy()
        {
            using var sim = new SimTestWorld(new ToggleContent().Create(), decisions: false, ticks: 1);
            var hero = sim.Hire("a", "warrior");

            sim.SwitchToggle(sim.Stash, Berserker, true);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Only a character can switch skills." }));
            sim.SwitchToggle(hero, Berserker, true);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The skill is not known." }));
            sim.SwitchToggle(hero, "no_such_skill", true);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The skill is not known." }));
            sim.SwitchToggle(hero, "battle_cry", true);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "This skill can't be switched on." }));
            sim.SetKnownLevel(hero, BladeFocus, 1);
            sim.SwitchToggle(hero, BladeFocus, true);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The skill is not on the skill bar." }), "before its requirements");
            sim.PutOnBar(hero, BladeFocusSlot, BladeFocus);
            sim.SwitchToggle(hero, BladeFocus, true);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Requirements not met." }));

            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        /// <summary>Every character has a bar; one without is refused as any other entity that is no character, not an exception.</summary>
        [Test]
        public void NoSkillBar_Refused()
        {
            using var sim = ToggleWorld();
            var hero = KnowingHero(sim, "a");
            sim.EntityManager.RemoveComponent<SkillBarSlot>(hero);

            sim.SwitchToggle(hero, Berserker, true);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Only a character can switch skills." }));
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        [Test]
        public void Dead_Refused([Values] bool isOn)
        {
            using var sim = ToggleWorld();
            var dead = sim.CreateDeadMember();
            sim.SetKnownLevel(dead, Berserker, 1);

            sim.SwitchToggle(dead, Berserker, isOn);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Character is dead." }));
            Assert.That(Toggles(sim, dead), Is.Empty);
        }

        /// <summary>Requirements refuse only switching on: a toggle whose weapon is gone is switched off as any other.</summary>
        [Test]
        public void RequirementsNotMet_SwitchOff_Works()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.SwitchToggle(hero, BladeFocus, true);
            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (BladeFocus, true) }), "precondition: asleep");

            sim.SwitchToggle(hero, BladeFocus, false);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        /// <summary>
        /// A refused or repeated switch, a bar change that leaves the toggle on the bar and the upkeep of a toggle that works on
        /// only read the toggles.
        /// </summary>
        [Test]
        public void Refused_AndSteady_MoveNoChangeVersion()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            sim.Tick();
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }), "precondition: on");
            uint toggles = sim.ChangeVersionOf<ActiveToggle>(hero);
            uint skills = sim.ChangeVersionOf<KnownSkill>(hero);

            sim.SwitchToggle(hero, "battle_cry", true);
            sim.SwitchToggle(hero, Berserker, true);
            sim.SetSkillBarSlot(hero, 1, null, "rage_potion", true);
            sim.SetSkillBarSlot(hero, 2, Berserker, null, false);
            sim.Tick(2 * Second);

            Assert.That(sim.ChangeVersionOf<ActiveToggle>(hero), Is.EqualTo(toggles));
            Assert.That(sim.ChangeVersionOf<KnownSkill>(hero), Is.EqualTo(skills));
        }

        /// <summary>A toggle that sleeps on writes nothing, the drain's ticks included.</summary>
        [Test]
        public void Asleep_Steady_MovesNoChangeVersion()
        {
            using var sim = ToggleWorld();
            var hero = HeroAsleep(sim);
            var before = SteadyVersions(sim, hero);

            sim.Tick(2 * Second);

            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, true) }), "precondition: still asleep");
            Assert.That(SteadyVersions(sim, hero), Is.EqualTo(before));
        }

        /// <summary>A working toggle writes the mana only when it pays: between two drains nothing moves.</summary>
        [Test]
        public void Working_BetweenDrains_MovesNoChangeVersion()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            TickToSecond(sim);
            var before = SteadyVersions(sim, hero);

            sim.Tick(Second - 1);
            Assert.That(SteadyVersions(sim, hero), Is.EqualTo(before));

            sim.Tick();
            Assert.That(SteadyVersions(sim, hero).Mana, Is.Not.EqualTo(before.Mana), "the drain writes it");
        }

        /// <summary>A toggle is switched, never used: the swing start refuses it.</summary>
        [Test]
        public void Used_Refused()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);

            sim.OrderSkill(hero, Berserker, hero);
            sim.Tick(2);

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.IsToggle));
            Assert.That(Effects(sim, hero), Is.Empty);
        }

        [Test]
        public void SlotUse_RefusedAsUnusable()
        {
            using var sim = ToggleWorld();
            var hero = HeroInArena(sim);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetSkillBarSlot(hero, 1, Berserker, null, false);

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = new ContentId(Berserker) });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "This slot can't be used." }));
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).UseSkillId.IsNone, Is.True, "nothing waits");
        }

        [Test]
        public void Bar_LoopedToggle_Refused_UnloopedHeld()
        {
            using var sim = ToggleWorld();
            var hero = KnowingHero(sim, "a");

            sim.SetSkillBarSlot(hero, 1, Berserker, null, true);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "A toggle can't be looped." }));
            Assert.That(sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[1], Is.EqualTo(default(SkillBarSlot)));

            sim.SetSkillBarSlot(hero, 1, Berserker, null, false);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[1], Is.EqualTo(new SkillBarSlot { SkillId = new ContentId(Berserker) }));
        }

        [Test]
        public void Hire_StartingToggle_OffAndUnlooped()
        {
            using var sim = new SimTestWorld(new ToggleContent().CreateWithStartingToggle());

            var hero = sim.Hire("a", "warrior");

            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            Assert.That((bar[0].SkillId, bar[0].IsLooped), Is.EqualTo((new ContentId("battle_cry"), true)));
            Assert.That((bar[1].SkillId, bar[1].IsLooped), Is.EqualTo((new ContentId(Berserker), false)));
            Assert.That(Toggles(sim, hero), Is.Empty);
        }

        private SimTestWorld ToggleWorld()
        {
            return new SimTestWorld(new ToggleContent().Create(), decisions: false);
        }

        private SimTestWorld StunWorld()
        {
            return new SimTestWorld(new StunContent().Add(new ToggleContent().Create()), decisions: false);
        }

        /// <summary>A warrior in the hub that knows the three toggles and has them on its bar, all off.</summary>
        private Entity KnowingHero(SimTestWorld sim, string name)
        {
            var hero = sim.Hire(name, "warrior");
            foreach (var (key, slot) in new[] { (Berserker, BerserkerSlot), (Guard, GuardSlot), (BladeFocus, BladeFocusSlot) })
            {
                sim.SetKnownLevel(hero, key, 1);
                sim.PutOnBar(hero, slot, key);
            }

            return hero;
        }

        private Entity HeroInArena(SimTestWorld sim)
        {
            var hero = KnowingHero(sim, "a");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.True, "precondition: in the arena");
            return hero;
        }

        /// <summary>A hero in the arena with no mana and the berserker stance switched on, asleep.</summary>
        private Entity HeroAsleep(SimTestWorld sim)
        {
            var hero = HeroInArena(sim);
            sim.SwitchToggle(hero, Berserker, true);
            PutToSleep(sim, hero);
            return hero;
        }

        private void PutToSleep(SimTestWorld sim, Entity hero)
        {
            sim.SetMana(hero, 0);
            sim.Tick(Second);
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, true) }), "precondition: asleep");
        }

        /// <summary>
        /// A hero in the arena, with the sword blade focus needs, right after a drain's tick and with the given hundredths of
        /// mana.
        /// </summary>
        private Entity ReadyForTwo(SimTestWorld sim, int hundredths)
        {
            var hero = HeroInArena(sim);
            sim.Equip(hero, "rusty_sword", MainHand);
            TickToSecond(sim);
            sim.SetMana(hero, hundredths / 100, hundredths % 100);
            return hero;
        }

        /// <summary>Switches the berserker stance on, then blade focus, which has no group.</summary>
        private void SwitchTwoOn(SimTestWorld sim, Entity hero, bool isSameTick)
        {
            sim.Queue(Request(hero, Berserker, true, 1));
            if (!isSameTick)
            {
                sim.Tick();
            }

            sim.Queue(Request(hero, BladeFocus, true, 2));
            sim.Tick();
        }

        /// <summary>Ticks up to and through the next drain.</summary>
        private void TickToSecond(SimTestWorld sim)
        {
            sim.Tick((int)(Second - sim.CurrentTick % Second));
        }

        /// <summary>The toggle is the only one on, asleep and without any effect, now and after each tick of the next second.</summary>
        private void AssertAsleepForASecond(SimTestWorld sim, Entity hero, string toggle)
        {
            for (int i = 0; i <= Second; i++)
            {
                Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (toggle, true) }), $"after {i} ticks");
                AssertNothingWorks(sim, hero);
                sim.Tick();
            }
        }

        /// <summary>The change versions of what the upkeep of a toggle writes.</summary>
        private (uint Toggles, uint Mana) SteadyVersions(SimTestWorld sim, Entity hero)
        {
            sim.EntityManager.CompleteDependencyBeforeRO<Mana>();
            var mana = sim.EntityManager.GetComponentTypeHandle<Mana>(true);
            return (sim.ChangeVersionOf<ActiveToggle>(hero), sim.EntityManager.GetChunk(hero).GetChangeVersion(ref mana));
        }

        private SwitchToggleRequest Request(Entity hero, string skillKey, bool isOn, ulong pressNumber)
        {
            return new SwitchToggleRequest { Character = hero, SkillId = new ContentId(skillKey), IsOn = isOn, PressNumber = pressNumber };
        }

        /// <summary>The switched-on toggles in their order, by key, and whether each sleeps.</summary>
        private (string Skill, bool IsAsleep)[] Toggles(SimTestWorld sim, Entity hero)
        {
            var keys = new[] { Berserker, Guard, BladeFocus };
            return sim.EntityManager.GetBuffer<ActiveToggle>(hero, true).AsNativeArray().ToArray().Select(toggle => (keys.Single(key => new ContentId(key) == toggle.SkillId), toggle.IsAsleep)).ToArray();
        }

        private ActiveEffect[] Effects(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(hero, true).AsNativeArray().ToArray();
        }

        private StatBlock Stats(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.StatsInPoints(hero);
        }

        private (int Current, int Fraction) ManaOf(SimTestWorld sim, Entity hero)
        {
            var mana = sim.EntityManager.GetComponentData<Mana>(hero);
            return (mana.Current, mana.Fraction);
        }

        /// <summary>The percent parts of the modifiers effects added.</summary>
        private (StatType Stat, int Percent)[] EffectPercents(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetBuffer<StatModifier>(hero, true).AsNativeArray().ToArray().Where(modifier => !modifier.SourceEffectId.IsNone).Select(modifier => (modifier.Stat, modifier.Percent)).ToArray();
        }

        private void AssertNothingWorks(SimTestWorld sim, Entity hero)
        {
            Assert.That(Effects(sim, hero), Is.Empty);
            Assert.That(EffectPercents(sim, hero), Is.Empty, "no modifier left behind");
            Assert.That((Stats(sim, hero).Attack, Stats(sim, hero).Defense), Is.EqualTo((12, 300)), "in the same tick");
        }

        /// <summary>No unit (in the hub, or dead): the berserker stance reads as on, awake, and gives nothing.</summary>
        private void AssertOnWithoutEffect(SimTestWorld sim, Entity hero)
        {
            Assert.That(Toggles(sim, hero), Is.EqualTo(new[] { (Berserker, false) }), "the switch is kept and reads as on");
            Assert.That(EffectPercents(sim, hero), Is.Empty, "no modifier left behind");
            Assert.That((Stats(sim, hero).Attack, Stats(sim, hero).Defense), Is.EqualTo((12, 300)));
        }
    }
}
