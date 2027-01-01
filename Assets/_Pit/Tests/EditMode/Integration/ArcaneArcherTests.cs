using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The arcane archer (Plan 07 M1 Task 3) from the hire to the field, on the shipped content. In the arena it stands at the
    /// entry (1.5, 1.5), bodies are 0.3 in radius, and the rats have 100 000 health and stand still. It never crits here, so
    /// a hit's damage is exact, and the rats' defenses of 100 let the attack through whole: its base stats are neutral
    /// there, so it has its weapon's own attacks: 30 physical and 12 magic with the Short bow, 40 and 24 with the Rune bow.
    /// </summary>
    public sealed class ArcaneArcherTests
    {
        private const string Arena = "arena";
        private const int RatHealth = 100_000;
        private const string RustySword = "rusty_sword";

        [Test]
        public void ArcaneArcher_NotAStarter()
        {
            using var sim = NewSim(decisions: false);

            Assert.That(sim.Hire("first", ArcaneArcherContent.ArcaneArcher), Is.EqualTo(Entity.Null));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.NotStarter }));

            Assert.That(HireArcher(sim), Is.Not.EqualTo(Entity.Null), "after a starter class it can be hired");
        }

        /// <summary>
        /// With what it starts with it shoots both its arrows within the first second, Arcane arrow first, then its bow's own
        /// shots between them, and never takes a step.
        /// </summary>
        [Test]
        public void NewHire_Autobattle_UsesBothSkills_StandsOff()
        {
            using var sim = NewSim(decisions: true);
            var archer = SendArcher(sim);
            var gear = sim.EntityManager.GetBuffer<EquipmentSlot>(archer);
            Assert.That(gear[MainHand].ItemId, Is.EqualTo(Id(BowContent.ShortBow)), "precondition: a physical bow");
            Assert.That(gear[default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor)].ItemId, Is.EqualTo(Id(ArcherContent.LeatherArmor)));
            sim.Tick(2);
            var place = sim.LocalPosition(archer);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));

            var firstSecond = sim.SkillsSwung(archer, 10);
            var later = sim.SkillsSwung(archer, 90);

            Assert.That(firstSecond, Is.EqualTo(new[] { Id(ArcherContent.ArcaneArrow), Id(ArcaneArcherContent.FrostArrow) }));
            Assert.That(later, Has.Member(Id(ArcherContent.ArcaneArrow)), "again when it is ready");
            Assert.That(later, Has.Member(Id(BowContent.Shot)).And.No.Member(Id("slash")));
            Assert.That(math.distance(sim.LocalPosition(archer), place), Is.LessThan(0.01f), "it stands");
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>80% of 30 physical and 150% of 12 magic attack: each part meets its own defense, which leaves the other part alone; in hundredths.</summary>
        [TestCase(100, 100, 2400 + 1800)]
        [TestCase(200, 100, 1200 + 1800)]
        [TestCase(100, 200, 2400 + 900)]
        [TestCase(1000, 100, 240 + 1800)]
        [TestCase(100, 1000, 2400 + 180)]
        public void ArcaneArrow_BothAttacks_BothDefenses(int defense, int magicDefense, int damage)
        {
            var content = Content();
            var ratStats = content.Enemies.Find(enemy => enemy.Key == "rat");
            ratStats.Stats.Defense = defense;
            ratStats.Stats.MagicDefense = magicDefense;
            using var sim = new SimTestWorld(content, decisions: false, enemyDecisions: false);
            var archer = SendArcher(sim);

            Assert.That(DamageOf(sim, archer, ArcherContent.ArcaneArrow), Is.EqualTo(damage));
        }

        /// <summary>The magic bow opens nothing new: the same arrows, stronger through both its attacks.</summary>
        [TestCase(ArcherContent.ArcaneArrow, 2400 + 1800, 3520 + 3900)]
        [TestCase(ArcaneArcherContent.FrostArrow, 1200 + 1200, 1760 + 2600)]
        public void RuneBow_MakesArrowsStronger(string arrow, int withShortBow, int withRuneBow)
        {
            Assert.That(DamageWith(BowContent.ShortBow, arrow), Is.EqualTo(withShortBow));
            Assert.That(DamageWith(BowContent.RuneBow, arrow), Is.EqualTo(withRuneBow));
        }

        /// <summary>The target walks and attacks 30% slower for four seconds.</summary>
        [Test]
        public void FrostArrow_SlowsWalkAndAttack()
        {
            using var sim = NewSim(decisions: false);
            var archer = SendArcher(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            sim.Tick();
            var before = StatsOf(sim, rat);

            sim.OrderSkill(archer, ArcaneArcherContent.FrostArrow, rat);
            sim.Tick(12);

            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)), "precondition: hit");
            var held = sim.EntityManager.GetBuffer<ActiveEffect>(rat).AsNativeArray().ToArray();
            Assert.That(held.Select(effect => effect.EffectId), Is.EqualTo(new[] { Id(ArcaneArcherContent.Chilled) }));
            var slowed = StatsOf(sim, rat);
            Assert.That((slowed.MoveSpeed, slowed.AttackSpeed), Is.EqualTo((before.MoveSpeed * 70 / 100, before.AttackSpeed * 70 / 100)));

            sim.Tick(42);
            Assert.That(StatsOf(sim, rat), Is.EqualTo(before), "it wears off");
        }

        /// <summary>
        /// It bursts at its target, which stands beside a tree: whoever is within 1.5 of the target's center is hit, the one
        /// behind the tree too, and not the rat beyond.
        /// </summary>
        [Test]
        public void BurstingArrow_HitsCircle_BesideTree()
        {
            var content = Content();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(5, 2));
            using var sim = new SimTestWorld(content, decisions: false, enemyDecisions: false);
            var archer = SendArcher(sim);
            sim.SetKnownLevel(archer, ArcaneArcherContent.BurstingArrow, 1);
            var target = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.6f));
            var beside = sim.SpawnEnemy("rat", Arena, new float2(6.7f, 1.6f));
            var behindTree = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 3.35f));
            var beyond = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.6f));
            sim.Tick();

            sim.OrderSkill(archer, ArcaneArcherContent.BurstingArrow, target);
            sim.Tick(15);

            Assert.That(HealthOf(sim, target), Is.LessThan(PointReads.Hundredths(RatHealth)));
            Assert.That(HealthOf(sim, beside), Is.LessThan(PointReads.Hundredths(RatHealth)));
            Assert.That(HealthOf(sim, behindTree), Is.LessThan(PointReads.Hundredths(RatHealth)), "no wall stops a burst");
            Assert.That(HealthOf(sim, beyond), Is.EqualTo(PointReads.Hundredths(RatHealth)), "its edge is 2.7 from the target's center");
        }

        /// <summary>10% more of the whole magic attack, the bow's too, with a bow of either kind in hand and with nothing else.</summary>
        [TestCase(BowContent.ShortBow, 1200, 1320)]
        [TestCase(BowContent.RuneBow, 2600, 2860)]
        [TestCase(RustySword, 500, 500)]
        public void ArcaneString_OnlyWithBow(string weapon, int without, int with)
        {
            using var sim = NewSim(decisions: false);
            var archer = HireArcher(sim);
            sim.Equip(archer, weapon, MainHand);
            sim.Tick(2);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(archer).Value.MagicAttack, Is.EqualTo(without), "precondition");

            sim.SetKnownLevel(archer, ArcaneArcherContent.ArcaneString, 1);
            sim.Tick(2);

            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(archer).Value.MagicAttack, Is.EqualTo(with));
        }

        /// <summary>A fifth more mana while the body armor is light; the light armor off, what is above the maximum is gone.</summary>
        [Test]
        public void ClearMind_OnlyInLightArmor_ManaKeepsWithinMax()
        {
            using var sim = NewSim(decisions: false);
            var archer = SendArcher(sim);
            sim.SetKnownLevel(archer, ArcaneArcherContent.ClearMind, 1);
            sim.Tick(2);
            Assert.That(StatsOf(sim, archer).MaxMana, Is.EqualTo(132), "110 and a fifth");
            sim.SetMana(archer, 132);

            int armor = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor);
            sim.Equip(archer, "iron_armor", armor);
            sim.Tick(2);
            Assert.That((StatsOf(sim, archer).MaxMana, ManaOf(sim, archer)), Is.EqualTo((110, 110)), "in heavy armor");

            sim.Equip(archer, ArcherContent.LeatherArmor, armor);
            sim.Tick(2);
            Assert.That((StatsOf(sim, archer).MaxMana, ManaOf(sim, archer)), Is.EqualTo((132, 110)), "the room is back, the mana not at once");
        }

        /// <summary>Everything it learned and raised, its bar, its bow and its stats come back.</summary>
        [Test]
        public void SavedAndLoaded_Same()
        {
            var writer = new SaveWriter();
            var serializer = new SaveSerializer();
            using var original = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            var hired = HireArcher(original);
            original.SetLevel(hired, 5);
            original.Gold = 2500;
            foreach (string skill in new[] { ArcaneArcherContent.ArcaneString, ArcherContent.EagleEye, ArcaneArcherContent.ClearMind, ArcaneArcherContent.BurstingArrow })
            {
                original.Learn(hired, skill);
                Assert.That(original.KnownLevel(hired, skill), Is.EqualTo(1), $"precondition: learned {skill}");
            }

            original.Raise(hired, ArcherContent.ArcaneArrow);
            Assert.That((original.KnownLevel(hired, ArcherContent.ArcaneArrow), original.Gold), Is.EqualTo((2, 0L)), "precondition: 400, 500, 400, 800 and 400 gold");
            original.PutOnBar(hired, 2, ArcaneArcherContent.BurstingArrow, isLooped: true);
            original.Equip(hired, BowContent.RuneBow, MainHand);
            original.Queue(new CompleteTrainingRequest());
            original.Tick(2);
            var save = writer.Write(original.World);
            string json = serializer.Serialize(save);

            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1);
            var report = new SaveLoader().Load(sim.World, serializer.Deserialize(json));

            Assert.That(report.Warnings, Is.Empty);
            var again = writer.Write(sim.World);
            again.NextPersistentId = save.NextPersistentId;
            Assert.That(serializer.Serialize(again), Is.EqualTo(json));
            sim.Tick(2);
            var loaded = sim.FindCharacter("archer");
            Assert.That(sim.EntityManager.GetComponentData<Character>(loaded).ClassId, Is.EqualTo(Id(ArcaneArcherContent.ArcaneArcher)));
            Assert.That((sim.KnownLevel(loaded, ArcherContent.ArcaneArrow), sim.KnownLevel(loaded, ArcaneArcherContent.FrostArrow)), Is.EqualTo((2, 1)));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(loaded).Value, Is.EqualTo(original.EntityManager.GetComponentData<FinalStats>(hired).Value), "its passives work after the load");
        }

        /// <summary>Its bow in the bag, neither arrow can be used and neither holds anything up: it walks to the target and strikes.</summary>
        [Test]
        public void WithoutBow_OnlyStrikes()
        {
            using var sim = NewSim(decisions: true);
            var archer = SendArcher(sim);
            sim.MoveItem(sim.EquipmentOf(archer), MainHand, sim.InventoryOf(archer), 0);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));

            var swings = sim.SkillsSwung(archer, 100);

            Assert.That(swings.Distinct(), Is.EqualTo(new[] { Id("slash") }));
            Assert.That(math.distance(sim.LocalPosition(archer), sim.LocalPosition(rat)) - 0.6f, Is.LessThan(0.6f), "at melee range");
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>
        /// An archer saved when Arcane arrow was its class's and needed a magic bow, so that with the Short bow in its hands it
        /// could not use it: after the load it shoots it with that bow, in turn with Power shot.
        /// </summary>
        [Test]
        public void OldArcher_UsesArcaneArrow_WithShortBow()
        {
            SaveGame save;
            using (var original = new SimTestWorld(new ArcherContent().CreateOld(), decisions: false))
            {
                var hired = original.Hire("archer", ArcherContent.Archer);
                original.SetLevel(hired, 2);
                original.Gold = 500;
                original.Learn(hired, ArcherContent.ArcaneArrow);
                original.PutOnBar(hired, 1, ArcherContent.ArcaneArrow, isLooped: true);
                Assert.That(original.AreRequirementsMet(hired, ArcherContent.ArcaneArrow), Is.False, "precondition: not with this bow");
                save = new SaveWriter().Write(original.World);
                // As such a save was written: before the list of open locations.
                save.OpenedLocations = null;
            }

            using var sim = new SimTestWorld(Content(), enemyDecisions: false, ticks: 1);
            var report = new SaveLoader().Load(sim.World, save);
            sim.Tick();
            Assert.That(report.Warnings, Is.Empty);
            var archer = sim.FindCharacter("archer");
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(archer)[MainHand].ItemId, Is.EqualTo(Id(BowContent.ShortBow)), "precondition");
            sim.SendGroup(sim.CreateGroup(archer), Arena);
            sim.Tick(2);
            sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));

            var swings = sim.SkillsSwung(archer, 30);

            Assert.That(swings.Take(2), Is.EqualTo(new[] { Id(ArcherContent.PowerShot), Id(ArcherContent.ArcaneArrow) }));
        }

        /// <summary>
        /// Alone in the shipped field it goes on killing, some in each third of the time (<see cref="FarmRun"/>), shoots both its
        /// arrows when they are ready, and gets experience.
        /// </summary>
        [Test]
        public void HiredArcaneArcher_Farms()
        {
            var run = new FarmRun().Run(ArcaneArcherContent.ArcaneArcher);

            Assert.That(run.Kills, Has.All.GreaterThan(0), $"kills by thirds: {string.Join(", ", run.Kills)}");
            Assert.That(run.HasExperience, Is.True, "experience");
            Assert.That(run.SwingsOf(ArcherContent.ArcaneArrow), Is.GreaterThan(1));
            Assert.That(run.SwingsOf(ArcaneArcherContent.FrostArrow), Is.GreaterThan(1));
        }

        private int MainHand => default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);

        /// <summary>The shipped content on the test maps, where enemies never decide.</summary>
        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(Content(), decisions: decisions, enemyDecisions: false);
        }

        /// <summary>The shipped content on the test maps, the arcane archer's skills without crits.</summary>
        private ContentDefinitions Content()
        {
            var content = new ShippedContent().CreateOnTestMaps(RatHealth);
            content.Classes.Find(characterClass => characterClass.Key == ArcaneArcherContent.ArcaneArcher).BaseStats.MagicCritChance = 0;
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.Defense, rat.Stats.MagicDefense) = (100, 100);
            return content;
        }

        /// <summary>An arcane archer, after the starter class a new game asks for first.</summary>
        private Entity HireArcher(SimTestWorld sim)
        {
            return sim.HireAfterStarter("archer", ArcaneArcherContent.ArcaneArcher);
        }

        private Entity SendArcher(SimTestWorld sim)
        {
            var archer = HireArcher(sim);
            sim.SendGroup(sim.CreateGroup(archer), Arena);
            return archer;
        }

        /// <summary>What one use of the skill takes, in hundredths, from a rat three tiles away.</summary>
        private int DamageOf(SimTestWorld sim, Entity archer, string skill)
        {
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            sim.Tick(2);
            sim.OrderSkill(archer, skill, rat);
            sim.Tick(12);
            return PointReads.Hundredths(RatHealth) - HealthOf(sim, rat);
        }

        private int DamageWith(string bow, string skill)
        {
            using var sim = NewSim(decisions: false);
            var archer = SendArcher(sim);
            sim.Equip(archer, bow, MainHand);
            return DamageOf(sim, archer, skill);
        }

        private StatBlock StatsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthInHundredths(unit);
        }

        private int ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit).Current;
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
