using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// On autobattle a looped consumable that restores health or mana, ready and needed, goes before every other looped slot
    /// (Yura, 2026-12-29). A hero with 100 health and mana, its thresholds 50% and 30%, stands beside a rat that stands still
    /// and that no test kills. Its skill bar is empty but for Whirlwind, looped in the first slot and ready, and what the test adds.
    /// </summary>
    public sealed class NeededPotionAutobattleTests
    {
        private const string Whirlwind = "whirlwind";
        private const string SecondWind = "second_wind";
        private const string ClearMind = "clear_mind";
        private const string Mend = "mend";
        private const string HealPotion = "heal_potion";
        private const string ManaPotion = "mana_potion";
        private const string Bandage = "bandage";
        private const string RagePotion = "rage_potion";
        private const string DrinkHeal = "drink_heal";
        private const string DrinkMana = "drink_mana";
        private const string DrinkBandage = "drink_bandage";
        private const string DrinkRage = "drink_rage";
        private const int HealThreshold = 50;
        private const int ManaThreshold = 30;
        private const int Given = 3;
        /// <summary>A few decisions, fewer than any cooldown here but the basic attack's.</summary>
        private const int Ticks = 8;

        [TestCase(HealPotion, DrinkHeal)]
        [TestCase(Bandage, DrinkBandage)]
        [TestCase(ManaPotion, DrinkMana)]
        public void Needed_RightOfReadyAttack_GoesFirst(string potion, string drink)
        {
            using var sim = Fight(out var hero);
            Loop(sim, hero, 1, potion);
            SetBoth(sim, hero, HealThreshold - 1, ManaThreshold - 1);

            Assert.That(Swings(sim, hero).Take(2), Is.EqualTo(Ids(drink, Whirlwind)));
            Assert.That(sim.CountOf(hero, potion), Is.EqualTo(Given - 1));
        }

        [TestCase(HealPotion, DrinkHeal)]
        [TestCase(ManaPotion, DrinkMana)]
        public void Needed_OnAnotherPage_GoesFirst(string potion, string drink)
        {
            using var sim = Fight(out var hero);
            Loop(sim, hero, sim.EntityManager.GetBuffer<SkillBarSlot>(hero).Length - 1, potion);
            SetBoth(sim, hero, HealThreshold - 1, ManaThreshold - 1);

            Assert.That(Swings(sim, hero)[0], Is.EqualTo(Id(drink)));
        }

        [Test]
        public void BothNeeded_EarlierSlotFirst_ThenTheAttack([Values] bool isManaFirst)
        {
            using var sim = Fight(out var hero);
            Loop(sim, hero, 1, isManaFirst ? ManaPotion : HealPotion);
            Loop(sim, hero, 2, isManaFirst ? HealPotion : ManaPotion);
            SetBoth(sim, hero, HealThreshold - 1, ManaThreshold - 1);

            Assert.That(Swings(sim, hero).Take(3), Is.EqualTo(isManaFirst ? Ids(DrinkMana, DrinkHeal, Whirlwind) : Ids(DrinkHeal, DrinkMana, Whirlwind)));
        }

        /// <summary>Only what is low is drunk for: the other potion, in an earlier slot, stays.</summary>
        [Test]
        public void OneNeeded_TheOthersPotionStays([Values] bool isManaLow)
        {
            using var sim = Fight(out var hero);
            Loop(sim, hero, 1, isManaLow ? HealPotion : ManaPotion);
            Loop(sim, hero, 2, isManaLow ? ManaPotion : HealPotion);
            SetBoth(sim, hero, isManaLow ? 100 : HealThreshold - 1, isManaLow ? ManaThreshold - 1 : 100);

            Assert.That(Swings(sim, hero).Take(2), Is.EqualTo(Ids(isManaLow ? DrinkMana : DrinkHeal, Whirlwind)));
            Assert.That(sim.CountOf(hero, isManaLow ? HealPotion : ManaPotion), Is.EqualTo(Given));
        }

        [TestCase(HealThreshold, ManaThreshold)]
        [TestCase(HealThreshold + 1, ManaThreshold + 1)]
        public void NotBelowThreshold_AttackGoesFirst(int health, int mana)
        {
            using var sim = Fight(out var hero);
            Loop(sim, hero, 1, HealPotion);
            Loop(sim, hero, 2, ManaPotion);
            SetBoth(sim, hero, health, mana);

            Assert.That(Swings(sim, hero)[0], Is.EqualTo(Id(Whirlwind)));
            Assert.That((sim.CountOf(hero, HealPotion), sim.CountOf(hero, ManaPotion)), Is.EqualTo((Given, Given)));
        }

        [Test]
        public void OnCooldown_AttackGoes()
        {
            using var sim = Fight(out var hero);
            Loop(sim, hero, 1, HealPotion);
            SetBoth(sim, hero, HealThreshold - 1, 100);
            Assert.That(sim.SkillsSwung(hero, 1), Is.EqualTo(Ids(DrinkHeal)), "precondition: its cooldown runs");
            SetBoth(sim, hero, HealThreshold - 1, 100);

            Assert.That(Swings(sim, hero)[0], Is.EqualTo(Id(Whirlwind)));
            Assert.That(sim.CountOf(hero, HealPotion), Is.EqualTo(Given - 1));
        }

        [Test]
        public void NoneLeft_AttackGoes()
        {
            using var sim = Fight(out var hero);
            sim.PutOnBar(hero, 1, itemKey: HealPotion, isLooped: true);
            SetBoth(sim, hero, HealThreshold - 1, 100);

            Assert.That(Swings(sim, hero)[0], Is.EqualTo(Id(Whirlwind)));
        }

        /// <summary>A buff potion waits for its slot's turn, however low its user is.</summary>
        [Test]
        public void BuffPotion_KeepsTheSlotOrder()
        {
            using var sim = Fight(out var hero);
            Loop(sim, hero, 1, RagePotion);
            SetBoth(sim, hero, HealThreshold - 1, ManaThreshold - 1);

            Assert.That(Swings(sim, hero).Take(2), Is.EqualTo(Ids(Whirlwind, DrinkRage)));
        }

        /// <summary>A class's own heal or mana skill, left of the attack, gives way to the potion on its right.</summary>
        [TestCase(SecondWind, HealPotion, DrinkHeal)]
        [TestCase(ClearMind, ManaPotion, DrinkMana)]
        public void OwnRestoringSkill_LeftOfThePotion_PotionGoesFirst(string skill, string potion, string drink)
        {
            using var sim = Fight(out var hero);
            sim.PutOnBar(hero, 0, skill, isLooped: true);
            Loop(sim, hero, 1, potion);
            SetBoth(sim, hero, HealThreshold - 1, ManaThreshold - 1);

            Assert.That(Swings(sim, hero)[0], Is.EqualTo(Id(drink)));
        }

        /// <summary>A healer that is low drinks before it heals a friend who is lower still.</summary>
        [Test]
        public void HealForAWoundedFriend_LeftOfThePotion_PotionGoesFirst()
        {
            using var sim = Fight(out var hero, out var friend);
            sim.PutOnBar(hero, 0, Mend, isLooped: true);
            Loop(sim, hero, 1, HealPotion);
            SetBoth(sim, hero, HealThreshold - 1, 100);
            sim.EntityManager.SetHealth(friend, 10);

            Assert.That(Swings(sim, hero).Take(2), Is.EqualTo(Ids(DrinkHeal, Mend)));
            Assert.That(sim.EntityManager.HealthOf(friend), Is.GreaterThan(10), "the friend is healed");
        }

        /// <summary>Without a potion such a skill keeps its slot's turn.</summary>
        [Test]
        public void OwnRestoringSkill_NoPotion_KeepsTheSlotOrder([Values(SecondWind, ClearMind)] string skill, [Values] bool isLeftOfTheAttack)
        {
            using var sim = Fight(out var hero);
            sim.PutOnBar(hero, 0, isLeftOfTheAttack ? skill : Whirlwind, isLooped: true);
            sim.PutOnBar(hero, 1, isLeftOfTheAttack ? Whirlwind : skill, isLooped: true);
            SetBoth(sim, hero, HealThreshold - 1, ManaThreshold - 1);

            Assert.That(Swings(sim, hero).Take(2), Is.EqualTo(isLeftOfTheAttack ? Ids(skill, Whirlwind) : Ids(Whirlwind, skill)));
        }

        [TestCase(HealPotion, DrinkHeal)]
        [TestCase(ManaPotion, DrinkMana)]
        public void NotLooped_NotDrunk(string potion, string drink)
        {
            using var sim = Fight(out var hero);
            sim.Give(hero, potion, Given);
            sim.PutOnBar(hero, 1, itemKey: potion);
            SetBoth(sim, hero, HealThreshold - 1, ManaThreshold - 1);

            var swings = Swings(sim, hero);

            Assert.That(swings[0], Is.EqualTo(Id(Whirlwind)));
            Assert.That(swings, Has.No.Member(Id(drink)));
            Assert.That(sim.CountOf(hero, potion), Is.EqualTo(Given));
        }

        private SimTestWorld Fight(out Entity hero)
        {
            return Fight(out hero, out _);
        }

        /// <param name="friend">Of the hero's group, with an empty skill bar.</param>
        private SimTestWorld Fight(out Entity hero, out Entity friend)
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            content.Skills.Add(new SkillDefinition { Key = ClearMind, Target = SkillTarget.Self, CooldownTicks = 300, ManaPercent = 25 });
            content.Skills.Add(new SkillDefinition { Key = Mend, Target = SkillTarget.Ally, Range = 6f, CooldownTicks = 300, HealAmount = 10 });
            var sim = new SimTestWorld(content, decisions: false);
            try
            {
                hero = sim.Hire("hero", "warrior");
                friend = sim.Hire("friend", "warrior");
                foreach (string skill in new[] { Whirlwind, SecondWind, ClearMind, Mend })
                {
                    sim.SetKnownLevel(hero, skill, 1);
                }

                foreach (var character in new[] { hero, friend })
                {
                    var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
                    for (int slot = 0; slot < bar.Length; slot++)
                    {
                        bar[slot] = default;
                    }
                }

                sim.PutOnBar(hero, 0, Whirlwind, isLooped: true);
                sim.SendGroup(sim.CreateGroup(hero, friend), "arena");
                sim.SpawnEnemy("rat", "arena", sim.LocalPosition(hero) + new float2(1f, 0f));
                sim.Tick();
                sim.EnableSystem<CharacterDecisionSystem>();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>Gives the hero some of the consumable and loops it in the slot.</summary>
        private void Loop(SimTestWorld sim, Entity hero, int slot, string item)
        {
            sim.Give(hero, item, Given);
            sim.PutOnBar(hero, slot, itemKey: item, isLooped: true);
        }

        private void SetBoth(SimTestWorld sim, Entity hero, int health, int mana)
        {
            sim.EntityManager.SetHealth(hero, health);
            sim.SetMana(hero, mana);
        }

        private List<ContentId> Swings(SimTestWorld sim, Entity hero)
        {
            return sim.SkillsSwung(hero, Ticks);
        }

        private ContentId[] Ids(params string[] keys)
        {
            return keys.Select(Id).ToArray();
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
