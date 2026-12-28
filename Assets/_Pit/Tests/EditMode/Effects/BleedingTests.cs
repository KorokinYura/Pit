using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Effects
{
    /// <summary>
    /// Damage over time from its source's attack (Plan 07 M1), on BleedingContent: warriors with bows shoot rats two tiles away
    /// in the arena, and each arrow leaves its target bleeding for six hits, a second apart, of what it was worth when it left.
    /// </summary>
    public sealed class BleedingTests : ControlFixture
    {
        private const string Shoot = ShootContent.Shoot;
        private const string Bleeding = BleedingContent.Bleeding;
        private const string Poison = "poison";
        /// <summary>40% of 15 attack, a warrior's with the light bow; in hundredths of a point, as every damage here.</summary>
        private const int LightDamage = 600;
        /// <summary>40% of 25 attack, a warrior's with the heavy bow.</summary>
        private const int HeavyDamage = 1000;
        /// <summary>Longer than a bleeding, so that one more hit would show.</summary>
        private const int WholeTicks = BleedingContent.BleedingTicks + 15;

        [Test]
        public void Hits_FortyPercentOfAttack_EverySecond_SixTimes()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();

            LandShot(sim, archer, rat);
            var hits = HitsOverTime(sim, WholeTicks);

            Assert.That(hits.Select(hit => (hit.Target, hit.Source, hit.EffectId, hit.Amount)), Is.EqualTo(Enumerable.Repeat((rat, archer, new ContentId(Bleeding), LightDamage), 6)));
            Assert.That(hits.Zip(hits.Skip(1), (one, next) => next.Tick - one.Tick), Is.All.EqualTo(10u), "a second apart");
            Assert.That(EffectsOn(sim, rat), Is.Empty, "it ran out");
        }

        [Test]
        public void IgnoresDefense()
        {
            var content = Bleeds();
            var rats = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rats.Stats.Defense, rats.Stats.MagicDefense) = (1000, 1000);
            using var sim = NewSim(content);
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();

            LandShot(sim, archer, rat);
            Assert.That(Hits(sim).Single().Amount, Is.EqualTo(150), "precondition: a tenth of the arrow's own hit gets through");

            Assert.That(HitsOverTime(sim, 10).Single().Amount, Is.EqualTo(LightDamage));
        }

        /// <summary>40% of 15 is 6, and 120% of that 7.2.</summary>
        [Test]
        public void Level3_StrongerByPower()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            sim.SetKnownLevel(archer, Shoot, 3);
            var rat = Rats(sim, At(0f, 2f)).Single();

            LandShot(sim, archer, rat);

            Assert.That(EffectOn(sim, rat, Bleeding).PowerPercent, Is.EqualTo(120), "precondition");
            Assert.That(HitsOverTime(sim, 10).Single().Amount, Is.EqualTo(720));
        }

        [Test]
        public void SourceSwapsBow_SameDamage()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandShot(sim, archer, rat);

            Hold(sim, archer, BleedingContent.HeavyBow);
            sim.Tick();
            Assert.That(AttackOf(sim, archer), Is.EqualTo(25), "precondition: it hits harder now");

            Assert.That(HitsOverTime(sim, 30).Select(hit => hit.Amount), Is.EqualTo(new[] { LightDamage, LightDamage, LightDamage }));
        }

        /// <summary>The arrow carries the attack it left with to the bleeding it lands, whatever its archer holds by then.</summary>
        [Test]
        public void BowSwappedInFlight_DamageOfTheBowItLeft()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 4f)).Single();
            Use(sim, archer, Shoot, rat);

            Hold(sim, archer, BleedingContent.HeavyBow);
            sim.Tick();
            Assert.That((AttackOf(sim, archer), sim.Projectiles().Count()), Is.EqualTo((25, 1)), "precondition: the arrow is still in the air");
            TickUntilBleeds(sim, archer, rat);

            Assert.That(EffectOn(sim, rat, Bleeding).HitDamage, Is.EqualTo(LightDamage));
        }

        /// <summary>40% of 15 physical attack and 50% of 40 magic attack, each percent of its own.</summary>
        [Test]
        public void BothAttacks_EachByItsOwnPercent()
        {
            var content = Bleeds();
            content.Items.Find(item => item.Key == BleedingContent.LightBow).Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Attack, Flat = 15 }, new StatModifier { Stat = StatType.MagicAttack, Flat = 40 } };
            content.Effects.Find(effect => effect.Key == Bleeding).HitMagicAttackPercent = 50;
            using var sim = NewSim(content);
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();

            LandShot(sim, archer, rat);

            Assert.That(EffectOn(sim, rat, Bleeding).HitDamage, Is.EqualTo(2600));
        }

        [Test]
        public void SourceDies_SameDamage_NoCredit()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandShot(sim, archer, rat);
            sim.RequestDamage(archer, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(archer), Is.True, "precondition");
            sim.EntityManager.SetComponentData(rat, new Health { Current = 2 * LightDamage });
            var hits = HitsOverTime(sim, 20, out var deaths);

            Assert.That(hits.Select(hit => (hit.Source, hit.Amount)), Is.EqualTo(Enumerable.Repeat((Entity.Null, LightDamage), 2)));
            Assert.That(deaths.Select(death => (death.Victim, death.Killer)), Is.EqualTo(new[] { (rat, Entity.Null) }));
        }

        /// <summary>It doesn't add up (Yura, 2026-12-24): the second archer's takes the place of the first one's, with its whole time.</summary>
        [Test]
        public void SecondArcher_StartsAnew_OneBleeding_ItsOwnDamage()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.HeavyBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandShot(sim, archers[0], rat);
            sim.Tick(25);

            LandShot(sim, archers[1], rat);

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.RemainingTicks), Is.EqualTo((archers[1], BleedingContent.BleedingTicks)));
            Assert.That(HitsOverTime(sim, WholeTicks).Select(hit => (hit.Source, hit.Amount)), Is.EqualTo(Enumerable.Repeat((archers[1], HeavyDamage), 6)));
        }

        /// <summary>
        /// The one with more damage a second stays (Yura, 2026-12-24), whatever the levels: 40% of 10 at 120% is 4, of 15 it is 6.
        /// </summary>
        [Test]
        public void Weaker_OfHigherLevel_Refused_HeldRunsOn()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.LightBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandBleeding(sim, rat, archers[0], attack: 15);
            sim.Tick(25);
            int left = EffectOn(sim, rat, Bleeding).RemainingTicks;

            LandBleeding(sim, rat, archers[1], attack: 10, level: 3, powerPercent: 120);

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.Level, held.HitDamage, held.RemainingTicks), Is.EqualTo((archers[0], 1, LightDamage, left - 1)));
        }

        /// <summary>A refused one takes no roll from the requests after it, though its own chance is below 100%.</summary>
        [Test]
        public void Weaker_Refused_NoRollDrawn()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandBleeding(sim, rat, archer, attack: 15);
            uint random = RandomState(sim);

            LandBleeding(sim, rat, archer, attack: 10, level: 3, powerPercent: 120, chancePermille: 500);

            Assert.That(RandomState(sim), Is.EqualTo(random));
        }

        /// <summary>One with modifiers that lands at another strength has the stats recalculated; a refused one doesn't.</summary>
        [Test]
        public void Weaker_Refused_StatsNotDirty()
        {
            using var sim = NewSim(Weakens());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandBleeding(sim, rat, archer, attack: 15);
            HoldRecalculation(sim, rat);

            LandBleeding(sim, rat, archer, attack: 10, level: 3, powerPercent: 120);
            Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(rat), Is.False, "refused");

            LandBleeding(sim, rat, archer, attack: 15, level: 3, powerPercent: 120);
            Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(rat), Is.True, "stronger");
        }

        /// <summary>Damage alone changes no stat, whether it is the first, takes another one's place or starts anew.</summary>
        [Test]
        public void WithoutModifiers_Lands_StatsNotDirty()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            HoldRecalculation(sim, rat);

            foreach (int powerPercent in new[] { 100, 120, 120 })
            {
                LandBleeding(sim, rat, archer, attack: 15, powerPercent: powerPercent);

                Assert.That(EffectOn(sim, rat, Bleeding).PowerPercent, Is.EqualTo(powerPercent), "precondition: it landed");
                Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(rat), Is.False);
            }
        }

        /// <summary>40% of 15 at 120% is 7, of 25 it is 10.</summary>
        [Test]
        public void Stronger_OfLowerLevel_ReplacesAndStartsAnew()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.HeavyBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandBleeding(sim, rat, archers[0], attack: 15, level: 3, powerPercent: 120);
            sim.Tick(25);

            LandBleeding(sim, rat, archers[1], attack: 25);

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.Level, held.HitDamage, held.RemainingTicks), Is.EqualTo((archers[1], 1, HeavyDamage, BleedingContent.BleedingTicks)));
        }

        /// <summary>40% of 25 at 120% and of 30 are both 12.</summary>
        [Test]
        public void Equal_OfLowerLevel_StartsAnew_TakesTheSource()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.LightBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandBleeding(sim, rat, archers[0], attack: 25, level: 3, powerPercent: 120);
            sim.Tick(25);

            LandBleeding(sim, rat, archers[1], attack: 30);

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.Level, held.HitDamage, held.RemainingTicks), Is.EqualTo((archers[1], 1, 1200, BleedingContent.BleedingTicks)));
        }

        /// <summary>A resistance gained meanwhile leaves the new one half its time, less than the held one has left: it replaces it still.</summary>
        [Test]
        public void Equal_ShorterThanWhatIsLeft_StillReplaces()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.LightBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandBleeding(sim, rat, archers[0], attack: 15);
            Resist(sim, rat, 50);
            Assert.That(EffectOn(sim, rat, Bleeding).RemainingTicks, Is.GreaterThan(BleedingContent.BleedingTicks / 2), "precondition");

            LandBleeding(sim, rat, archers[1], attack: 15);

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.RemainingTicks), Is.EqualTo((archers[1], BleedingContent.BleedingTicks / 2)));
        }

        /// <summary>40% of 15.01 is 6.004 and of 15 it is 6: to the hundredth a hit of either takes 6, so they are equal and the later one replaces.</summary>
        [Test]
        public void SameDamageAfterRounding_IsEqual()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.LightBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            sim.Queue(new ApplyEffectRequest { Target = rat, Source = archers[0], EffectId = new ContentId(Bleeding), ChancePermille = 1000, Level = 1, PowerPercent = 100, Attack = 1501 });
            sim.Tick();
            Assert.That(EffectOn(sim, rat, Bleeding).Source, Is.EqualTo(archers[0]), "precondition");

            LandBleeding(sim, rat, archers[1], attack: 15);

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.HitDamage), Is.EqualTo((archers[1], LightDamage)));
        }

        /// <summary>A dead archer's bleeding keeps off a living one's weaker one, and the kill it makes is nobody's.</summary>
        [Test]
        public void Weaker_HeldOneOfDeadSource_Refused_KillIsNobodys()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.LightBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandBleeding(sim, rat, archers[0], attack: 25);
            sim.RequestDamage(archers[0], 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(archers[0]), Is.True, "precondition");

            LandBleeding(sim, rat, archers[1], attack: 15, level: 3);
            sim.EntityManager.SetComponentData(rat, new Health { Current = HeavyDamage });
            HitsOverTime(sim, 10, out var deaths);

            Assert.That(deaths.Select(death => (death.Victim, death.Killer)), Is.EqualTo(new[] { (rat, Entity.Null) }));
        }

        /// <summary>
        /// Requests of one tick are handled in the order of their sources' ids: the strongest stays whether its archer's comes
        /// first or last, and whichever request was made first. The weaker one has the higher level.
        /// </summary>
        [Test]
        public void SameTick_StrongestStays([Values] bool strongerIsFirstArcher, [Values] bool reverse)
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.LightBow);
            var rat = Rats(sim, At(0f, 2f)).Single();
            var stronger = archers[strongerIsFirstArcher ? 0 : 1];
            var weaker = archers[strongerIsFirstArcher ? 1 : 0];

            if (reverse)
            {
                RequestBleeding(sim, rat, weaker, attack: 15, level: 3, powerPercent: 120);
                RequestBleeding(sim, rat, stronger, attack: 25);
            }
            else
            {
                RequestBleeding(sim, rat, stronger, attack: 25);
                RequestBleeding(sim, rat, weaker, attack: 15, level: 3, powerPercent: 120);
            }

            sim.Tick();

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.Level, held.HitDamage), Is.EqualTo((stronger, 1, HeavyDamage)));
        }

        /// <summary>Of equal ones in one tick the last handled is the source, whichever request was made first.</summary>
        [Test]
        public void SameTick_Equal_LastArcherIsTheSource([Values] bool reverse)
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.LightBow);
            var rat = Rats(sim, At(0f, 2f)).Single();

            foreach (var archer in reverse ? archers.Reverse() : archers)
            {
                // The first archer's has the higher level: 40% of 25 at 120% and of 30 are both 12.
                bool isFirst = archer == archers[0];
                RequestBleeding(sim, rat, archer, attack: isFirst ? 25 : 30, level: isFirst ? 3 : 1, powerPercent: isFirst ? 120 : 100);
            }

            sim.Tick();

            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.HitDamage), Is.EqualTo((archers[1], 1200)));
        }

        [Test]
        public void BesidePoison_BothHit()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandShot(sim, archer, rat);
            Land(sim, rat, Poison, archer);

            var hits = HitsOverTime(sim, 10);

            Assert.That(hits.Select(hit => (hit.EffectId, hit.Amount)), Is.EquivalentTo(new[] { (new ContentId(Bleeding), LightDamage), (new ContentId(Poison), 300) }));
        }

        [Test]
        public void Kill_CreditsLivingArcher()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandShot(sim, archer, rat);
            sim.EntityManager.SetHealth(rat, 1);

            HitsOverTime(sim, 10, out var deaths);

            Assert.That(deaths.Select(death => (death.Victim, death.Killer)), Is.EqualTo(new[] { (rat, archer) }));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            var first = Fight(seed: 7);

            var again = Fight(seed: 7);
            Assert.That(again.World, Is.EqualTo(first.World));
            Assert.That(again.Shots, Is.EqualTo(first.Shots));
            Assert.That(first.Shots.Select(shot => shot.HitDamage), Has.Some.GreaterThan(0), "precondition: some bleed");
            Assert.That(Fight(seed: 8).Shots, Is.Not.EqualTo(first.Shots), "the seed matters: it decides who bleeds");
        }

        /// <summary>
        /// Two archers of unlike bows shoot three rats that resist half the bleedings: the world after it, and after each
        /// shot what its target bleeds for (0: it doesn't) and has lost.
        /// </summary>
        private (ulong World, List<(int HitDamage, int Lost)> Shots) Fight(uint seed)
        {
            var content = Bleeds();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.DebuffResist = 100;
            using var sim = new SimTestWorld(content, seed, decisions: false);
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.HeavyBow);
            var rats = Rats(sim, At(0f, 2f), At(120f, 2f), At(240f, 2f));
            sim.Tick();
            var shots = new List<(int, int)>();
            for (int shot = 0; shot < 9; shot++)
            {
                var rat = rats[shot % rats.Length];
                sim.OrderSkill(archers[0], Shoot, rat);
                sim.OrderSkill(archers[1], Shoot, rat);
                sim.Tick(12);
                shots.Add((EffectsOn(sim, rat).Sum(effect => effect.HitDamage), Lost(sim, rat)));
            }

            return (new SimStateHasher().Hash(sim), shots);
        }

        private ContentDefinitions Bleeds()
        {
            return new BleedingContent().Add(StunningContent());
        }

        /// <summary>The same with a bleeding that slows too.</summary>
        private ContentDefinitions Weakens()
        {
            var content = Bleeds();
            content.Effects.Find(effect => effect.Key == Bleeding).Modifiers.Add(new StatModifier { Stat = StatType.MoveSpeed, Percent = -10 });
            return content;
        }

        /// <summary>Warriors of one group side by side in the middle of the arena, each with its bow in the hands.</summary>
        private Entity[] Archers(SimTestWorld sim, params string[] bows)
        {
            var archers = bows.Select((_, i) => sim.Hire($"archer{i}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(archers), Arena);
            for (int i = 0; i < archers.Length; i++)
            {
                sim.Teleport(archers[i], Center + new float2(0f, 0.7f * i));
                Hold(sim, archers[i], bows[i]);
            }

            sim.Tick();
            return archers;
        }

        private void Hold(SimTestWorld sim, Entity archer, string bow)
        {
            sim.Equip(archer, bow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
        }

        /// <summary>From here on a mark on the unit's stats stays for the test to see; there is none when this returns.</summary>
        private void HoldRecalculation(SimTestWorld sim, Entity unit)
        {
            sim.Tick();
            sim.DisableSystem<RecalculateStatsSystem>();
            Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(unit), Is.False, "precondition");
        }

        private int AttackOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit).Attack;
        }

        /// <summary>Requests a bleeding for the next tick, as an arrow that left with this attack at this level and strength would.</summary>
        private void RequestBleeding(SimTestWorld sim, Entity target, Entity source, int attack, int level = 1, int powerPercent = 100, int chancePermille = 1000)
        {
            sim.Queue(new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId(Bleeding), ChancePermille = chancePermille, Level = level, PowerPercent = powerPercent, Attack = PointReads.Hundredths(attack) });
        }

        /// <summary>The same, handled in the tick this runs.</summary>
        private void LandBleeding(SimTestWorld sim, Entity target, Entity source, int attack, int level = 1, int powerPercent = 100, int chancePermille = 1000)
        {
            RequestBleeding(sim, target, source, attack, level, powerPercent, chancePermille);
            sim.Tick();
        }

        /// <summary>One shot, up to the tick its arrow leaves the target bleeding from this archer.</summary>
        private void LandShot(SimTestWorld sim, Entity archer, Entity target)
        {
            Use(sim, archer, Shoot, target);
            TickUntilBleeds(sim, archer, target);
        }

        private void TickUntilBleeds(SimTestWorld sim, Entity archer, Entity target)
        {
            for (int tick = 0; tick < 10 && !BleedsFrom(sim, target, archer); tick++)
            {
                sim.Tick();
            }

            Assert.That(BleedsFrom(sim, target, archer), Is.True, "precondition: the arrow landed");
        }

        private bool BleedsFrom(SimTestWorld sim, Entity target, Entity archer)
        {
            return EffectsOn(sim, target).Any(effect => effect.EffectId == new ContentId(Bleeding) && effect.Source == archer);
        }

        /// <summary>Every hit of damage over time in this many ticks.</summary>
        private List<(uint Tick, Entity Target, Entity Source, ContentId EffectId, int Amount)> HitsOverTime(SimTestWorld sim, int ticks)
        {
            return HitsOverTime(sim, ticks, out _);
        }

        private List<(uint Tick, Entity Target, Entity Source, ContentId EffectId, int Amount)> HitsOverTime(SimTestWorld sim, int ticks, out List<UnitDiedEvent> deaths)
        {
            var hits = new List<(uint, Entity, Entity, ContentId, int)>();
            deaths = new List<UnitDiedEvent>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                hits.AddRange(Hits(sim).Where(hit => hit.IsOverTime).Select(hit => (sim.CurrentTick, hit.Target, hit.Source, hit.EffectId, hit.Amount)));
                deaths.AddRange(Events<UnitDiedEvent>(sim));
            }

            return hits;
        }
    }
}
