using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>What a skill, an effect or a consumable gives, written from the test content at 10 ticks a second.</summary>
    public sealed class ContentFactsTests
    {
        private SimTestWorld _sim = null!;
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private ContentFacts _facts = null!;

        /// <summary>The shipped config without the move speed's stat line, and the shipped catalog.</summary>
        [SetUp]
        public void SetUp()
        {
            _config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath));
            try
            {
                _config.StatLines = _config.StatLines.Where(line => line.Stat != StatType.MoveSpeed).ToArray();
                _sim = new SimTestWorld(Content(), decisions: false);
                _assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
                _facts = new ContentFacts(_sim.World, _config, _assets);
                _facts.Read();
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _sim?.Dispose();
            _sim = null!;
            Object.DestroyImmediate(_config);
        }

        /// <summary>
        /// A set's steps (Plan 06 M2 Task 6), one text each in the content's order, so a step's index is the one
        /// WornSets.IsReached takes: its piece count and its modifiers, named by the stat lines.
        /// </summary>
        [Test]
        public void SetSteps_InContentOrder_PiecesAndModifiers()
        {
            Assert.That(_facts.SetSteps(Id(ClothSetContent.Set)), Is.EqualTo(new[] { "2 pieces: <nobr>Physical defense +1</nobr>", "4 pieces: <nobr>Magic defense +1</nobr>, <nobr>Max health +10</nobr>" }));
            Assert.That(_facts.SetSteps(Id("no_such_set")), Is.Empty);
        }

        /// <summary>
        /// A base stat's tooltip: its description, then what a point does to each stat it multiplies, by the rules' numbers and
        /// the stat lines' names. Rules that change after the first read are read again.
        /// </summary>
        [Test]
        public void BaseStat_WhatAPointGives_FromTheRules()
        {
            var rules = _sim.GetSingleton<StatRules>();
            rules.NeutralBaseStat = 20;
            rules.StrengthAttackPermille = 45;
            _sim.SetSingleton(rules);
            _facts.Read();

            Assert.That(_facts.BaseStat(StatType.Strength).Split('\n'), Is.EqualTo(new[]
            {
                DescriptionOf(StatType.Strength),
                "Each point above 20 adds, each below takes away (of total):",
                "Physical attack 4.5%",
                "Basic crit power 1%",
                "Physical crit power 1%",
            }));
            Assert.That(_facts.BaseStat(StatType.Vitality), Does.EndWith("\nMax health 3%"));
            Assert.That(_facts.BaseStat(StatType.Attack), Is.Empty, "no base stat");
        }

        /// <summary>A share of 0 is no line, and a base stat without any says only what it is.</summary>
        [Test]
        public void BaseStat_SharesOfZero_LeftOut()
        {
            var rules = _sim.GetSingleton<StatRules>();
            rules.StrengthCritPowerPermille = 0;
            rules.VitalityMaxHpPermille = 0;
            _sim.SetSingleton(rules);
            _facts.Read();

            Assert.That(_facts.BaseStat(StatType.Strength), Does.EndWith("(of total):\nPhysical attack 3%"));
            Assert.That(_facts.BaseStat(StatType.Vitality), Is.EqualTo(DescriptionOf(StatType.Vitality)));
        }

        private string DescriptionOf(StatType stat)
        {
            return _config.StatLines.Single(line => line.Stat == stat).Description;
        }

        [Test]
        public void Skill_Attack_DamagePercentRangeCooldown()
        {
            AssertLines(_facts.Skill(Id("whirlwind")), "Physical damage 150%", "Range 0.5", "Cooldown 10 s");
        }

        /// <summary>
        /// A skill's damage is short (Yura, 2026-12-26): its type and percent, of a hybrid a line for each
        /// type. The type is the attack the part scales with, not the skill's kind (spark is a magic one).
        /// </summary>
        [Test]
        public void Skill_Damage_TypeByTheAttack()
        {
            AssertLines(_facts.Skill(Id("bolt")), "Magic damage 100%", "Range 0.5", "Cooldown 2 s");
            AssertLines(_facts.Skill(Id("hybrid_strike")), "Physical damage 100%", "Magic damage 50%", "Range 0.5", "Cooldown 2 s");
            AssertLines(_facts.Skill(Id("spark")), "Physical damage 100%", "Range 0.5", "Cooldown 2 s");
        }

        /// <summary>
        /// A shot's range is the character's where the tooltip knows one: the skill's own and
        /// the character's ShotRange (in tenths of a tile), as the simulation adds them (CombatRules.ReachOf). A blow's range
        /// has no such bonus.
        /// </summary>
        [Test]
        public void Shot_Tooltip_RangeWithBonus()
        {
            var aimed = Id("aimed_shot");
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";

            AssertLines(_facts.Skill(aimed), "Physical damage 400%", "Range 6", "Costs 10 mana", "Cooldown 8 s");
            AssertLines(_facts.Skill(aimed, 1, shotRange: 10), "Physical damage 400%", "Range 7", "Costs 10 mana", "Cooldown 8 s");
            AssertLines(_facts.Skill(aimed, 2, lacksMana: true, shotRange: 15), "Physical damage 440%", "Range 7.5", $"{warning}Costs 10 mana</color>", "Cooldown 8 s");
            Assert.That(_facts.Skill(aimed, 9, shotRange: 10), Is.EqualTo(_facts.Skill(aimed, 2, shotRange: 10)), "cut to the maximum");

            Assert.That(_facts.Skill(Id("whirlwind"), 1, shotRange: 10), Is.SameAs(_facts.Skill(Id("whirlwind"))), "a blow reaches as far");
            Assert.That(_facts.Skill(Id("nothing"), 1, shotRange: 10), Is.Empty);
        }

        /// <summary>
        /// An area skill says whom it hits, how far and, with a cap, how many.
        /// </summary>
        [Test]
        public void Area_Tooltip()
        {
            AssertLines(_facts.Skill(Id(AreaContent.Spin)), "Hits every enemy around", "Physical damage 100%", "Radius 1", "Cooldown 1 s");
            AssertLines(_facts.Skill(Id(AreaContent.Blast)), "Hits every enemy within 1 of the target", "Physical damage 100%", "Range 3", "Cooldown 1 s");
            AssertLines(_facts.Skill(Id(AreaContent.Sweep)), "Hits every enemy in front", "Physical damage 100%", "Range 2, 90 degrees wide", "Cooldown 1 s");
            AssertLines(_facts.Skill(Id("great_spin")), "Hits every enemy around", "Up to 5 targets", "Physical damage 80%", "Radius 1.5", "Cooldown 8 s");
            AssertLines(_facts.Skill(Id("great_blast")), "Hits every enemy within 1.5 of the target", "Up to 5 targets", "Physical damage 80%", "Range 3", "Cooldown 8 s");
            AssertLines(_facts.Skill(Id("great_spin"), 2), "Hits every enemy around", "Up to 5 targets", "Physical damage 95%", "Radius 1.5", "Cooldown 8 s");
        }

        /// <summary>Several hits are a count before each one's percent, alone when they deal no damage (Plan 06 M6).</summary>
        [Test]
        public void Hits_Tooltip()
        {
            AssertLines(_facts.Skill(Id("twin_strike")), "Physical damage 2 x 100%", "Range 0.5", "Cooldown 6 s");
            AssertLines(_facts.Skill(Id("twin_strike"), 2), "Physical damage 2 x 120%", "Range 0.5", "Cooldown 6 s");
            AssertLines(_facts.Skill(Id("triple_spin")), "Hits every enemy around", "Physical damage 3 x 100%", "Magic damage 3 x 50%", "Radius 1", "Cooldown 6 s");
            AssertLines(_facts.Skill(Id("twin_poison")), "2 hits", "Physical damage 30% per second", "Duration 5 s", "Range 0.5", "Cooldown 6 s");
        }

        /// <summary>
        /// An upgrade says its own bonus, then what it gives its skill, by the skill's own name, and what it makes it be called;
        /// one without a new name says none (Plan 06 M6).
        /// </summary>
        [Test]
        public void Upgrade_NamesItsSkill()
        {
            AssertLines(_facts.Skill(Id("second_spin")), "Physical attack +2", "Blade storm: 1 more hit", "Blade storm: becomes Double blade storm");
            AssertLines(_facts.Skill(Id("bursting_shot")), "Basic crit chance +2.0%", "Physical crit chance +2.0%", "Magic crit chance +2.0%", "Power shot: also hits enemies within 1 of the target", "Power shot: becomes Bursting power shot");
            AssertLines(_facts.Skill(Id("great_upgrade")), "Double strike: 2 more hits", "Double strike: its area reaches 0.5 farther");
            AssertLines(_facts.Skill(Id("fire_shot")), "Power shot: Physical damage 30% per second for 5\u00A0s");
            AssertLines(_facts.Skill(Id("fire_spin")), "Blade storm: Physical damage 30% per second (50% chance) for 5\u00A0s");
        }

        /// <summary>
        /// The upgraded skill's lines with what the character's working upgrades add, on every level, beside the shot range
        /// and the missing mana.
        /// </summary>
        [Test]
        public void UpgradedSkill_ShowsWorkingUpgrades()
        {
            var storm = Id("blade_storm");
            var shot = Id("power_shot");
            var twice = new SkillBonus { Hits = 1 };
            var burst = new SkillBonus { AreaRadius = 1f };
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";

            AssertLines(_facts.Skill(storm, bonus: twice), "Hits every enemy around", "Physical damage 2 x 80%", "Radius 1", "Costs 12 mana", "Cooldown 8 s");
            AssertLines(_facts.Skill(storm, 2, bonus: twice), "Hits every enemy around", "Physical damage 2 x 95%", "Radius 1", "Costs 12 mana", "Cooldown 8 s");
            AssertLines(_facts.Skill(storm, lacksMana: true, bonus: twice), "Hits every enemy around", "Physical damage 2 x 80%", "Radius 1", $"{warning}Costs 12 mana</color>", "Cooldown 8 s");
            AssertLines(_facts.Skill(shot, bonus: burst), "Hits every enemy within 1 of the target", "Physical damage 400%", "Range 6", "Cooldown 8 s");
            AssertLines(_facts.Skill(shot, shotRange: 10, bonus: burst), "Hits every enemy within 1 of the target", "Physical damage 400%", "Range 7", "Cooldown 8 s");
            AssertLines(_facts.Skill(Id("double_strike"), bonus: new SkillBonus { Hits = 2, AreaRadius = 0.5f }), "Hits every enemy within 1.5 of the target", "Physical damage 4 x 100%", "Range 0.5", "Cooldown 6 s");
            Assert.That(_facts.Skill(Id("nothing"), bonus: twice), Is.Empty);
        }

        /// <summary>The effect an upgrade adds stands where the skill's own does, after that one, each with its duration.</summary>
        [Test]
        public void UpgradedSkill_ShowsAddedEffect()
        {
            var fire = new SkillBonus { EffectUpgradeId = Id("fire_shot") };

            AssertLines(_facts.Skill(Id("power_shot"), bonus: fire), "Physical damage 400%", "Physical damage 30% per second", "Duration 5 s", "Range 6", "Cooldown 8 s");
            AssertLines(_facts.Skill(Id("weakening_shot"), bonus: fire), "Physical damage 100%", "Physical defense -2", "Duration 4 s", "Physical damage 30% per second", "Duration 5 s", "Range 6", "Cooldown 8 s");
        }

        /// <summary>
        /// What a character brings (SkillUser): an upgrade counts while its own requirements are met, every one of a skill
        /// together, and one whose gear is off leaves the skill's own lines.
        /// </summary>
        [Test]
        public void UpgradedSkill_GearOff_ShowsOwn()
        {
            var hero = _sim.Hire("hero", "warrior");
            var storm = Id("blade_storm");
            string own = _facts.Skill(storm);
            _sim.SetKnownLevel(hero, "second_spin", 1);
            _sim.SetKnownLevel(hero, "sword_spin", 1);
            _sim.SetKnownLevel(hero, "bursting_shot", 1);

            Assert.That(UserOf(hero).BonusOf(storm), Is.EqualTo(new SkillBonus { Hits = 1 }), "no sword");
            Assert.That(UserOf(hero).BonusOf(Id("power_shot")), Is.EqualTo(new SkillBonus { AreaRadius = 1f }));
            Assert.That(UserOf(hero).BonusOf(Id("whirlwind")).IsNone, Is.True, "not upgraded");
            var withoutSword = UserOf(hero);
            _sim.Equip(hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));

            Assert.That(UserOf(hero).BonusOf(storm), Is.EqualTo(new SkillBonus { Hits = 3 }), "both");
            Assert.That(UserOf(hero).Equals(withoutSword), Is.False, "the tooltips are told");
            Assert.That(UserOf(hero).Equals(UserOf(hero)), Is.True);

            var other = _sim.Hire("other", "warrior");
            _sim.SetKnownLevel(other, "sword_spin", 1);
            Assert.That(_facts.Skill(storm, bonus: UserOf(other).BonusOf(storm)), Is.SameAs(own));
        }

        /// <summary>A range with a bonus is written from the content of the last read, and once; without the content the skill's own range is said.</summary>
        [Test]
        public void Shot_RangeWithBonus_FollowsTheContent()
        {
            var aimed = Id("aimed_shot");
            string before = _facts.Skill(aimed, 1, shotRange: 10);
            Assert.That(_facts.Skill(aimed, 1, shotRange: 10), Is.SameAs(before), "written once");
            var entityManager = _sim.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            entityManager.DestroyEntity(query.GetSingletonEntity());
            _facts.Read();
            Assert.That(_facts.Skill(aimed, 1, shotRange: 10), Is.SameAs(before), "kept while the content is missing");
            Assert.That(_facts.Skill(aimed, 1, shotRange: 20), Does.Contain("Range 6"), "nothing to write another from");

            var content = Content();
            content.Skills.Find(skill => skill.Key == "aimed_shot").Range = 4f;
            var blob = new ContentBlobBuilder().Build(content);
            try
            {
                entityManager.AddComponentData(entityManager.CreateEntity(), new ContentDatabase { Blob = blob });
                _facts.Read();

                Assert.That(_facts.Skill(aimed, 1, shotRange: 10), Does.Contain("Range 5"));
                Assert.That(_facts.Skill(aimed, 1, shotRange: 25), Does.Contain("Range 6.5"));
            }
            finally
            {
                entityManager.DestroyEntity(query.GetSingletonEntity());
                blob.Dispose();
            }
        }

        /// <summary>A passive's shot range reads in tiles, as the stats window has it, not in the stat's tenths.</summary>
        [Test]
        public void Skill_ShotRangePassive_SaysTiles()
        {
            AssertLines(_facts.Skill(Id("far_sight")), "Shot range +1 tile");
        }

        [Test]
        public void Skill_GroupBuff_EffectModifierDurationRadius()
        {
            AssertLines(_facts.Skill(Id("battle_cry")), "Physical attack +20%", "Duration 10 s", "Radius 6", "Cooldown 15 s");
        }

        [Test]
        public void Skill_SelfHeal_PercentAndAmount()
        {
            AssertLines(_facts.Skill(Id("second_wind")), "Restores 30% of maximum health", "Cooldown 30 s");
            AssertLines(_facts.Skill(Id("mend")), "Restores 10% of maximum health and 5 health", "Cooldown 30 s");
            AssertLines(_facts.Use(Id("bandage")), "Restores 30 health", "Cooldown 3 s");
        }

        /// <summary>A heal that grows with its user's magic attack says so (Plan 06 M7), with the other parts before it, on every level.</summary>
        [Test]
        public void Skill_Heal_PercentOfMagicAttack()
        {
            AssertLines(_facts.Skill(Id("magic_heal"), 1), "Restores 150% of magic attack as health", "Range 5", "Costs 15 mana", "Cooldown 3 s");
            AssertLines(_facts.Skill(Id("magic_heal"), 2), "Restores 180% of magic attack as health", "Range 5", "Costs 15 mana", "Cooldown 3 s");
            AssertLines(_facts.Skill(Id("full_heal")), "Restores 10% of maximum health and 5 health and 150% of magic attack as health", "Cooldown 30 s");
        }

        [Test]
        public void Skill_DebuffWithChance_DamagePerSecondAndChance()
        {
            AssertLines(_facts.Skill(Id("poison_bite")), "Physical damage 50%", "Physical damage 30% per second (50% chance)", "Duration 5 s", "Range 0.5", "Cooldown 5 s");
        }

        [Test]
        public void Skill_DebuffWithModifierAndDamage_OneLine()
        {
            AssertLines(_facts.Skill(Id("throw_flask")), "Physical defense -2, Physical damage 40% per second", "Duration 3 s", "Range 3", "Cooldown 1 s");
        }

        [Test]
        public void Skill_Passive_ModifiersAndSlots()
        {
            // The stat's name is the stats window's, UiConfig.StatLines.
            AssertLines(_facts.Skill(Id("toughness")), "Max health +10%");
            AssertLines(_facts.Skill(Id("pack_mule")), "Inventory +10 slots");
            // A permille stat: flat as the stats window writes it, its percent "of total"; a stat without a line by its enum name.
            AssertLines(_facts.Skill(Id("keen_eye")), "Basic crit chance +2.5%", "Basic crit chance +10% of total", "MoveSpeed +3");
        }

        [Test]
        public void ContentFacts_PairedWeapons_NamesThem()
        {
            AssertLines(_facts.Skill(Id("dual_wield")), "A second weapon fits the off hand: one-handed sword.");
        }

        [Test]
        public void ContentFacts_ShieldBeside_NamesTheWeapons()
        {
            AssertLines(_facts.Skill(Id("spear_guard")), "A shield fits the off hand beside: spear.");
            AssertLines(_facts.Skill(Id("great_guard")), "A shield fits the off hand beside: two-handed sword, spear.");
        }

        /// <summary>A chance as a debuff's; a parry without a counter says nothing of one.</summary>
        [Test]
        public void ContentFacts_Parry_ItsChances()
        {
            AssertLines(_facts.Skill(Id(TestContent.Parry)), "Parries a blow (15% chance)", "Strikes back after a parry (50% chance)");
            AssertLines(_facts.Skill(Id("plain_parry")), "Parries a blow (2.5% chance)");
        }

        [Test]
        public void Skill_CooldownNotWhole_OneDecimal()
        {
            AssertLines(_facts.Skill(Id("jab")), "Physical damage 80%", "Range 1.2", "Cooldown 2.5 s");
        }

        [Test]
        public void Use_HealPotion_RestoresAndCooldown_NoRange()
        {
            AssertLines(_facts.Use(Id("heal_potion")), "Restores 40% of maximum health", "Cooldown 3 s");
            AssertLines(_facts.Use(Id("mana_potion")), "Restores 40% of maximum mana", "Cooldown 3 s");
            AssertLines(_facts.Use(Id("rage_potion")), "Physical attack +30%", "Duration 20 s", "Cooldown 3 s");
            // A use skill's reach is no part of a use.
            AssertLines(_facts.Use(Id("war_horn")), "Physical attack +20%", "Duration 10 s", "Cooldown 1 s");
        }

        /// <summary>Whoever reads the scroll goes to the body, so its range is said, unlike another use skill's.</summary>
        [Test]
        public void Use_ResurrectionScroll_NamesItsRange()
        {
            AssertLines(_facts.Use(Id(ReviveContent.Scroll)), "Raises a dead member of the group with 30% of health and mana", "Range 2", "Cooldown 60 s");
        }

        /// <summary>How a bow's shot goes, in a skill's lines without its damage (Yura, 2026-12-26) and its cooldown, which the bow's attack speed changes; nothing for another item.</summary>
        [Test]
        public void BasicAttack_Bow_RangeOnly()
        {
            AssertLines(_facts.BasicAttack(Id(BowContent.ShortBow)), "Range 5.5");
            Assert.That(_facts.BasicAttack(Id("iron_sword")), Is.Empty);
            Assert.That(_facts.BasicAttack(Id("no_such_item")), Is.Empty);
        }

        /// <summary>A spear's blow as a bow's shot: how far it reaches is what it has over the class's own.</summary>
        [Test]
        public void BasicAttack_Spear_RangeOnly()
        {
            using var sim = new SimTestWorld(new TestContent().CreateWithGuardian(), decisions: false);
            var facts = new ContentFacts(sim.World, _config, _assets);
            facts.Read();

            AssertLines(facts.BasicAttack(Id(TestContent.Spear)), "Range 0.9");
        }

        [Test]
        public void Use_ItemWithoutUseSkill_WritesNothing()
        {
            Assert.That(_facts.Use(Id("rat_tail")), Is.Empty);
            Assert.That(_facts.Use(Id("iron_sword")), Is.Empty);
        }

        [Test]
        public void Effect_ModifiersAndDamage_NoDuration()
        {
            AssertLines(_facts.Effect(Id("battle_cry_fx")), "Physical attack +20%");
            AssertLines(_facts.Effect(Id("poison")), "Physical damage 30% per second");
            AssertLines(_facts.Effect(Id("burn")), "Physical defense -2", "Physical damage 40% per second");
        }

        /// <summary>A taunt (Plan 06 M7): first whom the enemy attacks, then what it loses; the skill's lines are an area skill's.</summary>
        [Test]
        public void Taunt_Tooltip()
        {
            var taunt = Id(TauntContent.Taunt);
            AssertLines(_facts.Effect(Id(TauntContent.Taunted)), "Attacks only the taunter", "Damage dealt -50%");
            AssertLines(_facts.Effect(Id(TauntContent.Taunted), 120, 0), "Attacks only the taunter", "Damage dealt -60%");
            AssertLines(_facts.Skill(taunt), "Hits every enemy around", "Attacks only the taunter, Damage dealt -50%", "Duration 6 s", "Radius 4", "Cooldown 15 s");
            AssertLines(_facts.Skill(taunt, 2), "Hits every enemy around", "Attacks only the taunter, Damage dealt -50%", "Duration 6 s", "Radius 4", "Cooldown 13 s");
        }

        /// <summary>A stun (Plan 06 M8), sure on every hit; and the stat that shortens it, named by its line.</summary>
        [Test]
        public void Stun_Tooltip()
        {
            AssertLines(_facts.Effect(Id(StunContent.Stunned)), "Can't do anything");
            AssertLines(_facts.Skill(Id(StunContent.Bash)), "Physical damage 100%", "Can't do anything", "Duration 1.5 s", "Range 1", "Cooldown 4 s");
            AssertLines(_facts.Effect(Id("steadfast_fx")), "Resistance +25%");
        }

        /// <summary>A shot's magic part (Plan 07 M1), a percent named by its stat line, at the effect's own strength and a raised one.</summary>
        [Test]
        public void ShotMagic_Tooltip()
        {
            AssertLines(_facts.Effect(Id("shot_charm_fx")), "Shot's magic part +60%");
            AssertLines(_facts.Effect(Id("shot_charm_fx"), 130, 0), "Shot's magic part +78%");
        }

        /// <summary>A knockback (Plan 06 M8), the same on every level.</summary>
        [Test]
        public void Push_Tooltip()
        {
            var wave = Id(PushContent.Wave);
            AssertLines(_facts.Skill(wave), "Hits every enemy around", "Pushes 2.5 away", "Radius 2", "Cooldown 12 s");
            AssertLines(_facts.Skill(wave, 2), "Hits every enemy around", "Pushes 2.5 away", "Radius 2", "Cooldown 10 s");
            AssertLines(_facts.Skill(Id(PushContent.Shove)), "Physical damage 100%", "Pushes 1 away", "Range 1", "Cooldown 1 s");
        }

        /// <summary>
        /// How long a skill is cast at a speed of 100, before the cooldown (Yura, 2026-12-29); an instant one, and the shot on a bow's
        /// card (<see cref="BasicAttack_Bow_RangeOnly"/>), say nothing.
        /// </summary>
        [Test]
        public void Cast_Tooltip()
        {
            AssertLines(_facts.Skill(Id("long_spell")), "Magic damage 100%", "Range 5", "Costs 10 mana", "Cast 4 s", "Cooldown 6 s");
            AssertLines(_facts.Skill(Id("long_blow")), "Physical damage 100%", "Range 1", "Cast 0.5 s", "Cooldown 6 s");
            AssertLines(_facts.Use(Id("slow_potion")), "Restores 5 health", "Cooldown 1 s");
        }

        /// <summary>A charge (Plan 06 M8): its range from and to; its levels only reach farther. No cast time: that of its blow would hide the run before it.</summary>
        [Test]
        public void Charge_Tooltip()
        {
            var charge = Id(ChargeContent.Charge);
            AssertLines(_facts.Skill(charge), "Physical damage 100%", "Can't do anything", "Duration 1.5 s", "Range 2 to 6", "Costs 10 mana", "Cooldown 12 s");
            AssertLines(_facts.Skill(charge, 2), "Physical damage 100%", "Can't do anything", "Duration 1.5 s", "Range 2 to 7", "Costs 10 mana", "Cooldown 12 s");
        }

        /// <summary>A skill that raises a dead member (Plan 06 M7); each level names its own percent.</summary>
        [Test]
        public void Resurrection_Tooltip()
        {
            var resurrection = Id(ReviveContent.Resurrection);
            AssertLines(_facts.Skill(resurrection), "Raises a dead member of the group with 30% of health and mana", "Range 5", "Costs 40 mana", "Cast 2 s", "Cooldown 60 s");
            AssertLines(_facts.Skill(resurrection, 2), "Raises a dead member of the group with 45% of health and mana", "Range 5", "Costs 40 mana", "Cast 2 s", "Cooldown 60 s");
        }

        /// <summary>
        /// A skill by its level (Plan 06 M3 Task 4): "Level 2" and what that level gives (its effect at the level's strength).
        /// A skill of one level has no level lines; a level past the maximum reads as the maximum.
        /// </summary>
        [Test]
        public void Skill_Tooltip_ByLevel()
        {
            AssertLines(_facts.SkillLevel(Id("whirlwind"), 2), "Level 2");
            AssertLines(_facts.Skill(Id("whirlwind"), 2), "Physical damage 175%", "Range 0.5", "Cooldown 10 s");
            AssertLines(_facts.Skill(Id("whirlwind"), 1), "Physical damage 150%", "Range 0.5", "Cooldown 10 s");
            Assert.That(_facts.Skill(Id("whirlwind"), 1), Is.EqualTo(_facts.Skill(Id("whirlwind"))), "a skill not known: its level 1");

            AssertLines(_facts.Skill(Id("battle_cry"), 2), "Physical attack +30%", "Duration 10 s", "Radius 6", "Cooldown 15 s");

            Assert.That(_facts.SkillLevel(Id("pack_mule"), 1), Is.Empty, "one level");
            Assert.That(_facts.Skill(Id("whirlwind"), 9), Is.EqualTo(_facts.Skill(Id("whirlwind"), 3)), "cut to the maximum");
            Assert.That(_facts.SkillLevel(Id("nothing"), 1), Is.Empty);
            Assert.That(_facts.Skill(Id("nothing"), 2), Is.Empty);
        }

        /// <summary>A skill with a minimum range (Plan 06 M8) says from where to where it is used.</summary>
        [Test]
        public void Skill_Tooltip_RangeFromTo()
        {
            AssertLines(_facts.Skill(Id("lunge")), "Physical damage 100%", "Range 2 to 6", "Cooldown 12 s");
            AssertLines(_facts.Skill(Id("lunge"), 2), "Physical damage 100%", "Range 2 to 7.5", "Cooldown 12 s");
        }

        /// <summary>A level that reaches farther says so, a shot with its user's ShotRange added to it.</summary>
        [Test]
        public void Skill_Tooltip_RangeOfTheLevel()
        {
            Assert.That(_facts.Skill(Id("far_shot"), 1), Does.Contain("Range 6</color>"));
            Assert.That(_facts.Skill(Id("far_shot"), 2), Does.Contain("Range 8</color>"));
            Assert.That(_facts.Skill(Id("far_shot"), 2, shotRange: 10), Does.Contain("Range 9</color>"));
            Assert.That(_facts.Skill(Id("lunge"), 2, shotRange: 10), Is.SameAs(_facts.Skill(Id("lunge"), 2)), "a blow reaches as far");
        }

        [Test]
        public void Skill_Tooltip_AtMax()
        {
            AssertLines(_facts.SkillLevel(Id("whirlwind"), 3), "Level 3");
            AssertLines(_facts.Skill(Id("whirlwind"), 3), "Physical damage 200%", "Range 0.5", "Cooldown 10 s");
        }

        /// <summary>
        /// What a use costs stands before the cooldown (Plan 06 M4), each level's own. A level that costs nothing says nothing,
        /// though the others cost some.
        /// </summary>
        [Test]
        public void Skill_Tooltip_ManaCost()
        {
            AssertLines(_facts.Skill(Id("mana_strike"), 1), "Physical damage 100%", "Range 0.5", "Costs 8 mana", "Cooldown 5 s");
            AssertLines(_facts.Skill(Id("mana_strike"), 2), "Physical damage 120%", "Range 0.5", "Costs 9 mana", "Cooldown 5 s");
            AssertLines(_facts.Skill(Id("mana_strike"), 3), "Physical damage 140%", "Range 0.5", "Costs 9 mana", "Cooldown 4 s");
            AssertLines(_facts.Skill(Id("mana_strike"), 4), "Physical damage 140%", "Range 0.5", "Cooldown 3 s");
        }

        /// <summary>An effect that does nothing a line could say has no "Duration" line either.</summary>
        [Test]
        public void Skill_EffectWithNothingToSay_NoDuration()
        {
            AssertLines(_facts.Skill(Id("hum")), "Cooldown 1 s");
        }

        /// <summary>
        /// While the character's mana is short, the level's own cost line is in UiConfig.WarningColor, as an unmet
        /// requirement's; the rest of the text and a skill that costs nothing stay as they are.
        /// </summary>
        [Test]
        public void Skill_LacksMana_CostInWarningColor()
        {
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";
            AssertLines(_facts.Skill(Id("mana_strike"), 1, lacksMana: true), "Physical damage 100%", "Range 0.5", $"{warning}Costs 8 mana</color>", "Cooldown 5 s");
            AssertLines(_facts.Skill(Id("mana_strike"), 2, lacksMana: true), "Physical damage 120%", "Range 0.5", $"{warning}Costs 9 mana</color>", "Cooldown 5 s");
            Assert.That(_facts.Skill(Id("mana_strike"), 4, lacksMana: true), Is.SameAs(_facts.Skill(Id("mana_strike"), 4)), "free");
            Assert.That(_facts.Skill(Id("nothing"), 1, lacksMana: true), Is.Empty);
        }

        /// <summary>
        /// Each line is in its kind's color (Yura, 2026-12-25): what the skill does, how long its effect
        /// lasts, how far it reaches, its mana, its cooldown and the level line.
        /// </summary>
        [Test]
        public void Skill_LineColors_ByKind()
        {
            var colors = _config.LineColors;
            string level = default(ColorTag).Of(colors.Level);
            string gain = default(ColorTag).Of(colors.Gain);
            string duration = default(ColorTag).Of(colors.Duration);
            string use = default(ColorTag).Of(colors.Use);
            string mana = default(ColorTag).Of(colors.Mana);
            string cooldown = default(ColorTag).Of(colors.Cooldown);

            Assert.That(_facts.SkillLevel(Id("aimed_shot"), 2), Is.EqualTo($"{level}Level 2</color>"));
            Assert.That(_facts.Skill(Id("aimed_shot")).Split('\n'), Is.EqualTo(new[]
            {
                $"{gain}Physical damage 400%</color>", $"{use}Range 6</color>",
                $"{mana}Costs 10 mana</color>", $"{cooldown}Cooldown 8 s</color>",
            }));
            Assert.That(_facts.Skill(Id("battle_cry")).Split('\n'), Is.EqualTo(new[]
            {
                $"{gain}Physical attack +20%</color>", $"{duration}Duration 10 s</color>", $"{use}Radius 6</color>", $"{cooldown}Cooldown 15 s</color>",
            }));
            Assert.That(_facts.Skill(Id("war_stance"), 1).Split('\n'), Is.EqualTo(new[]
            {
                $"{gain}Physical attack +25%</color>", $"{mana}Drains 0.5 mana per second</color>", $"{use}Autobattle doesn't switch it</color>",
            }));
            Assert.That(_facts.Skill(Id("long_blow")).Split('\n').Skip(2), Is.EqualTo(new[] { $"{cooldown}Cast 0.5 s</color>", $"{cooldown}Cooldown 6 s</color>" }), "both are times");
            Assert.That(_facts.AsleepToggle, Is.EqualTo($"{mana}Asleep: wakes at 30% mana</color>"));
            Assert.That(_facts.Skill(Id("toughness")), Is.EqualTo($"{gain}Max health +10%</color>"), "a passive's bonus");
            Assert.That(_facts.Skill(Id("pack_mule")), Is.EqualTo($"{gain}Inventory +10 slots</color>"));

            // An item's lines are a skill's (Yura, 2026-12-26); an effect's own text is plain.
            Assert.That(_facts.Use(Id("rage_potion")).Split('\n'), Is.EqualTo(new[] { $"{gain}Physical attack +30%</color>", $"{duration}Duration 20 s</color>", $"{cooldown}Cooldown 3 s</color>" }));
            Assert.That(_facts.Effect(Id("poison")), Is.Not.Empty.And.Not.Contain("<color"));
        }

        /// <summary>The shipped colors of a skill's and an item's lines are opaque and far enough apart (RGB distance) to tell, as the item card's are.</summary>
        [Test]
        public void UiConfig_LineColors_OpaqueAndApart()
        {
            const float Apart = 0.15f;
            var lines = _config.LineColors;
            var colors = new[] { lines.Level, lines.Gain, lines.Duration, lines.Use, lines.Mana, lines.Cooldown, _config.DescriptionColor, _config.TextColor, _config.WarningColor };

            Assert.That(colors.Select(color => color.a), Has.All.EqualTo(1f));
            for (int i = 0; i < colors.Length; i++)
            {
                for (int j = i + 1; j < colors.Length; j++)
                {
                    Assert.That(Vector4.Distance(colors[i], colors[j]), Is.GreaterThanOrEqualTo(Apart), $"{colors[i]} and {colors[j]}");
                }
            }
        }

        /// <summary>
        /// A toggle (Plan 06 M4) says after its effect, which has no duration, what its level drains; a level that
        /// drains nothing names no drain. Last, that the player alone switches it.
        /// </summary>
        [Test]
        public void Toggle_Tooltip_Lines()
        {
            AssertLines(_facts.Skill(Id("war_stance"), 1), "Physical attack +25%", "Drains 0.5 mana per second", "Autobattle doesn't switch it");
            AssertLines(_facts.Skill(Id("war_stance"), 2), "Physical attack +30%", "Drains 0.5 mana per second", "Autobattle doesn't switch it");
            AssertLines(_facts.Skill(Id("war_stance"), 3), "Physical attack +35%", "Drains 1.25 mana per second", "Autobattle doesn't switch it");
            AssertLines(_facts.Skill(Id("war_stance"), 4), "Physical attack +40%", "Autobattle doesn't switch it");
        }

        /// <summary>The share is RegenRules', followed when it changes.</summary>
        [Test]
        public void AsleepToggle_ShareOfRegenRules()
        {
            AssertLines(_facts.AsleepToggle, "Asleep: wakes at 30% mana");

            var rules = _sim.GetSingleton<RegenRules>();
            rules.ToggleWakePercent = 45;
            _sim.SetSingleton(rules);
            _facts.Read();

            AssertLines(_facts.AsleepToggle, "Asleep: wakes at 45% mana");
        }

        /// <summary>A mana restore stands after a heal, each level's own.</summary>
        [Test]
        public void Skill_Tooltip_ManaRestore()
        {
            AssertLines(_facts.Skill(Id("deep_breath"), 1), "Restores 10% of maximum health", "Restores 20% of maximum mana", "Cooldown 30 s");
            AssertLines(_facts.Skill(Id("deep_breath"), 2), "Restores 10% of maximum health", "Restores 25% of maximum mana", "Cooldown 30 s");
        }

        /// <summary>Damage over time that hits less often than every second says how often (Yura, 2026-12-23).</summary>
        [Test]
        public void Effect_HitsEveryThreeSeconds_SaysSo()
        {
            AssertLines(_facts.Effect(Id("venom")), "Magic damage 50% every 3\u00A0s");
            AssertLines(_facts.Effect(Id("venom"), 100, 12), "Magic damage 12 every 3\u00A0s");
        }

        /// <summary>Damage over time from both attacks (Plan 07 M1) names both parts, as a hit does; on a unit it is one number.</summary>
        [Test]
        public void Effect_HitsOfBothAttacks_BothNamed()
        {
            AssertLines(_facts.Effect(Id("acid")), "Physical damage 30% per second", "Magic damage 20% per second");
            AssertLines(_facts.Effect(Id("acid"), 100, 7), "7 damage per second");
        }

        /// <summary>Healing over time says what it restores, as a heal does; on a unit how much each hit gives.</summary>
        [Test]
        public void HealingOverTime_SaysWhatItRestores()
        {
            AssertLines(_facts.Effect(Id("renewal_fx")), "Restores 35% of magic attack as health every 2\u00A0s");
            AssertLines(_facts.Effect(Id("renewal_fx"), 100, 7), "Restores 7 health every 2\u00A0s");
            AssertLines(_facts.Effect(Id("salve_fx")), "Restores 10% of physical attack as health per second", "Restores 20% of magic attack as health per second");
            AssertLines(_facts.Skill(Id("renewal"), 3), "Restores 49% of magic attack as health every 2\u00A0s", "Duration 12 s", "Range 5", "Costs 5 mana", "Cast 0.4 s", "Cooldown 3 s");
        }

        /// <summary>Points of mana alone, and beside a share of the maximum, as a heal's parts are.</summary>
        [Test]
        public void ManaRestore_Points()
        {
            AssertLines(_facts.Skill(Id("mana_transfer"), 1), "Restores 20 mana", "On autobattle waits while its user's mana is below the threshold", "Range 5", "Costs 10 mana", "Cooldown 10 s");
            AssertLines(_facts.Skill(Id("mana_transfer"), 2), "Restores 30 mana", "On autobattle waits while its user's mana is below the threshold", "Range 5", "Costs 15 mana", "Cooldown 10 s");
            AssertLines(_facts.Skill(Id("deep_draught")), "Restores 20% of maximum mana and 5 mana", "Cooldown 30 s");
        }

        /// <summary>Only a gift to an ally that costs mana waits for the threshold.</summary>
        [Test]
        public void ManaRestore_FreeOrForOneself_NoWaitNamed()
        {
            AssertLines(_facts.Skill(Id("free_mana")), "Restores 5 mana", "Range 5", "Cooldown 10 s");
            AssertLines(_facts.Skill(Id("meditation")), "Restores 5 mana", "Costs 1 mana", "Cooldown 10 s");
        }

        /// <summary>For how many wounded autobattle waits (LeastInNeed), under what the heal restores; one is no wait and no line.</summary>
        [Test]
        public void GroupHeal_SaysHowManyWoundedItWaitsFor()
        {
            AssertLines(_facts.Skill(Id(ManaTransferContent.GroupHeal)), "Restores 10 health", "On autobattle waits for 2 wounded", "Radius 3", "Cooldown 15 s");
            AssertLines(_facts.Skill(Id("mass_heal")), "Restores 20 health", "On autobattle waits for 4 wounded", "Radius 6", "Cooldown 30 s");
            AssertLines(_facts.Skill(Id(ManaTransferContent.AllyHeal)), "Restores 10 health", "Range 5", "Cooldown 3 s");
        }

        [Test]
        public void Passive_HealDealt_NamedByItsStatLine()
        {
            AssertLines(_facts.Skill(Id("mending_staff")), "Healing by magic attack +20%");
        }

        /// <summary>A buff that launches says what its shots deal at its strength, how many come how often and how far they reach; a time never breaks between its number and its unit.</summary>
        [Test]
        public void Effect_ThatLaunches_SaysWhatItsShotsDeal()
        {
            AssertLines(_facts.Skill(Id("orbs"), 1), "Magic damage 3 x 50% every 3\u00A0s at enemies within 5", "Duration 30 s", "Cooldown 60 s");
            AssertLines(_facts.Skill(Id("orbs"), 2), "Magic damage 3 x 65% every 3\u00A0s at enemies within 5", "Duration 30 s", "Cooldown 60 s");
            AssertLines(_facts.Effect(Id("orbs_fx"), 130, 0), "Magic damage 3 x 65% every 3\u00A0s at enemies within 5");
        }

        /// <summary>A level's strength is in the percent its skill's lines name (Plan 07 M1).</summary>
        [Test]
        public void Skill_DamageOverTime_ScaledByLevel()
        {
            AssertLines(_facts.Skill(Id("open_wound"), 2), "Physical damage 44% per second", "Duration 6 s", "Range 3", "Cooldown 1 s");
        }

        /// <summary>A strength that leaves less than a percent says 1%, as a hit takes at least 1.</summary>
        [Test]
        public void Skill_DamageOverTime_AtLeastOnePercent()
        {
            AssertLines(_facts.Skill(Id("acid_drop"), 2), "Physical damage 1% per second, Magic damage 1% per second", "Duration 3 s", "Range 3", "Cooldown 1 s");
        }

        /// <summary>
        /// An effect on a unit at its strength (Plan 06 M3, the group panel's buff tooltip): each modifier part scaled
        /// as the unit has it (EffectRules.ScaleModifier, rounded toward zero), and the damage of a hit it landed with
        /// (ActiveEffect.HitDamage), whatever the strength.
        /// </summary>
        [Test]
        public void Effect_AtPower_ScaledAsOnTheUnit()
        {
            AssertLines(_facts.Effect(Id("battle_cry_fx"), 150, 0), "Physical attack +30%");
            AssertLines(_facts.Effect(Id("burn"), 150, 6), "Physical defense -3", "Physical damage 6 per second");
            AssertLines(_facts.Effect(Id("burn"), 125, 5), "Physical defense -2", "Physical damage 5 per second");
            Assert.That(_facts.Effect(Id("battle_cry_fx"), 100, 0), Is.SameAs(_facts.Effect(Id("battle_cry_fx"))));
            Assert.That(_facts.Effect(Id("nothing"), 150, 3), Is.Empty);
        }

        /// <summary>Two archers' bleedings are of one strength and hurt differently: neither shows the other's number.</summary>
        [Test]
        public void Effect_OtherHitDamage_OtherText()
        {
            AssertLines(_facts.Effect(Id("poison"), 100, 3), "Physical damage 3 per second");
            AssertLines(_facts.Effect(Id("poison"), 100, 9), "Physical damage 9 per second");
            AssertLines(_facts.Effect(Id("poison"), 100, 3), "Physical damage 3 per second");
        }

        [Test]
        public void MissingContent_WritesNothing_NoException()
        {
            using var world = new World("NoContent");
            var facts = new ContentFacts(world, _config, _assets);

            Assert.DoesNotThrow(() => facts.Read());
            Assert.That(facts.Skill(Id("battle_cry")), Is.Empty);
            Assert.That(facts.Use(Id("heal_potion")), Is.Empty);
            Assert.That(facts.Effect(Id("poison")), Is.Empty);
            // Unknown ids in a world with content.
            Assert.That(_facts.Skill(Id("nothing")), Is.Empty);
            Assert.That(_facts.Use(Id("nothing")), Is.Empty);
            Assert.That(_facts.Effect(Id("nothing")), Is.Empty);
        }

        /// <summary>A family's one- and two-handed types make its plain name; any other type keeps its full name, in the enum's order.</summary>
        [Test]
        public void Requirements_FamiliesNamedOnce()
        {
            Assert.That(_facts.Requirements(Id("whirlwind"), Holding(WeaponType.OneHandedSword)), Is.EqualTo("Weapon: sword, axe"));
            Assert.That(_facts.Requirements(Id("jab"), Holding(WeaponType.TwoHandedStaff)), Is.EqualTo("Weapon: one-handed sword, two-handed axe, spear, shield, physical bow, magic bow, staff"));
            Assert.That(_facts.Requirements(Id("spark"), Holding(WeaponType.OneHandedStaff)), Is.EqualTo("Weapon: one-handed staff"));
        }

        /// <summary>The shipped mage casts with whatever it holds (Yura, 2026-12-28), so nothing in a tooltip or on the Learn tab asks for a weapon.</summary>
        [Test]
        public void Requirements_MagesAndHealersSpells_None()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            var facts = new ContentFacts(sim.World, _config, _assets);
            facts.Read();

            string[] spells =
            {
                MageContent.Spark, MageContent.Fireball, MageContent.ForceWave, MageContent.RingOfFrost, MageContent.Meteor, MageContent.IceSpikes,
                HealerContent.Heal, HealerContent.Resurrection, HealerContent.HolyBolt,
            };
            foreach (string spell in spells)
            {
                Assert.That(facts.Requirements(Id(spell), default), Is.Empty, spell);
            }

            Assert.That(facts.Requirements(Id(MageContent.OneHandedFocus), Holding(WeaponType.OneHandedStaff)), Is.EqualTo("Weapon: one-handed staff"));
        }

        [Test]
        public void Requirements_ArmorLine()
        {
            Assert.That(_facts.Requirements(Id("toughness"), Wearing(ArmorType.Heavy)), Is.EqualTo("Armor: heavy"));
            Assert.That(_facts.Requirements(Id("keen_eye"), new GearTypes { Held = WeaponType.Shield, Worn = ArmorType.Light }), Is.EqualTo("Weapon: shield\nArmor: robe, light"));
            Assert.That(_facts.Requirements(Id("battle_cry"), default), Is.Empty, "it needs nothing");
            Assert.That(_facts.Requirements(Id("nothing"), default), Is.Empty);
        }

        /// <summary>Each line on its own: the one the gear doesn't meet is wrapped in UiConfig.WarningColor.</summary>
        [Test]
        public void Requirements_Unmet_InWarningColor()
        {
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";
            Assert.That(_facts.Requirements(Id("whirlwind"), default), Is.EqualTo($"{warning}Weapon: sword, axe</color>"));
            Assert.That(_facts.Requirements(Id("whirlwind"), Holding(WeaponType.Shield | WeaponType.TwoHandedAxe)), Is.EqualTo("Weapon: sword, axe"), "either hand");
            Assert.That(_facts.Requirements(Id("toughness"), Wearing(ArmorType.Light)), Is.EqualTo($"{warning}Armor: heavy</color>"));
            Assert.That(_facts.Requirements(Id("keen_eye"), Wearing(ArmorType.Robe)), Is.EqualTo($"{warning}Weapon: shield</color>\nArmor: robe, light"));
            Assert.That(_facts.Requirements(Id("keen_eye"), Holding(WeaponType.Shield)), Is.EqualTo($"Weapon: shield\n{warning}Armor: robe, light</color>"));
            Assert.That(_facts.Requirements(Id("keen_eye"), default), Is.EqualTo($"{warning}Weapon: shield</color>\n{warning}Armor: robe, light</color>"));
        }

        [Test]
        public void Requirements_NeedsPair_InEachHand()
        {
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";
            const string line = "Weapon: one-handed sword in each hand";
            Assert.That(_facts.Requirements(Id(TestContent.Parry), new GearTypes { Held = WeaponType.OneHandedSword, IsPair = true }), Is.EqualTo(line));
            Assert.That(_facts.Requirements(Id(TestContent.Parry), Holding(WeaponType.OneHandedSword)), Is.EqualTo($"{warning}{line}</color>"), "one sword");
        }

        /// <summary>
        /// A set's membership comes from the baked content, as its counts and steps do: each piece finds its set (ItemBlob.SetId),
        /// a set lists its pieces in the content's order (SetBlob.ItemIds); an item of no set and an unknown set find nothing.
        /// </summary>
        [Test]
        public void SetPieces_FromTheBlob_ItemFindsItsSet()
        {
            var set = Id(ClothSetContent.Set);
            Assert.That(_facts.TryGetSetOf(Id("cloth_gloves"), out var found), Is.True);
            Assert.That(found, Is.EqualTo(set));
            Assert.That(_facts.TryGetSetOf(Id("cloth_hood"), out found), Is.True);
            Assert.That(found, Is.EqualTo(set));
            Assert.That(_facts.TryGetSetOf(Id("rusty_sword"), out _), Is.False, "of no set");
            Assert.That(_facts.SetPieces(set), Is.EqualTo(new[] { Id("cloth_hood"), Id("cloth_armor"), Id("cloth_gloves"), Id("cloth_boots") }), "in the set's order");
            Assert.That(_facts.SetPieces(Id("no_such_set")), Is.Empty);
            Assert.That((_facts.MostWornOf(set), _facts.MostWornOf(Id("no_such_set"))), Is.EqualTo((4, 0)));
        }

        /// <summary>
        /// A set's count is out of how many of its pieces can be worn at once, one an equipment slot: a set of eight pieces for four slots
        /// reads out of four in the line and in the block, as one with a piece a slot does; the block lists the eight a line an armor type.
        /// </summary>
        [TestCase("cloth_hood", 4, 4)]
        [TestCase("militia_helmet", 8, 4)]
        public void SetCount_OutOfTheMostWornAtOnce(string piece, int pieces, int rows)
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            var facts = new ContentFacts(sim.World, _config, _assets);
            facts.Read();
            var setText = new ItemSetText(_assets, _config, facts);
            Assert.That(facts.TryGetSetOf(Id(piece), out var set), Is.True);
            Assert.That(facts.SetPieces(set).Count, Is.EqualTo(pieces));

            var text = new StringBuilder();
            setText.AppendLine(text, Id(piece), default);
            Assert.That(text.ToString(), Does.EndWith(" (0/4)"));

            text.Clear();
            setText.AppendBlock(text, Id(piece), default);
            string[] lines = text.ToString().Split('\n');
            Assert.That(lines[0], Does.EndWith(" (0/4)"));
            Assert.That(lines, Has.Length.EqualTo(1 + rows + facts.SetSteps(set).Count), "the header, the rows of pieces and the steps");
        }

        [Test]
        public void Lookup_SteadyState_NoAllocation()
        {
            var skill = Id("battle_cry");
            var item = Id("heal_potion");
            var effect = Id("poison");
            var whirlwind = Id("whirlwind");
            var aimed = Id("aimed_shot");
            var skillEffect = Id("battle_cry_fx");
            var gloves = Id("cloth_gloves");
            var bonus = new SkillBonus { Hits = 1, AreaRadius = 1f };
            _facts.Read();
            _facts.Skill(skill);
            _facts.Skill(whirlwind, 2);
            _facts.Skill(aimed, 1, lacksMana: true, shotRange: 10);
            _facts.SkillLevel(whirlwind, 2);
            // Twice: the first writes the text, the second is the first to compare its key, for which .NET makes each key part's
            // comparer once per process (EqualityComparer<SkillBonus>.Default).
            for (int i = 0; i < 2; i++)
            {
                _facts.Skill(whirlwind, 1, bonus: bonus);
            }

            _facts.Use(item);
            _facts.Effect(effect);
            _facts.Effect(skillEffect, 150, 0);
            _facts.Effect(effect, 100, 6);
            _facts.Requirements(whirlwind, default);
            _facts.TryGetSetOf(gloves, out var warmSet);
            _ = _facts.SetPieces(warmSet).Count;
            _facts.MostWornOf(warmSet);

            Assert.That(() =>
            {
                _facts.Read();
                _facts.Skill(skill);
                _facts.Skill(whirlwind, 2);
                _facts.Skill(whirlwind, 2, lacksMana: true);
                _facts.Skill(aimed, 1, lacksMana: true, shotRange: 10);
                _facts.SkillLevel(whirlwind, 2);
                _facts.Skill(whirlwind, 1, bonus: bonus);
                _facts.Use(item);
                _facts.Effect(effect);
                _facts.Effect(skillEffect, 150, 0);
                _facts.Effect(effect, 100, 6);
                _facts.Requirements(whirlwind, default);
                _facts.Requirements(whirlwind, Holding(WeaponType.OneHandedAxe));
                _facts.TryGetSetOf(gloves, out var set);
                _ = _facts.SetPieces(set).Count;
                _facts.MostWornOf(set);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void StatLine_OutputUnchanged_PercentWithOneDecimal()
        {
            var text = new StringBuilder(64);
            Assert.That(Written(text, StatFormat.PermilleAsPercent, 50), Is.EqualTo("5.0%"));
            Assert.That(Written(text, StatFormat.PermilleAsPercent, 125), Is.EqualTo("12.5%"));
            Assert.That(Written(text, StatFormat.PermilleAsPercent, 0), Is.EqualTo("0.0%"));
            Assert.That(Written(text, StatFormat.PermilleAsPercent, -5), Is.EqualTo("-0.5%"));
            Assert.That(Written(text, StatFormat.Percent, 200), Is.EqualTo("200%"));
            Assert.That(Written(text, StatFormat.Percent, -15), Is.EqualTo("-15%"));
            Assert.That(Written(text, StatFormat.Whole, 1234), Is.EqualTo("1234"));
            Assert.That(Written(text, StatFormat.Whole, -7), Is.EqualTo("-7"));

            var line = new StatLine { Format = StatFormat.PermilleAsPercent };
            line.Append(text.Clear(), 1234, _facts.PerInterval);
            Assert.That(() => line.Append(text.Clear(), 1234, _facts.PerInterval), Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// A regeneration: a character's, a final stat's hundredths as points with one decimal per regeneration step in seconds;
        /// what something gives, whole points with their sign and without the step, its total too (Yura, 2026-12-28); a share of
        /// it is a plain percent.
        /// </summary>
        [Test]
        public void StatLine_Regeneration_PerIntervalOfConfig()
        {
            var text = new StringBuilder(64);
            Assert.That(Written(text, StatFormat.PerInterval, 100), Is.EqualTo("1.0 / 5 s"));
            Assert.That(Written(text, StatFormat.PerInterval, 1059), Is.EqualTo("10.5 / 5 s"), "cut to a tenth, never more than it gives");
            Assert.That(Amount(text, StatFormat.PerInterval, 2, false), Is.EqualTo("+2"));
            Assert.That(Amount(text, StatFormat.PerInterval, -2, false), Is.EqualTo("-2"));
            Assert.That(Amount(text, StatFormat.PerInterval, 50, true), Is.EqualTo("+50%"));

            var line = new StatLine { Format = StatFormat.PerInterval };
            line.AppendTotal(text.Clear(), 2, isPercent: false);
            Assert.That(text.ToString(), Is.EqualTo("+2"), "an item's total keeps the plus");
            line.AppendTotal(text.Clear(), -2, isPercent: false);
            Assert.That(text.ToString(), Is.EqualTo("-2"));
            line.AppendPart(text.Clear(), 2, isPercent: false);
            Assert.That(text.ToString(), Is.EqualTo("2"), "a total's own part");
            Assert.That(() => line.Append(text.Clear(), 1059, _facts.PerInterval), Is.Not.AllocatingGCMemory());

            _sim.SetSingleton(new RegenRules { IntervalTicks = 25 });
            _facts.Read();
            Assert.That(Written(text, StatFormat.PerInterval, 100), Is.EqualTo("1.0 / 2.5 s"), "a new interval is followed");
        }

        /// <summary>
        /// The shot range (Plan 06 M5 Task 2), in tenths of a tile: always what it adds, so with a plus, but an item's total of
        /// it is written without one, as every total is.
        /// </summary>
        [Test]
        public void StatLine_Tiles_AddedDistance()
        {
            var text = new StringBuilder(64);
            Assert.That(Amount(text, StatFormat.Tiles, 0, false), Is.EqualTo("+0"));
            Assert.That(Amount(text, StatFormat.Tiles, 25, false), Is.EqualTo("+2.5 tiles"));
            Assert.That(Amount(text, StatFormat.Tiles, 10, false), Is.EqualTo("+1 tile"));
            Assert.That(Amount(text, StatFormat.Tiles, -5, false), Is.EqualTo("-0.5 tiles"));
            Assert.That(Amount(text, StatFormat.Tiles, 50, true), Is.EqualTo("+50%"));
            var line = new StatLine { Format = StatFormat.Tiles };
            line.AppendTotal(text.Clear(), 10, isPercent: false);
            Assert.That(text.ToString(), Is.EqualTo("1 tile"));

            Assert.That(() => line.AppendAmount(text.Clear(), 25, isPercent: false), Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// A re-bake destroys the content entity and makes a new one: rebuilt then, from the new entity even with the same blob,
        /// and kept through the gap between.
        /// </summary>
        [Test]
        public void ContentChanged_TextsRebuilt_UnchangedNotRebuilt()
        {
            string before = _facts.Skill(Id("battle_cry"));
            _facts.Read();
            Assert.That(_facts.Skill(Id("battle_cry")), Is.SameAs(before), "the same content: not rebuilt");

            var entityManager = _sim.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var shipped = query.GetSingleton<ContentDatabase>().Blob;
            entityManager.DestroyEntity(query.GetSingletonEntity());
            _facts.Read();
            Assert.That(_facts.Skill(Id("battle_cry")), Is.SameAs(before), "kept while the content is missing");

            entityManager.AddComponentData(entityManager.CreateEntity(), new ContentDatabase { Blob = shipped });
            _facts.Read();
            string rebuilt = _facts.Skill(Id("battle_cry"));
            Assert.That(rebuilt, Is.Not.SameAs(before), "a new content entity: rebuilt");
            Assert.That(rebuilt, Is.EqualTo(before));

            var content = Content();
            content.Effects.Find(effect => effect.Key == "battle_cry_fx").Modifiers[0] = new StatModifier { Stat = StatType.Attack, Percent = 25 };
            var blob = new ContentBlobBuilder().Build(content);
            try
            {
                entityManager.DestroyEntity(query.GetSingletonEntity());
                entityManager.AddComponentData(entityManager.CreateEntity(), new ContentDatabase { Blob = blob });
                Assert.That(_facts.Skill(Id("battle_cry")), Is.SameAs(rebuilt), "nothing changes before the read");

                _facts.Read();

                AssertLines(_facts.Skill(Id("battle_cry")), "Physical attack +25%", "Duration 10 s", "Radius 6", "Cooldown 15 s");
                AssertLines(_facts.Effect(Id("battle_cry_fx")), "Physical attack +25%");
            }
            finally
            {
                // The world's own blob is disposed with it.
                entityManager.DestroyEntity(query.GetSingletonEntity());
                blob.Dispose();
            }
        }

        /// <summary>The test content and a few skills, effects and items of their own.</summary>
        private ContentDefinitions Content()
        {
            var content = new BowContent().Add(new ClothSetContent().Add(new TestContent().CreateWithBoundWhirlwind()));
            var shot = content.Skills.Find(skill => skill.Key == BowContent.Shot);
            (shot.DamagePercent, shot.Range, shot.CooldownTicks) = (180, 5.5f, 25);
            content.Skills.Find(skill => skill.Key == "toughness").Armors = ArmorType.Heavy;
            content.Skills.Find(skill => skill.Key == "spark").Weapons = WeaponType.OneHandedStaff;
            content.Skills.Find(skill => skill.Key == "whirlwind").Raises.AddRange(new[]
            {
                new SkillLevelDefinition { Level = 7, GoldCost = 400, CooldownTicks = 100, DamagePercent = 175 },
                new SkillLevelDefinition { Level = 9, GoldCost = 800, Book = "rare_spellbook", CooldownTicks = 100, DamagePercent = 200 },
            });
            content.Skills.Find(skill => skill.Key == "battle_cry").Raises.Add(new SkillLevelDefinition { Level = 4, GoldCost = 300, CooldownTicks = 150, EffectPowerPercent = 150 });
            content.Skills.Add(new SkillDefinition
            {
                Key = "mana_strike",
                Target = SkillTarget.Enemy,
                Range = 0.5f,
                CooldownTicks = 50,
                ManaCost = 8,
                DamagePercent = 100,
                Raises =
                {
                    new SkillLevelDefinition { CooldownTicks = 50, ManaCost = 9, DamagePercent = 120 },
                    new SkillLevelDefinition { CooldownTicks = 40, ManaCost = 9, DamagePercent = 140 },
                    new SkillLevelDefinition { CooldownTicks = 30, DamagePercent = 140 },
                },
            });
            content.Skills.Add(new SkillDefinition
            {
                Key = "aimed_shot",
                Target = SkillTarget.Enemy,
                Range = 6f,
                CooldownTicks = 80,
                ManaCost = 10,
                DamagePercent = 400,
                ProjectileSpeed = 12f,
                Raises = { new SkillLevelDefinition { CooldownTicks = 80, ManaCost = 10, DamagePercent = 440 } },
            });
            content.Skills.Add(new SkillDefinition
            {
                Key = "lunge",
                Target = SkillTarget.Enemy,
                MinRange = 2f,
                Range = 6f,
                CooldownTicks = 120,
                DamagePercent = 100,
                Raises =
                {
                    new SkillLevelDefinition { Range = 7.5f, CooldownTicks = 120, DamagePercent = 100 },
                },
            });
            content.Skills.Add(new SkillDefinition
            {
                Key = "far_shot",
                Target = SkillTarget.Enemy,
                Range = 6f,
                CooldownTicks = 80,
                DamagePercent = 100,
                ProjectileSpeed = 12f,
                Raises = { new SkillLevelDefinition { Range = 8f, CooldownTicks = 80, DamagePercent = 100 } },
            });
            content.Skills.Add(new SkillDefinition { Key = "orb", Target = SkillTarget.Enemy, Range = 5f, HitCount = 3, HitIntervalTicks = 3, CooldownTicks = 30, MagicDamagePercent = 50, Kind = SkillKind.Magic, ProjectileSpeed = 12f });
            content.Effects.Add(new EffectDefinition { Key = "orbs_fx", DurationTicks = 300, LaunchedSkill = "orb" });
            content.Skills.Add(new SkillDefinition { Key = "orbs", Target = SkillTarget.Self, CooldownTicks = 600, Effect = "orbs_fx", Raises = { new SkillLevelDefinition { CooldownTicks = 600, EffectPowerPercent = 130 } } });
            new AreaContent().Add(content);
            new TauntContent().Add(content);
            new StunContent().Add(content);
            new ChargeContent().Add(content);
            content.Effects.Add(new EffectDefinition { Key = "steadfast_fx", DurationTicks = 100, Modifiers = { new StatModifier { Stat = StatType.Resistance, Flat = 25 } } });
            content.Effects.Add(new EffectDefinition { Key = "shot_charm_fx", DurationTicks = 100, Modifiers = { new StatModifier { Stat = StatType.ShotMagic, Flat = 60 } } });
            new PushContent().Add(content);
            new ReviveContent().Add(content);
            content.Skills.Add(new SkillDefinition
            {
                Key = "great_spin",
                Target = SkillTarget.EnemiesAround,
                Range = 1.5f,
                MaxTargets = 5,
                CooldownTicks = 80,
                DamagePercent = 80,
                Raises = { new SkillLevelDefinition { CooldownTicks = 80, DamagePercent = 95 } },
            });
            content.Skills.Add(new SkillDefinition { Key = "great_blast", Target = SkillTarget.Enemy, Range = 3f, AreaRadius = 1.5f, MaxTargets = 5, CooldownTicks = 80, DamagePercent = 80 });
            content.Skills.Add(new SkillDefinition
            {
                Key = "twin_strike",
                Target = SkillTarget.Enemy,
                Range = 0.5f,
                HitCount = 2,
                HitIntervalTicks = 3,
                CooldownTicks = 60,
                DamagePercent = 100,
                Raises = { new SkillLevelDefinition { CooldownTicks = 60, DamagePercent = 120 } },
            });
            content.Skills.Add(new SkillDefinition { Key = "triple_spin", Target = SkillTarget.EnemiesAround, Range = 1f, HitCount = 3, HitIntervalTicks = 3, CooldownTicks = 60, DamagePercent = 100, MagicDamagePercent = 50, Kind = SkillKind.Magic });
            content.Skills.Add(new SkillDefinition { Key = "twin_poison", Target = SkillTarget.Enemy, Range = 0.5f, HitCount = 2, HitIntervalTicks = 3, CooldownTicks = 60, Effect = "poison" });
            content.Skills.Add(new SkillDefinition
            {
                Key = "blade_storm",
                Target = SkillTarget.EnemiesAround,
                Range = 1f,
                HitIntervalTicks = 3,
                CooldownTicks = 80,
                ManaCost = 12,
                DamagePercent = 80,
                Raises = { new SkillLevelDefinition { CooldownTicks = 80, ManaCost = 12, DamagePercent = 95 } },
            });
            content.Skills.Add(new SkillDefinition { Key = "power_shot", Target = SkillTarget.Enemy, Range = 6f, ProjectileSpeed = 12f, CooldownTicks = 80, DamagePercent = 400 });
            content.Skills.Add(new SkillDefinition { Key = "double_strike", Target = SkillTarget.Enemy, Range = 0.5f, AreaRadius = 1f, HitCount = 2, HitIntervalTicks = 3, CooldownTicks = 60, DamagePercent = 100 });
            content.Skills.Add(new SkillDefinition { Key = "second_spin", IsPassive = true, UpgradedSkill = "blade_storm", ExtraHits = 1, PassiveModifiers = { new StatModifier { Stat = StatType.Attack, Flat = 2 } } });
            content.Skills.Add(new SkillDefinition { Key = "sword_spin", IsPassive = true, UpgradedSkill = "blade_storm", ExtraHits = 2, Weapons = WeaponType.OneHandedSword });
            content.Skills.Add(new SkillDefinition { Key = "bursting_shot", IsPassive = true, UpgradedSkill = "power_shot", ExtraAreaRadius = 1f, PassiveModifiers = { new StatModifier { Stat = StatType.BasicCritChance, Flat = 20 }, new StatModifier { Stat = StatType.PhysicalCritChance, Flat = 20 }, new StatModifier { Stat = StatType.MagicCritChance, Flat = 20 } } });
            content.Skills.Add(new SkillDefinition { Key = "great_upgrade", IsPassive = true, UpgradedSkill = "double_strike", ExtraHits = 2, ExtraAreaRadius = 0.5f });
            content.Skills.Add(new SkillDefinition { Key = "fire_shot", IsPassive = true, UpgradedSkill = "power_shot", ExtraEffect = "poison" });
            content.Skills.Add(new SkillDefinition { Key = "fire_spin", IsPassive = true, UpgradedSkill = "blade_storm", ExtraEffect = "poison", EffectChancePermille = 500 });
            content.Effects.Add(new EffectDefinition { Key = "weakened_twin", IsDebuff = true, DurationTicks = 40, Modifiers = { new StatModifier { Stat = StatType.Defense, Flat = -2 } } });
            content.Skills.Add(new SkillDefinition { Key = "weakening_shot", Target = SkillTarget.Enemy, Range = 6f, ProjectileSpeed = 12f, CooldownTicks = 80, DamagePercent = 100, Effect = "weakened_twin" });
            content.Skills.Add(new SkillDefinition { Key = "far_sight", IsPassive = true, PassiveModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.ShotRange, Flat = 10 } } });
            content.Skills.Add(new SkillDefinition { Key = "long_spell", Target = SkillTarget.Enemy, Range = 5f, ImpactTicks = 40, CooldownTicks = 60, ManaCost = 10, MagicDamagePercent = 100, Kind = SkillKind.Magic });
            content.Skills.Add(new SkillDefinition { Key = "long_blow", Target = SkillTarget.Enemy, Range = 1f, ImpactTicks = 5, CooldownTicks = 60, DamagePercent = 100 });
            content.Skills.Add(new SkillDefinition { Key = "drink_slowly", Target = SkillTarget.Self, ImpactTicks = 5, CooldownTicks = 10, HealAmount = 5 });
            content.Items.Add(new ItemDefinition { Key = "slow_potion", Kind = ItemKind.Consumable, MaxStack = 20, UseSkill = "drink_slowly", UseTrigger = ConsumableTrigger.LowHealth });
            content.Skills.Add(new SkillDefinition { Key = "bolt", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 20, MagicDamagePercent = 100, Kind = SkillKind.Magic });
            content.Skills.Add(new SkillDefinition { Key = "hybrid_strike", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 20, DamagePercent = 100, MagicDamagePercent = 50, Kind = SkillKind.Magic });
            content.Skills.Add(new SkillDefinition
            {
                Key = "deep_breath",
                Target = SkillTarget.Self,
                CooldownTicks = 300,
                HealPercent = 10,
                ManaPercent = 20,
                Raises = { new SkillLevelDefinition { CooldownTicks = 300, HealPercent = 10, ManaPercent = 25 } },
            });
            content.Skills.Add(new SkillDefinition { Key = "deep_draught", Target = SkillTarget.Self, CooldownTicks = 300, ManaPercent = 20, ManaAmount = 5 });
            new ManaTransferContent().Add(content);
            content.Skills.Add(new SkillDefinition { Key = "free_mana", Target = SkillTarget.Ally, Range = 5f, CooldownTicks = 100, ManaAmount = 5 });
            content.Skills.Add(new SkillDefinition { Key = "meditation", Target = SkillTarget.Self, CooldownTicks = 100, ManaCost = 1, ManaAmount = 5 });
            content.Skills.Add(new SkillDefinition { Key = "mass_heal", Target = SkillTarget.Group, Range = 6f, CooldownTicks = 300, HealAmount = 20, LeastInNeed = 4 });
            content.Skills.Add(new SkillDefinition { Key = "mend", Target = SkillTarget.Self, CooldownTicks = 300, HealPercent = 10, HealAmount = 5 });
            content.Skills.Add(new SkillDefinition { Key = "full_heal", Target = SkillTarget.Self, CooldownTicks = 300, HealPercent = 10, HealAmount = 5, HealMagicPercent = 150 });
            content.Skills.Add(new SkillDefinition
            {
                Key = "magic_heal",
                Target = SkillTarget.Ally,
                Range = 5f,
                CooldownTicks = 30,
                ManaCost = 15,
                HealMagicPercent = 150,
                Raises = { new SkillLevelDefinition { CooldownTicks = 30, ManaCost = 15, HealMagicPercent = 180 } },
            });
            content.Skills.Add(new SkillDefinition
            {
                Key = "jab",
                Target = SkillTarget.Enemy,
                Range = 1.2f,
                CooldownTicks = 25,
                DamagePercent = 80,
                Weapons = WeaponType.OneHandedSword | WeaponType.TwoHandedAxe | WeaponType.Spear | WeaponType.Shield | WeaponType.PhysicalBow | WeaponType.MagicBow
                    | WeaponType.OneHandedStaff | WeaponType.TwoHandedStaff,
            });
            content.Skills.Add(new SkillDefinition { Key = "spear_guard", IsPassive = true, ShieldBeside = WeaponType.Spear });
            content.Skills.Add(new SkillDefinition { Key = "plain_parry", IsPassive = true, Weapons = WeaponType.OneHandedSword, NeedsPair = true, ParryChancePermille = 25 });
            content.Skills.Add(new SkillDefinition { Key = "great_guard", IsPassive = true, ShieldBeside = WeaponType.Spear | WeaponType.TwoHandedSword });
            content.Skills.Add(new SkillDefinition
            {
                Key = "keen_eye",
                IsPassive = true,
                Weapons = WeaponType.Shield,
                Armors = ArmorType.Robe | ArmorType.Light,
                PassiveModifiers = new List<StatModifier>
                {
                    new StatModifier { Stat = StatType.BasicCritChance, Flat = 25, Percent = 10 },
                    new StatModifier { Stat = StatType.MoveSpeed, Flat = 3 },
                },
            });
            content.Skills.Add(new SkillDefinition { Key = "throw_flask", Target = SkillTarget.Enemy, Range = 3f, CooldownTicks = 10, Effect = "burn" });
            content.Skills.Add(new SkillDefinition
            {
                Key = "acid_drop",
                Target = SkillTarget.Enemy,
                Range = 3f,
                CooldownTicks = 10,
                Effect = "acid",
                Raises = { new SkillLevelDefinition { Level = 2, CooldownTicks = 10, EffectPowerPercent = 1 } },
            });
            content.Skills.Add(new SkillDefinition
            {
                Key = "open_wound",
                Target = SkillTarget.Enemy,
                Range = 3f,
                CooldownTicks = 10,
                Effect = "wound",
                Raises = { new SkillLevelDefinition { Level = 2, CooldownTicks = 10, EffectPowerPercent = 110 } },
            });
            new RenewalContent().Add(content);
            content.Effects.Add(new EffectDefinition { Key = "salve_fx", DurationTicks = 30, HitAttackPercent = 10, HitMagicAttackPercent = 20, HitIntervalTicks = 10, HitsHeal = true });
            content.Skills.Add(new SkillDefinition { Key = "hum", Target = SkillTarget.Self, CooldownTicks = 10, Effect = "hum_fx" });
            content.Effects.Add(new EffectDefinition { Key = "hum_fx", DurationTicks = 50 });
            content.Skills.Add(new SkillDefinition { Key = "blow_horn", Target = SkillTarget.Group, Range = 3f, CooldownTicks = 10, Effect = "battle_cry_fx" });
            content.Effects.Add(new EffectDefinition { Key = "venom", IsDebuff = true, DurationTicks = 60, HitMagicAttackPercent = 50, HitIntervalTicks = 30 });
            content.Effects.Add(new EffectDefinition { Key = "acid", IsDebuff = true, DurationTicks = 30, HitAttackPercent = 30, HitMagicAttackPercent = 20, HitIntervalTicks = 10 });
            content.Effects.Add(new EffectDefinition { Key = "wound", IsDebuff = true, DurationTicks = 60, HitAttackPercent = 40, HitIntervalTicks = 10 });
            content.Effects.Add(new EffectDefinition
            {
                Key = "burn",
                IsDebuff = true,
                DurationTicks = 30,
                HitAttackPercent = 40,
                HitIntervalTicks = 10,
                Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Defense, Flat = -2 } },
            });
            content.Skills.Add(new SkillDefinition
            {
                Key = "war_stance",
                Target = SkillTarget.Self,
                IsToggle = true,
                ManaDrain = 50,
                Effect = "war_stance_fx",
                Raises =
                {
                    new SkillLevelDefinition { ManaDrain = 50, EffectPowerPercent = 120 },
                    new SkillLevelDefinition { ManaDrain = 125, EffectPowerPercent = 140 },
                    new SkillLevelDefinition { EffectPowerPercent = 160 },
                },
            });
            content.Effects.Add(new EffectDefinition { Key = "war_stance_fx", Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Attack, Percent = 25 } } });
            content.Items.Add(new ItemDefinition { Key = "war_horn", Kind = ItemKind.Consumable, MaxStack = 20, Price = 30, UseSkill = "blow_horn", UseTrigger = ConsumableTrigger.EffectMissing });
            return content;
        }

        private SkillUser UserOf(Entity character)
        {
            return default(SkillUseCheck).UserOf(_sim.EntityManager, character, _assets, ref _sim.GetSingleton<ContentDatabase>().Blob.Value);
        }

        private string Amount(StringBuilder text, StatFormat format, int amount, bool isPercent)
        {
            new StatLine { Format = format }.AppendAmount(text.Clear(), amount, isPercent);
            return text.ToString();
        }

        private string Written(StringBuilder text, StatFormat format, int value)
        {
            new StatLine { Format = format }.Append(text.Clear(), value, _facts.PerInterval);
            return text.ToString();
        }

        /// <summary>The lines' words, without their kinds' colors (Skill_LineColors_ByKind has those); the warning color stays.</summary>
        private void AssertLines(string text, params string[] lines)
        {
            Assert.That(text.Split('\n').Select(WordsOf), Is.EqualTo(lines));
        }

        private string WordsOf(string line)
        {
            var colors = _config.LineColors;
            foreach (var color in new[] { colors.Level, colors.Gain, colors.Duration, colors.Use, colors.Mana, colors.Cooldown })
            {
                string tag = default(ColorTag).Of(color);
                if (line.StartsWith(tag, System.StringComparison.Ordinal) && line.EndsWith(ColorTag.End, System.StringComparison.Ordinal))
                {
                    return line.Substring(tag.Length, line.Length - tag.Length - ColorTag.End.Length);
                }
            }

            return line;
        }

        private GearTypes Holding(WeaponType held)
        {
            return new GearTypes { Held = held };
        }

        private GearTypes Wearing(ArmorType worn)
        {
            return new GearTypes { Worn = worn };
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
