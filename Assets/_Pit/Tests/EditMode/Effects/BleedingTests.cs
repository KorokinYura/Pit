using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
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
        /// <summary>40% of 15 attack, a warrior's with the light bow.</summary>
        private const int LightDamage = 6;
        /// <summary>40% of 25 attack, a warrior's with the heavy bow.</summary>
        private const int HeavyDamage = 10;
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
            Assert.That(Lost(sim, rat), Is.EqualTo(1), "precondition: the arrow's own hit is stopped");

            Assert.That(HitsOverTime(sim, 10).Single().Amount, Is.EqualTo(LightDamage));
        }

        /// <summary>40% of 15 is 6, and 120% of that 7.2, rounded down.</summary>
        [Test]
        public void Level3_StrongerByPower()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            sim.SetKnownLevel(archer, Shoot, 3);
            var rat = Rats(sim, At(0f, 2f)).Single();

            LandShot(sim, archer, rat);

            Assert.That(EffectOn(sim, rat, Bleeding).PowerPercent, Is.EqualTo(120), "precondition");
            Assert.That(HitsOverTime(sim, 10).Single().Amount, Is.EqualTo(7));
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
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MagicAttack = 40;
            content.Effects.Find(effect => effect.Key == Bleeding).HitMagicAttackPercent = 50;
            using var sim = NewSim(content);
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();

            LandShot(sim, archer, rat);

            Assert.That(EffectOn(sim, rat, Bleeding).HitDamage, Is.EqualTo(26));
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

        /// <summary>The rule of levels holds for it as for any effect, however hard its archer hits.</summary>
        [Test]
        public void LowerLevel_Refused()
        {
            using var sim = NewSim(Bleeds());
            var archers = Archers(sim, BleedingContent.LightBow, BleedingContent.HeavyBow);
            sim.SetKnownLevel(archers[0], Shoot, 2);
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandShot(sim, archers[0], rat);
            int lost = Lost(sim, rat);

            Use(sim, archers[1], Shoot, rat);
            sim.Tick(5);

            Assert.That(Lost(sim, rat) - lost, Is.GreaterThanOrEqualTo(25), "precondition: the second arrow landed");
            var held = EffectsOn(sim, rat).Single();
            Assert.That((held.Source, held.Level), Is.EqualTo((archers[0], 2)));
            Assert.That(HitsOverTime(sim, 10).Single().Amount, Is.EqualTo(LightDamage), "40% of 15 at 110%, rounded down");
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

            Assert.That(hits.Select(hit => (hit.EffectId, hit.Amount)), Is.EquivalentTo(new[] { (new ContentId(Bleeding), LightDamage), (new ContentId(Poison), 3) }));
        }

        [Test]
        public void Kill_CreditsLivingArcher()
        {
            using var sim = NewSim(Bleeds());
            var archer = Archers(sim, BleedingContent.LightBow).Single();
            var rat = Rats(sim, At(0f, 2f)).Single();
            LandShot(sim, archer, rat);
            sim.EntityManager.SetComponentData(rat, new Health { Current = 1 });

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

        private int AttackOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value.Attack;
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
