using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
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
    /// The archer's full set (Plan 07 M1 Task 2) from the hire to the field, on the shipped content. In the arena it stands at
    /// the entry (1.5, 1.5), bodies are 0.3 in radius, and the rats have 100 000 health and stand still.
    /// </summary>
    public sealed class ArcherTests
    {
        private const string Arena = "arena";
        private const int RatHealth = 100_000;

        /// <summary>
        /// It can shoot at once: the bow it starts with is the one both its shots need, and both are on its bar, looped, Power
        /// shot first.
        /// </summary>
        [Test]
        public void NewHire_KnowsPowerAndHobblingShot_BothLooped()
        {
            using var sim = NewSim(decisions: false);
            var archer = sim.Hire("archer", ArcherContent.Archer);
            var layout = default(EquipmentLayout);

            var gear = sim.EntityManager.GetBuffer<EquipmentSlot>(archer);
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.MainHand)].ItemId, Is.EqualTo(Id(BowContent.ShortBow)));
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.Armor)].ItemId, Is.EqualTo(Id(ArcherContent.LeatherArmor)));
            Assert.That(gear.AsNativeArray().ToArray().Count(slot => !slot.IsEmpty), Is.EqualTo(2), "nothing else");

            Assert.That((sim.KnownLevel(archer, ArcherContent.PowerShot), sim.KnownLevel(archer, ArcherContent.HobblingShot)), Is.EqualTo((1, 1)));
            Assert.That(sim.EntityManager.GetBuffer<KnownSkill>(archer).Length, Is.EqualTo(2), "the rest is learned");
            var bar = BarOf(sim, archer);
            Assert.That(bar.Take(2), Is.EqualTo(new[] { (Id(ArcherContent.PowerShot), true), (Id(ArcherContent.HobblingShot), true) }));
            Assert.That(bar.Skip(2).All(slot => slot.Skill.IsNone), Is.True);
            Assert.That((sim.AreRequirementsMet(archer, ArcherContent.PowerShot), sim.AreRequirementsMet(archer, ArcherContent.HobblingShot)), Is.EqualTo((true, true)), "with the bow in its hands");
        }

        /// <summary>Learned for gold at their levels; an active one, as any learned skill, waits for the player to put it on the bar.</summary>
        [Test]
        public void Archer_LearnsForGold_LearnedSkillNotOnTheBar()
        {
            using var sim = NewSim(decisions: false);
            var archer = sim.Hire("archer", ArcherContent.Archer);
            sim.Gold = 700;

            sim.Learn(archer, ArcherContent.HuntersZeal);
            Assert.That(sim.KnownLevel(archer, ArcherContent.HuntersZeal), Is.Zero, "not on level 1");
            sim.SetLevel(archer, 3);
            sim.Learn(archer, ArcherContent.HuntersZeal);
            sim.Learn(archer, ArcherContent.LightStep);

            Assert.That((sim.KnownLevel(archer, ArcherContent.HuntersZeal), sim.KnownLevel(archer, ArcherContent.LightStep)), Is.EqualTo((1, 1)));
            Assert.That(sim.Gold, Is.Zero, "300 and 400 gold");
            Assert.That(BarOf(sim, archer).Count(slot => !slot.Skill.IsNone), Is.EqualTo(2), "its two shots alone");
        }

        /// <summary>The target walks 40% slower for four seconds and strikes as fast as before.</summary>
        [Test]
        public void HobblingShot_SlowsWalk_NotAttack()
        {
            using var sim = NewSim(decisions: false);
            var archer = SendArcher(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            sim.Tick();
            var before = StatsOf(sim, rat);

            sim.OrderSkill(archer, ArcherContent.HobblingShot, rat);
            sim.Tick(12);

            Assert.That(HealthOf(sim, rat), Is.LessThan(RatHealth), "precondition: hit");
            Assert.That(EffectsOf(sim, rat), Is.EqualTo(new[] { Id(ArcherContent.Hobbled) }));
            var slowed = StatsOf(sim, rat);
            Assert.That((slowed.MoveSpeed, slowed.AttackSpeed), Is.EqualTo((before.MoveSpeed * 60 / 100, before.AttackSpeed)));

            sim.Tick(42);
            Assert.That(StatsOf(sim, rat).MoveSpeed, Is.EqualTo(before.MoveSpeed), "it wears off");
        }

        /// <summary>
        /// Both shots cost the same, so mana goes to Power shot, first on the bar: a new archer that can't pay for it shoots
        /// its bow and keeps the mana, instead of spending it on Hobbling shot.
        /// </summary>
        [TestCase(9, BowContent.Shot, 9)]
        [TestCase(10, ArcherContent.PowerShot, 0)]
        public void Autobattle_ShortOfMana_HobblingShotDoesNotStarvePowerShot(int mana, string firstSkill, int manaLeft)
        {
            using var sim = NewSim(decisions: true);
            var archer = SendArcher(sim);
            sim.Tick(2);
            sim.SetMana(archer, mana);
            Assert.That(StatsOf(sim, archer).ManaRegen, Is.Zero, "precondition: no mana comes back");
            sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));

            var swings = sim.SkillsSwung(archer, 50);

            Assert.That(swings, Has.Count.GreaterThan(1), "it goes on with its bow");
            Assert.That(swings[0], Is.EqualTo(Id(firstSkill)));
            Assert.That(swings.Skip(1), Has.All.EqualTo(Id(BowContent.Shot)));
            Assert.That(sim.EntityManager.GetComponentData<Mana>(archer).Current, Is.EqualTo(manaLeft));
        }

        /// <summary>On autobattle at a rat beside it: with the zeal on its next attack comes sooner, a sword's blow as well as an arrow.</summary>
        [TestCase(BowContent.ShortBow)]
        [TestCase("rusty_sword")]
        public void HuntersZeal_ShootsFaster_WithSwordToo(string weapon)
        {
            using var sim = NewSim(decisions: true);
            var archer = SendArcher(sim);
            ClearBar(sim, archer);
            sim.SetKnownLevel(archer, ArcherContent.HuntersZeal, 1);
            sim.Equip(archer, weapon, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            sim.SpawnEnemy("rat", Arena, new float2(2.3f, 1.5f));
            int usual = TicksBetweenAttacks(sim, archer);

            sim.PutOnBar(archer, 0, ArcherContent.HuntersZeal, isLooped: true);
            for (int i = 0; i < 40 && !EffectsOf(sim, archer).Contains(Id(ArcherContent.HuntersZealEffect)); i++)
            {
                sim.Tick();
            }

            Assert.That(EffectsOf(sim, archer), Has.Member(Id(ArcherContent.HuntersZealEffect)), "precondition: used, whatever it holds");
            ClearBar(sim, archer);
            Assert.That(TicksBetweenAttacks(sim, archer), Is.LessThan(usual));
        }

        /// <summary>It costs mana, so nobody spends it on an empty place: looped, it waits for an enemy.</summary>
        [Test]
        public void HuntersZeal_Autobattle_OnlyWithEnemyNear()
        {
            using var sim = NewSim(decisions: true);
            var archer = SendArcher(sim);
            sim.SetKnownLevel(archer, ArcherContent.HuntersZeal, 1);
            sim.PutOnBar(archer, 0, ArcherContent.HuntersZeal, isLooped: true);

            Assert.That(sim.SkillsSwung(archer, 30), Is.Empty, "alone");

            sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));
            Assert.That(sim.SkillsSwung(archer, 10), Has.Member(Id(ArcherContent.HuntersZeal)));
        }

        /// <summary>
        /// The arrows fall from above: behind a tree, where Power shot has no line, the target and whoever is within 1.5 of its
        /// center are hit, and not the rat beyond.
        /// </summary>
        [Test]
        public void RainOfArrows_HitsCircle_ThroughTree()
        {
            var content = new ShippedContent().CreateOnTestMaps(RatHealth);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(4, 1));
            using var sim = new SimTestWorld(content, decisions: false);
            var archer = SendArcher(sim);
            sim.SetKnownLevel(archer, ArcherContent.RainOfArrows, 1);
            var target = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));
            var beside = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 2.7f));
            var beyond = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 3.8f));
            sim.Tick(2);
            sim.OrderSkill(archer, ArcherContent.PowerShot, target);
            sim.Tick();
            Assert.That(ResultOf(sim, archer), Is.EqualTo(SkillUseResult.NoClearLine), "precondition: the tree is in the way");

            sim.OrderSkill(archer, ArcherContent.RainOfArrows, target);
            sim.Tick(12);

            Assert.That(HealthOf(sim, target), Is.LessThan(RatHealth));
            Assert.That(HealthOf(sim, beside), Is.LessThan(RatHealth));
            Assert.That(HealthOf(sim, beyond), Is.EqualTo(RatHealth), "its edge is 2 from the target's center");
        }

        /// <summary>By hand at a place where nobody stands: it falls right there and hurts whoever is near.</summary>
        [Test]
        public void RainOfArrows_ByHand_AtPlace()
        {
            const int Slot = 3;
            using var sim = NewSim(decisions: true);
            var archer = sim.Hire("archer", ArcherContent.Archer);
            var group = sim.CreateGroup(archer);
            sim.SetControlMode(archer, ControlMode.Manual);
            sim.Observe(group);
            sim.SendGroup(group, Arena);
            sim.SetKnownLevel(archer, ArcherContent.RainOfArrows, 1);
            sim.PutOnBar(archer, Slot, ArcherContent.RainOfArrows);
            var near = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 4.5f));
            sim.Tick(2);
            var place = sim.ToWorld(Arena, new float2(5.5f, 3.5f));

            sim.Queue(new UseSkillBarSlotRequest
            {
                Character = archer,
                Slot = Slot,
                SkillId = Id(ArcherContent.RainOfArrows),
                Aim = new SkillAim { Kind = AimKind.Place, Place = place },
            });
            var landed = new AreaHitEvent[0];
            for (int i = 0; i < 20 && landed.Length == 0; i++)
            {
                sim.Tick();
                landed = sim.Events<AreaHitEvent>();
            }

            Assert.That(landed.Select(area => (area.Source, area.SkillId)), Is.EqualTo(new[] { (archer, Id(ArcherContent.RainOfArrows)) }));
            Assert.That(math.distance(landed[0].Position, place), Is.LessThan(0.01f));
            sim.Tick();
            Assert.That(HealthOf(sim, near), Is.LessThan(RatHealth));
        }

        /// <summary>At 6.5 from the rat's edge Eagle eye lets it shoot, but the rain is no shot and still reaches 6.</summary>
        [Test]
        public void RainOfArrows_EagleEye_SameReach()
        {
            using var sim = NewSim(decisions: false);
            var archer = SendArcher(sim);
            sim.SetKnownLevel(archer, ArcherContent.RainOfArrows, 1);
            sim.SetKnownLevel(archer, ArcherContent.EagleEye, 1);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.6f, 1.5f));
            sim.Tick(2);

            sim.OrderSkill(archer, ArcherContent.RainOfArrows, rat);
            sim.Tick();
            Assert.That(ResultOf(sim, archer), Is.EqualTo(SkillUseResult.OutOfRange));

            sim.OrderSkill(archer, ArcherContent.PowerShot, rat);
            sim.Tick();
            Assert.That(ResultOf(sim, archer), Is.EqualTo(SkillUseResult.Used), "a shot does reach it");
        }

        /// <summary>All three crit chances, 5% more each, and only while the body armor is light.</summary>
        [TestCase(ArcherContent.LeatherArmor, 50)]
        [TestCase("iron_armor", 0)]
        [TestCase("cloth_armor", 0)]
        public void LightStep_OnlyInLightArmor(string armor, int bonus)
        {
            using var sim = NewSim(decisions: false);
            var archer = sim.Hire("archer", ArcherContent.Archer);
            sim.Equip(archer, armor, default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor));
            sim.Tick(2);
            var before = StatsOf(sim, archer);

            sim.SetKnownLevel(archer, ArcherContent.LightStep, 1);
            sim.Tick(2);

            var after = StatsOf(sim, archer);
            var raised = (after.BasicCritChance - before.BasicCritChance, after.PhysicalCritChance - before.PhysicalCritChance, after.MagicCritChance - before.MagicCritChance);
            Assert.That(raised, Is.EqualTo((bonus, bonus, bonus)));
        }

        /// <summary>
        /// An archer saved while its class still taught Arcane arrow and knew Power shot alone from the hire: it keeps the arrow,
        /// whose needs a magic bow meets, can raise it, and knows Hobbling shot too, which the player puts on the bar.
        /// </summary>
        [Test]
        public void OldArcher_KeepsArcaneArrow()
        {
            var old = new ShippedContent().Create();
            var oldClass = old.Classes.Find(characterClass => characterClass.Key == ArcherContent.Archer);
            Assert.That(oldClass.Skills.Remove(ArcherContent.HobblingShot), Is.True, "precondition");
            oldClass.Learnable.Add(new LearnableSkillDefinition { Skill = ArcherContent.ArcaneArrow, Level = 2, GoldCost = 500 });
            SaveGame save;
            (ContentId Skill, bool IsLooped)[] savedBar;
            using (var original = new SimTestWorld(old, decisions: false))
            {
                var hired = original.Hire("archer", ArcherContent.Archer);
                original.SetLevel(hired, 4);
                original.Gold = 500;
                original.Learn(hired, ArcherContent.ArcaneArrow);
                original.PutOnBar(hired, 1, ArcherContent.ArcaneArrow, isLooped: true);
                savedBar = BarOf(original, hired);
                save = new SaveWriter().Write(original.World);
            }

            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1);
            var report = new SaveLoader().Load(sim.World, save);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            var archer = sim.FindCharacter("archer");
            Assert.That((sim.KnownLevel(archer, ArcherContent.PowerShot), sim.KnownLevel(archer, ArcherContent.HobblingShot), sim.KnownLevel(archer, ArcherContent.ArcaneArrow)), Is.EqualTo((1, 1, 1)));
            Assert.That(BarOf(sim, archer), Is.EqualTo(savedBar), "its bar is as it was");
            sim.Equip(archer, BowContent.RuneBow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Assert.That(sim.AreRequirementsMet(archer, ArcherContent.ArcaneArrow), Is.True, "with a magic bow");
            sim.Gold = 400;
            sim.Raise(archer, ArcherContent.ArcaneArrow);
            Assert.That((sim.KnownLevel(archer, ArcherContent.ArcaneArrow), sim.Gold), Is.EqualTo((2, 0L)), "raised, though its class no longer teaches it");
        }

        /// <summary>Serrated arrow (Plan 07 M1) is learned for gold, and shot with the starting bow leaves its target bleeding.</summary>
        [Test]
        public void LearnsSerratedArrow_TargetBleeds()
        {
            using var sim = new SimTestWorld(new ArcherContent().Create(), decisions: false);
            var archer = sim.Hire("archer", ArcherContent.Archer);
            sim.SetLevel(archer, 4);
            sim.Gold = 600;
            sim.Learn(archer, ArcherContent.SerratedArrow);
            Assert.That((sim.KnownLevel(archer, ArcherContent.SerratedArrow), sim.Gold), Is.EqualTo((1, 0L)));
            sim.SendGroup(sim.CreateGroup(archer), Arena);
            var king = sim.SpawnEnemy("rat_king", Arena, sim.LocalPosition(archer) + new float2(3f, 0f));
            sim.Tick();

            sim.OrderSkill(archer, ArcherContent.SerratedArrow, king);
            sim.Tick(10);

            var held = sim.EntityManager.GetBuffer<ActiveEffect>(king).AsNativeArray().ToArray().Single();
            Assert.That((held.EffectId, held.Source), Is.EqualTo((Id(ArcherContent.Bleeding), archer)));
            Assert.That(held.HitDamage, Is.EqualTo(8), "40% of 21: 12 and 2 a level, and the Short bow's 3");
        }

        /// <summary>
        /// Alone in the shipped field it goes on killing, some in each third of the time (<see cref="FarmRun"/>); it shoots both
        /// its skills when they are ready, and gets experience and gold.
        /// </summary>
        [Test]
        public void HiredArcher_Farms()
        {
            var run = new FarmRun().Run(ArcherContent.Archer);

            Assert.That(run.Kills, Has.All.GreaterThan(0), $"kills by thirds: {string.Join(", ", run.Kills)}");
            Assert.That(run.HasExperience, Is.True, "experience");
            Assert.That(run.Gold, Is.GreaterThan(0));
            Assert.That(run.SwingsOf(ArcherContent.PowerShot), Is.GreaterThan(1));
            Assert.That(run.SwingsOf(ArcherContent.HobblingShot), Is.GreaterThan(1));
        }

        /// <summary>The shipped content on the test maps, where enemies never decide.</summary>
        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(new ShippedContent().CreateOnTestMaps(RatHealth), decisions: decisions, enemyDecisions: false);
        }

        private Entity SendArcher(SimTestWorld sim)
        {
            var archer = sim.Hire("archer", ArcherContent.Archer);
            sim.SendGroup(sim.CreateGroup(archer), Arena);
            return archer;
        }

        private void ClearBar(SimTestWorld sim, Entity character)
        {
            for (int slot = 0; slot < 2; slot++)
            {
                sim.PutOnBar(character, slot);
            }
        }

        private (ContentId Skill, bool IsLooped)[] BarOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetBuffer<SkillBarSlot>(character).AsNativeArray().ToArray().Select(slot => (slot.SkillId, slot.IsLooped)).ToArray();
        }

        /// <summary>From the start of the unit's next swing to the start of the one after it.</summary>
        private int TicksBetweenAttacks(SimTestWorld sim, Entity unit)
        {
            uint first = NextSwing(sim, unit, sim.CurrentTick);
            return (int)(NextSwing(sim, unit, first) - first);
        }

        private uint NextSwing(SimTestWorld sim, Entity unit, uint after)
        {
            for (int i = 0; i < 60; i++)
            {
                sim.Tick();
                uint start = sim.EntityManager.GetComponentData<Swing>(unit).StartTick;
                if (start > after)
                {
                    return start;
                }
            }

            Assert.Fail("it attacks");
            return 0;
        }

        private ContentId[] EffectsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Select(effect => effect.EffectId).ToArray();
        }

        private StatBlock StatsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value;
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        private SkillUseResult ResultOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
