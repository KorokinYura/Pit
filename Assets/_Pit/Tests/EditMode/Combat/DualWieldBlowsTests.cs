using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// The basic attack with a weapon in each hand is two blows. slash here has 4 ticks to its impact and a cooldown of 10, so a
    /// pair's first blow lands 5 ticks after the start, its second 3 later, and the next attack comes 12 after the start. The rats
    /// have a defense that lets the whole attack through and stand still; amounts are in hundredths.
    /// </summary>
    public sealed class DualWieldBlowsTests : AreaHitFixture
    {
        private const string Slash = "slash";
        private const string ManaPotion = "mana_potion";
        private const string Poison = "poison";
        private const string Stunned = StunContent.Stunned;
        /// <summary>20 attack.</summary>
        private const string Strong = "long_sword";
        /// <summary>5 attack.</summary>
        private const string Weak = "rusty_sword";
        /// <summary>20 attack, as the strong one.</summary>
        private const string Equal = "iron_sword";
        private const string Shield = "wooden_shield";
        /// <summary>A small seed's first rolls are near 0: they would succeed.</summary>
        private const uint FailingSeed = 0x9E3779B9;
        private const int MainHand = 0;
        private const int OffHand = 1;
        private const int FirstBlow = 5;
        private const int Interval = 3;
        private const int Cooldown = 12;

        [TestCase(Strong, Equal, 1500, 1500)]
        [TestCase(Strong, Weak, 2100, 525)]
        [TestCase(Weak, Strong, 525, 2100)]
        public void TwoBlows_ShareThePairsAttack(string mainHand, string offHand, int first, int second)
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, mainHand, offHand);
            var rat = Rats(sim, At(0f, 0.9f)).Single();

            Use(sim, hero, Slash, rat);
            uint start = sim.CurrentTick;

            Assert.That(ReadyTick(sim, hero), Is.EqualTo(start + Cooldown));
            Assert.That(Blows(sim, Cooldown), Is.EqualTo(new[] { (start + FirstBlow, first), (start + FirstBlow + Interval, second) }));
            Assert.That(IsSwinging(sim, hero), Is.False);
        }

        [TestCase(Strong, null)]
        [TestCase(null, Strong)]
        [TestCase(Strong, Shield)]
        public void OneWeapon_OneBlowInFull(string? mainHand, string? offHand)
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, mainHand, offHand);
            var rat = Rats(sim, At(0f, 0.9f)).Single();

            Use(sim, hero, Slash, rat);
            uint start = sim.CurrentTick;

            Assert.That(ReadyTick(sim, hero), Is.EqualTo(start + 10));
            Assert.That(Blows(sim, Cooldown), Is.EqualTo(new[] { (start + 4, 2000) }));
        }

        /// <summary>
        /// Attack speed shortens the time to both blows and the cooldown in whole ticks, and the pair lengthens each once: at 200%
        /// 2, 1 and 5 ticks become 2, 1 and 6.
        /// </summary>
        [TestCase(-50, 10, 7, 25)]
        [TestCase(50, 2, 2, 7)]
        [TestCase(100, 2, 1, 6)]
        [TestCase(150, 1, 1, 5)]
        public void AttackSpeed_ShortensBothBlowsAndTheCooldown(int speed, int firstBlow, int interval, int cooldown)
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, Strong, Equal);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            sim.AddModifier(hero, StatType.AttackSpeed, speed);

            Use(sim, hero, Slash, rat);
            uint start = sim.CurrentTick;

            Assert.That(ReadyTick(sim, hero), Is.EqualTo(start + cooldown));
            Assert.That(Blows(sim, cooldown).Select(blow => blow.Tick), Is.EqualTo(new[] { start + firstBlow, start + firstBlow + interval }));
        }

        [Test]
        public void EachBlow_RollsItsSpreadAndCrit()
        {
            var content = PairContent();
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.BaseStats.BasicCritChance, warrior.BaseStats.BasicCritPower) = (500, 200);
            using var sim = NewSim(content);
            var rules = sim.GetSingleton<CombatRules>();
            rules.DamageSpreadPercent = 50;
            sim.SetSingleton(rules);
            var hero = Fighter(sim, Strong, Equal);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            var uses = new List<(HitEvent First, HitEvent Second)>();
            for (int i = 0; i < 12; i++)
            {
                Use(sim, hero, Slash, rat);
                sim.Tick(FirstBlow);
                var first = Hits(sim).Single();
                sim.Tick(Interval);
                uses.Add((first, Hits(sim).Single()));
                sim.Tick(Cooldown);
            }

            Assert.That(uses.Any(use => use.First.IsCritical != use.Second.IsCritical), Is.True, "a crit of its own");
            Assert.That(uses.Any(use => use.First.IsCritical == use.Second.IsCritical && use.First.Amount != use.Second.Amount), Is.True, "a spread of its own");
        }

        [Test]
        public void EachBlow_RollsItsEffectChance()
        {
            var content = PairContent();
            (Skill(content, Slash).Effect, Skill(content, Slash).EffectChancePermille) = (Poison, 500);
            using var sim = NewSim(content);
            var hero = Fighter(sim, Strong, Equal);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            var landed = new List<(bool First, bool Second)>();
            for (int i = 0; i < 16; i++)
            {
                Use(sim, hero, Slash, rat);
                sim.Tick(FirstBlow);
                bool first = TakePoison(sim, rat);
                sim.Tick(Interval);
                landed.Add((first, TakePoison(sim, rat)));
                sim.Tick(Cooldown);
            }

            Assert.That(landed, Has.Member((true, false)).And.Member((false, true)));
        }

        [Test]
        public void FirstBlowKills_SecondLost()
        {
            var content = PairContent();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 15;
            using var sim = NewSim(content);
            var hero = Fighter(sim, Strong, Equal);
            var rats = Rats(sim, At(0f, 0.9f), At(90f, 0.9f));

            Use(sim, hero, Slash, rats[0]);
            uint start = sim.CurrentTick;

            Assert.That(Blows(sim, Cooldown), Is.EqualTo(new[] { (start + FirstBlow, 1500) }), "it doesn't turn to the other");
            Assert.That(sim.EntityManager.Exists(rats[0]), Is.False, "precondition: dead");
            Assert.That(IsSwinging(sim, hero), Is.False);
        }

        [Test]
        public void TargetLeavesBetweenBlows_SecondLost()
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, Strong, Equal);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            UseToFirstBlow(sim, hero, rat);

            sim.Teleport(rat, At(0f, 3f));

            Assert.That(Blows(sim, Cooldown), Is.Empty);
            Assert.That(IsSwinging(sim, hero), Is.False);
        }

        /// <summary>From the pair's whole attack, and neither its time to the impact nor its cooldown is the pair's.</summary>
        [Test]
        public void Skill_OneBlowOfTheWholeAttack()
        {
            var content = PairContent();
            Skill(content, AreaContent.Spin).ImpactTicks = 4;
            using var sim = NewSim(content);
            var hero = Fighter(sim, Strong, Equal);
            var rat = Rats(sim, At(0f, 0.9f)).Single();

            Use(sim, hero, AreaContent.Spin, rat);
            uint start = sim.CurrentTick;

            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).IsDual, Is.False);
            Assert.That(ReadyTick(sim, hero, AreaContent.Spin), Is.EqualTo(start + 10));
            Assert.That(Blows(sim, Cooldown), Is.EqualTo(new[] { (start + 4, 3000) }));
        }

        /// <summary>A shot, here a skill's, is one arrow of the whole attack.</summary>
        [Test]
        public void Shot_OneArrowOfTheWholeAttack()
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, Strong, Equal);
            var rat = Rats(sim, At(0f, 3f)).Single();

            Use(sim, hero, ShootContent.Shoot, rat);

            Assert.That(Blows(sim, 20).Select(blow => blow.Amount), Is.EqualTo(new[] { 3000 }));
        }

        [Test]
        public void EnemysAttack_OneBlow()
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, Strong, Equal);
            var rat = Rats(sim, At(0f, 0.9f)).Single();

            Use(sim, rat, "bite", hero);
            Assert.That(Hits(sim), Has.Length.EqualTo(1), "it lands in the tick of its start");

            Assert.That((IsSwinging(sim, rat), Blows(sim, Cooldown).Length), Is.EqualTo((false, 0)));
        }

        /// <summary>
        /// The second blow is struck whatever the hands hold then, with the part of the attack its hand had at the start: a half of
        /// the 20 left, of the 12 of bare hands or of the new pair's 26.25; a fifth, or four fifths, after 20 and 5. So the two swapped
        /// strike 21 and 5.25 as if they had stayed.
        /// </summary>
        [TestCase(Strong, Equal, null, Equal, 1000)]
        [TestCase(Strong, Equal, Strong, null, 1000)]
        [TestCase(Strong, Equal, Strong, Shield, 1000)]
        [TestCase(Strong, Equal, null, null, 600)]
        [TestCase(Strong, Equal, Strong, Weak, 1312)]
        [TestCase(Strong, Weak, Weak, Strong, 525)]
        [TestCase(Weak, Strong, Strong, Weak, 2100)]
        [TestCase(Strong, Weak, Strong, null, 400)]
        [TestCase(Weak, Strong, null, Strong, 1600)]
        public void HandsChangeBetweenBlows_SecondKeepsItsHandsPart(string mainHand, string offHand, string? mainAfter, string? offAfter, int second)
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, mainHand, offHand);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            uint landed = UseToFirstBlow(sim, hero, rat);

            Hold(sim, hero, mainAfter, offAfter);

            Assert.That(Blows(sim, Cooldown), Is.EqualTo(new[] { (landed + Interval, second) }));
        }

        /// <summary>A failed scroll destroys either weapon between the blows: the second deals its half of the one left.</summary>
        [TestCase(MainHand)]
        [TestCase(OffHand)]
        public void WeaponDestroyedBetweenBlows_SecondKeepsItsHandsPart(int hand)
        {
            using var sim = new SimTestWorld(PairContent(), FailingSeed, decisions: false);
            var chances = new EnhancementRules();
            chances.SuccessChancePermille.Add(1);
            sim.SetSingleton(chances);
            var hero = Fighter(sim, Strong, Equal);
            sim.Give(hero, "weapon_scroll", 1);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            uint landed = UseToFirstBlow(sim, hero, rat);

            sim.Enhance(sim.EquipmentOf(hero), hand, sim.InventoryOf(hero), 0);
            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(hero)[hand].ItemId.IsNone, Is.True, "precondition: destroyed");
            Assert.That(sim.CurrentTick, Is.LessThan(landed + Interval), "precondition: between the blows");
            Assert.That(Blows(sim, Cooldown), Is.EqualTo(new[] { (landed + Interval, 1000) }));
        }

        /// <summary>Begun with one weapon it stays one blow, of all that the hands hold by then.</summary>
        [Test]
        public void SecondWeaponTakenMidSwing_StillOneBlow()
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, Strong, null);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, hero, Slash, rat);
            uint start = sim.CurrentTick;

            Hold(sim, hero, Strong, Equal);

            Assert.That(Blows(sim, Cooldown), Is.EqualTo(new[] { (start + 4, 3000) }));
        }

        [TestCase("move")]
        [TestCase("stun")]
        [TestCase("push")]
        public void BrokenOffBetweenBlows_SecondLost_CooldownSpent(string breaker)
        {
            using var sim = NewSim(PairContent());
            var hero = Fighter(sim, Strong, Equal);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.SetControlMode(hero, ControlMode.Manual);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            UseToFirstBlow(sim, hero, rat);
            uint ready = ReadyTick(sim, hero);

            switch (breaker)
            {
                case "move":
                    sim.OrderManualMove(hero, At(180f, 0.1f));
                    break;
                case "stun":
                    sim.LandEffect(hero, Stunned);
                    break;
                default:
                    sim.Queue(new PushRequest { Target = hero, Source = rat, Direction = new float2(-1f, 0f), Distance = 0.1f });
                    sim.Tick();
                    break;
            }

            Assert.That(IsSwinging(sim, hero), Is.False);
            Assert.That(Blows(sim, Interval), Is.Empty);
            Assert.That(ReadyTick(sim, hero), Is.EqualTo(ready));
        }

        [Test]
        public void AttackOrderBetweenBlows_WaitsForTheSecond()
        {
            using var sim = new SimTestWorld(PairContent(), enemyDecisions: false);
            var hero = Fighter(sim, Strong, Equal);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            var rats = Rats(sim, At(0f, 0.9f), At(90f, 0.9f));
            UseToFirstBlow(sim, hero, rats[0]);

            sim.OrderManualAttack(hero, rats[1]);
            sim.Tick(Interval - 1);

            Assert.That(Hits(sim).Select(hit => hit.Target), Is.EqualTo(new[] { rats[0] }), "the second blow, at the first target");
            sim.Tick(2 * Cooldown);
            Assert.That(Lost(sim, rats[1]), Is.GreaterThan(0), "then the ordered one");
        }

        /// <summary>A potion and a skill that autobattle wants between the blows are used right after the second.</summary>
        [Test]
        public void Autobattle_PotionAndSkill_WaitForTheSecondBlow()
        {
            using var sim = new SimTestWorld(PairContent(), enemyDecisions: false);
            var hero = Fighter(sim, Strong, Equal);
            sim.Give(hero, ManaPotion, 1);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            for (int i = 0; i < 20 && !(IsSwinging(sim, hero) && sim.EntityManager.GetComponentData<Swing>(hero).HitIndex == 1); i++)
            {
                sim.Tick();
            }

            Assert.That((IsSwinging(sim, hero), Hits(sim).Length), Is.EqualTo((true, 1)), "precondition: autobattle struck the first blow");
            sim.PutOnBar(hero, 0, itemKey: ManaPotion, isLooped: true);
            sim.PutOnBar(hero, 1, skillKey: AreaContent.Spin, isLooped: true);
            sim.SetMana(hero, 1);

            for (int i = 1; i <= Interval; i++)
            {
                sim.Tick();
                Assert.That((sim.CountOf(hero, ManaPotion), IsCoolingDown(sim, hero, AreaContent.Spin)), Is.EqualTo((1, false)), $"{i} ticks after the first blow");
                Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used), "nothing was even tried");
            }

            Assert.That(Hits(sim).Single().Target, Is.EqualTo(rat), "the second blow");
            sim.Tick(4);
            Assert.That((sim.CountOf(hero, ManaPotion), IsCoolingDown(sim, hero, AreaContent.Spin)), Is.EqualTo((0, true)));
        }

        /// <summary>
        /// The promise in the damage itself, with the weakest second weapon there can be, a passive's flat attack and a stance's percent:
        /// what a use deals for the ticks of its cooldown is not below the strong weapon alone.
        /// </summary>
        [TestCase(0, 0, 100)]
        [TestCase(7, 30, 100)]
        [TestCase(7, 30, 350)]
        [TestCase(-3, -40, 230)]
        public void WeakestSecondWeapon_DamageASecondNotBelowTheStrongAlone(int flat, int percent, int defense)
        {
            long alone = DamageOfOneUse(null, flat, percent, defense);
            long pair = DamageOfOneUse(Weak, flat, percent, defense, weakAttack: 1);

            Assert.That(alone, Is.GreaterThan(StatRules.Point), "precondition: more than the least damage");
            Assert.That(pair * 10, Is.GreaterThanOrEqualTo(alone * Cooldown));
        }

        private long DamageOfOneUse(string? offHand, int flat, int percent, int defense, int weakAttack = 5)
        {
            var content = PairContent();
            SetAttack(content, Weak, weakAttack);
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.Defense = defense;
            using var sim = NewSim(content);
            var hero = Fighter(sim, Strong, offHand);
            sim.EntityManager.GetBuffer<StatModifier>(hero).Add(new StatModifier { Stat = StatType.Attack, Flat = flat, Percent = percent });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(hero, true);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, hero, Slash, rat);
            return Blows(sim, Cooldown).Sum(blow => (long)blow.Amount);
        }

        private ContentDefinitions PairContent()
        {
            var content = new StunContent().Add(new ShootContent().Add(AreaSkills()));
            Skill(content, Slash).ImpactTicks = 4;
            SetAttack(content, Strong, 20);
            SetAttack(content, Equal, 20);
            SetAttack(content, Weak, 5);
            return content;
        }

        private void SetAttack(ContentDefinitions content, string item, int attack)
        {
            var modifiers = content.Items.Find(definition => definition.Key == item).Modifiers;
            modifiers[modifiers.FindIndex(modifier => modifier.Stat == StatType.Attack)] = new StatModifier { Stat = StatType.Attack, Flat = attack };
        }

        private Entity Fighter(SimTestWorld sim, string? mainHand, string? offHand)
        {
            var hero = Hero(sim);
            Hold(sim, hero, mainHand, offHand);
            sim.Tick();
            return hero;
        }

        /// <summary>Puts these into the hands, null for nothing; it counts from the end of the next tick.</summary>
        private void Hold(SimTestWorld sim, Entity hero, string? mainHand, string? offHand)
        {
            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            (equipment[MainHand], equipment[OffHand]) = (new EquipmentSlot { Kind = equipment[MainHand].Kind }, new EquipmentSlot { Kind = equipment[OffHand].Kind });
            if (mainHand != null)
            {
                sim.Equip(hero, mainHand, MainHand);
            }

            if (offHand != null)
            {
                sim.Equip(hero, offHand, OffHand);
            }

            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
        }

        /// <summary>Starts slash and runs to the tick its first blow lands in, which it returns.</summary>
        private uint UseToFirstBlow(SimTestWorld sim, Entity hero, Entity rat)
        {
            Use(sim, hero, Slash, rat);
            for (int i = 0; i < FirstBlow; i++)
            {
                Assert.That(Hits(sim), Is.Empty, "precondition: before the first blow");
                sim.Tick();
            }

            Assert.That((Hits(sim).Length, IsSwinging(sim, hero)), Is.EqualTo((1, true)), "precondition: between the blows");
            return sim.CurrentTick;
        }

        /// <summary>Every hit of the next ticks, damage over time apart.</summary>
        private (uint Tick, int Amount)[] Blows(SimTestWorld sim, int ticks)
        {
            var blows = new List<(uint, int)>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                blows.AddRange(Hits(sim).Where(hit => !hit.IsOverTime).Select(hit => (sim.CurrentTick, hit.Amount)));
            }

            return blows.ToArray();
        }

        /// <summary>Whether the unit is poisoned; it no longer is afterwards.</summary>
        private bool TakePoison(SimTestWorld sim, Entity unit)
        {
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(unit);
            bool isPoisoned = effects.Length > 0;
            effects.Clear();
            return isPoisoned;
        }

        private bool IsSwinging(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit);
        }

        private uint ReadyTick(SimTestWorld sim, Entity unit, string skill = Slash)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(unit).AsNativeArray().ToArray().Single(cooldown => cooldown.SkillId == new ContentId(skill)).ReadyTick;
        }
    }
}
