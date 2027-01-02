using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The warrior by weapon (classes.md, Warrior) on the shipped content and config: a grown one that knows all its class has, each
    /// skill on its highest level, every one that can be looped looped. What it holds decides what it does.
    /// </summary>
    public sealed class WarriorTests
    {
        private const string Arena = "arena";
        private const int Grown = 13;
        private const int FightTicks = 1200;
        private const int MainHand = 0;
        private const int OffHand = 1;
        private const string Sword = "militia_sword";
        private const string Axe = "militia_axe";
        private const string Greatsword = "militia_greatsword";
        private const string GreatAxe = "militia_great_axe";
        private const string DoubleStrike = "double_strike";
        private const string Cleave = "cleave";
        private const string Rend = "rend";
        private const string CrushingBlow = "whirlwind";
        private const string ParrySkill = "parry";
        /// <summary>With any sword or axe.</summary>
        private static readonly string[] AnyBlade = { "blade_storm", "charge" };
        /// <summary>No blows: they need no weapon.</summary>
        private static readonly string[] Cries = { "battle_cry", "second_wind" };

        private SimulationSubscene _subscene = null!;
        private SimConfigAuthoring _config = null!;

        [SetUp]
        public void OpenConfig()
        {
            _subscene = new SimulationSubscene();
            _config = _subscene.Find<SimConfigAuthoring>();
        }

        [TearDown]
        public void CloseConfig()
        {
            _subscene.Dispose();
        }

        /// <summary>Two minutes against rats that come back: it skips what its weapon can't do, without standing still for it.</summary>
        [TestCase(Sword, null, DoubleStrike)]
        [TestCase(Greatsword, null, DoubleStrike, CrushingBlow)]
        [TestCase(Sword, Sword, DoubleStrike)]
        [TestCase(Axe, null, Cleave, Rend)]
        [TestCase(GreatAxe, null, Cleave, Rend, CrushingBlow)]
        public void Autobattle_TheBlowsOfItsWeapon_NeverIdle(string mainHand, string? offHand, params string[] blows)
        {
            using var sim = NewSim(Content());
            var warrior = Send(sim, mainHand, offHand);
            sim.SetControlMode(warrior, ControlMode.Auto);

            AssertFights(sim, warrior, FightTicks, blows);
        }

        /// <summary>Another weapon in the middle of the fight, the next blows are that weapon's.</summary>
        [TestCase(Sword, null, GreatAxe, new[] { DoubleStrike }, new[] { Cleave, Rend, CrushingBlow })]
        [TestCase(Sword, Sword, Greatsword, new[] { DoubleStrike }, new[] { DoubleStrike, CrushingBlow })]
        [TestCase(GreatAxe, null, Sword, new[] { Cleave, Rend, CrushingBlow }, new[] { DoubleStrike })]
        public void Autobattle_WeaponSwapped_TheOthersBlows(string mainHand, string? offHand, string other, string[] before, string[] after)
        {
            using var sim = NewSim(Content());
            var warrior = Send(sim, mainHand, offHand);
            sim.Give(warrior, other, 1);
            sim.SetControlMode(warrior, ControlMode.Auto);
            AssertFights(sim, warrior, FightTicks / 2, before);

            var bag = sim.EntityManager.GetBuffer<InventorySlot>(warrior).AsNativeArray().ToArray();
            sim.MoveItem(sim.InventoryOf(warrior), System.Array.FindIndex(bag, slot => slot.ItemId == new ContentId(other)), sim.EquipmentOf(warrior), MainHand);

            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(warrior)[MainHand].ItemId, Is.EqualTo(new ContentId(other)), "precondition: swapped");
            AssertFights(sim, warrior, FightTicks / 2, after);
        }

        /// <summary>It stands under the rats' bites with its auto-attack off and nothing looped, so each blow it strikes is a counter.</summary>
        [TestCase(Sword, Sword, true)]
        [TestCase(Sword, null, false)]
        [TestCase(Greatsword, null, false)]
        [TestCase(Axe, null, false)]
        public void Bitten_TwoSwordsAlone_ParryAndStrikeBack(string mainHand, string? offHand, bool isParrying)
        {
            var content = Content();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 100_000;
            using var sim = NewSim(content);
            var warrior = Send(sim, mainHand, offHand, isLooping: false);
            sim.SetAutoAttack(warrior, false);
            int bites = 0;
            int parries = 0;
            int counters = 0;
            uint lastSwing = sim.CurrentTick;

            for (int i = 0; i < FightTicks; i++)
            {
                sim.Tick();
                var hits = sim.Events<HitEvent>().Where(hit => hit.Target == warrior).ToArray();
                bites += hits.Length;
                parries += hits.Count(hit => hit.IsParried);
                var swing = sim.EntityManager.GetComponentData<Swing>(warrior);
                // The second blow of a pair starts anew.
                if (swing.StartTick > lastSwing && swing.HitIndex == 0)
                {
                    lastSwing = swing.StartTick;
                    counters++;
                }
            }

            TestContext.WriteLine($"{bites} bites, {parries} parried, {counters} struck back");
            Assert.That(bites, Is.GreaterThan(50), "precondition: bitten");
            Assert.That((parries > 0, counters > 0), Is.EqualTo((isParrying, isParrying)));
            Assert.That(counters, Is.LessThanOrEqualTo(parries));
        }

        [Test]
        public void TwoSwords_SameSeedSameState()
        {
            ulong first = HashOfFight();

            Assert.That(HashOfFight(), Is.EqualTo(first));
        }

        /// <summary>What it knows, with what level, its two swords and a bar with the blows of every weapon come back as they were, and so does its chance to parry.</summary>
        [Test]
        public void SavedAndLoaded_Alike()
        {
            string json;
            StatBlock stats;
            (ContentId, bool)[] bar;
            using (var original = NewSim(Content()))
            {
                var warrior = Send(original, Sword, Sword);
                original.Tick(2);
                stats = original.EntityManager.GetComponentData<FinalStats>(warrior).Value;
                bar = original.BarOf(warrior);
                json = original.WriteSave();
            }

            using var sim = NewSim(Content());

            sim.LoadAlike(json);
            sim.Tick();
            var loaded = sim.FindCharacter("warrior");
            Assert.That(sim.BarOf(loaded), Is.EqualTo(bar));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(loaded).Value, Is.EqualTo(stats));
            var parry = sim.EntityManager.GetComponentData<Parry>(loaded);
            Assert.That((parry.ChancePermille, parry.CounterPermille), Is.EqualTo((150, 500)));
        }

        /// <summary>
        /// So many ticks of its autobattle: besides basic attacks and cries it uses these blows and those of any blade, each of
        /// them, and never tries one it can't; with an enemy in reach of its basic attack it never waits longer than that attack's
        /// cooldown.
        /// </summary>
        private void AssertFights(SimTestWorld sim, Entity warrior, int ticks, string[] blows)
        {
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            var attackId = default(WeaponAttack).Of(new ContentId("warrior"), sim.EntityManager.GetBuffer<EquipmentSlot>(warrior), ref content);
            ref var attack = ref content.Skills[content.FindSkill(attackId)];
            var rules = sim.GetSingleton<CombatRules>();
            var stats = sim.EntityManager.GetComponentData<FinalStats>(warrior).Value;
            int cooldown = rules.CalculateCooldownTicks(attack.AtLevel(1).CooldownTicks, true, stats.AttackSpeed);
            var names = new ShippedContent().Create().Skills.ToDictionary(skill => new ContentId(skill.Key), skill => skill.Key);
            var uses = new Dictionary<string, int>();
            uint last = sim.CurrentTick;
            var place = sim.LocalPosition(warrior);
            int idle = 0;
            int longestIdle = 0;
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                var swing = sim.EntityManager.GetComponentData<Swing>(warrior);
                // One of several hits starts anew for each.
                if (swing.StartTick > last && swing.HitIndex == 0)
                {
                    last = swing.StartTick;
                    string name = names[swing.SkillId];
                    uses[name] = uses.GetValueOrDefault(name) + 1;
                }

                Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(warrior).Value, Is.Not.EqualTo(SkillUseResult.RequirementsNotMet), $"tick {i}");
                var previous = place;
                place = sim.LocalPosition(warrior);
                bool isBusy = sim.EntityManager.IsComponentEnabled<Swing>(warrior)
                    || sim.EntityManager.IsComponentEnabled<Charge>(warrior)
                    || (sim.EntityManager.IsComponentEnabled<MoveIntent>(warrior) && !place.Equals(previous));
                idle = isBusy || !IsEnemyWithin(sim, warrior, attack.AtLevel(1).Range) ? 0 : idle + 1;
                longestIdle = math.max(longestIdle, idle);
            }

            TestContext.WriteLine($"{string.Join(", ", uses.Select(use => $"{use.Key} {use.Value}"))}; idle beside an enemy for {longestIdle} ticks at most, the basic attack cools down for {cooldown}");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(warrior), Is.False, "it lives");
            Assert.That(uses.Keys.Where(name => name != names[attackId]).Except(Cries), Is.EquivalentTo(blows.Concat(AnyBlade)));
            Assert.That(uses.Keys, Has.Member(names[attackId]), "and its basic attack between them");
            Assert.That(longestIdle, Is.LessThan(cooldown));
        }

        /// <summary>A living enemy of the warrior's location: the others' positions are their own.</summary>
        private bool IsEnemyWithin(SimTestWorld sim, Entity warrior, float range)
        {
            using var enemies = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>(), ComponentType.Exclude<Dead>());
            enemies.SetSharedComponentFilter(sim.EntityManager.GetSharedComponent<LocationId>(warrior));
            var body = BodyOf(sim, warrior);
            return enemies.ToEntityArray(Unity.Collections.Allocator.Temp).ToArray().Any(enemy => body.EdgeDistanceTo(BodyOf(sim, enemy)) <= range);
        }

        private UnitBody BodyOf(SimTestWorld sim, Entity unit)
        {
            return new UnitBody(sim.LocalPosition(unit), sim.EntityManager.GetComponentData<BodyRadius>(unit).Value);
        }

        private ulong HashOfFight()
        {
            using var sim = NewSim(Content(), seed: 7);
            var warrior = Send(sim, Sword, Sword);
            sim.SetControlMode(warrior, ControlMode.Auto);
            int parries = 0;
            for (int i = 0; i < FightTicks; i++)
            {
                sim.Tick();
                parries += sim.Events<HitEvent>().Count(hit => hit.Target == warrior && hit.IsParried);
            }

            Assert.That(parries, Is.Positive, "precondition: it parried");
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>A grown warrior that knows everything, alone in the arena with these weapons, under manual control.</summary>
        private Entity Send(SimTestWorld sim, string mainHand, string? offHand, bool isLooping = true)
        {
            var warrior = sim.Hire("warrior", "warrior");
            sim.SetLevel(warrior, Grown);
            var content = new ShippedContent().Create();
            var definition = content.Classes.Find(candidate => candidate.Key == "warrior");
            int slot = 0;
            foreach (string key in definition.Skills.Concat(definition.Learnable.Select(learnable => learnable.Skill)))
            {
                var skill = content.Skills.Find(candidate => candidate.Key == key);
                sim.SetKnownLevel(warrior, key, skill.Raises.Count + 1);
                if (isLooping && !skill.IsPassive && !skill.IsToggle && key != definition.BasicAttackSkill)
                {
                    sim.PutOnBar(warrior, slot++, key, isLooped: true);
                }
            }

            if (!isLooping)
            {
                // The hire's own.
                sim.PutOnBar(warrior, 0);
            }

            sim.Equip(warrior, mainHand, MainHand);
            if (offHand != null)
            {
                sim.Equip(warrior, offHand, OffHand);
            }

            var group = sim.CreateGroup(warrior);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            sim.SetMana(warrior, sim.EntityManager.GetComponentData<FinalStats>(warrior).Value.MaxMana);
            Assert.That(sim.KnownLevel(warrior, ParrySkill), Is.EqualTo(1), "precondition: it knows Parry, whatever it holds");
            return warrior;
        }

        /// <summary>
        /// The shipped content with three rats in the arena that attack, outlive a few blows and come back. The warrior's mana never
        /// runs out, so that its weapon alone decides what it uses.
        /// </summary>
        private ContentDefinitions Content()
        {
            var shipped = new ShippedContent();
            var content = shipped.Create();
            shipped.UseTestMaps(content);
            shipped.AddFightingRats(content);
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 300;
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxMana = 10_000;
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions content, uint seed = 1)
        {
            return new SimTestWorld(content, seed, _config, ticks: 1);
        }
    }
}
