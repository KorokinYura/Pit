using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.ContentAssets;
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
        // The words of the test content's aimed_shot.
        private const string Aimed = "Aimed with the mouse";
        private const string Lob = "Lobs a stone";

        private SimTestWorld _sim = null!;
        private UiConfig _config = null!;
        private ContentCatalog _catalog = null!;
        private SkillAsset _aimedShot = null!;
        private ContentAssetIndex _assets = null!;
        private ContentFacts _facts = null!;

        /// <summary>
        /// The shipped config without the move speed's stat line, and the shipped catalog with an asset for the test content's
        /// aimed_shot.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            _config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath));
            try
            {
                _config.StatLines = _config.StatLines.Where(line => line.Stat != StatType.MoveSpeed).ToArray();
                _sim = new SimTestWorld(Content(), decisions: false);
                _aimedShot = ScriptableObject.CreateInstance<SkillAsset>();
                _aimedShot.name = "aimed_shot";
                _aimedShot.ShotText = Lob;
                _catalog = ScriptableObject.CreateInstance<ContentCatalog>();
                _catalog.Assets = new List<ScriptableObject>(new ShippedContent().LoadCatalog().Assets) { _aimedShot };
                _assets = new ContentAssetIndex(_catalog);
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
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_aimedShot);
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

        [Test]
        public void Skill_Attack_DamagePercentKindRangeCooldown()
        {
            AssertLines(_facts.Skill(Id("whirlwind")), "Damage 150% of physical attack", "Range 0.5", Aimed, "Cooldown 10 s");
            AssertLines(_facts.Skill(Id("spark")), "Damage 100% of physical attack (magic)", "Range 0.5", Aimed, "Cooldown 2 s");
        }

        /// <summary>
        /// A skill's damage names each attack it scales with, both parts on one line; the kind in brackets only for a hybrid or a
        /// single part of the other type (Plan 06 M2 Task 4).
        /// </summary>
        [Test]
        public void Skill_MagicDamage_NamesMagicAttack_KindOnlyWhereItSaysMore()
        {
            AssertLines(_facts.Skill(Id("bolt")), "Damage 100% of magic attack", "Range 0.5", Aimed, "Cooldown 2 s");
            AssertLines(_facts.Skill(Id("hybrid_strike")), "Damage 100% of physical attack + 50% of magic attack (magic)", "Range 0.5", Aimed, "Cooldown 2 s");
            AssertLines(_facts.Skill(Id("spark")), "Damage 100% of physical attack (magic)", "Range 0.5", Aimed, "Cooldown 2 s");
        }

        /// <summary>
        /// A shot says so in its own words, and its range is the character's where the tooltip knows one: the skill's own and
        /// the character's ShotRange (in tenths of a tile), as the simulation adds them (CombatRules.ReachOf). A blow's range
        /// has no such bonus, and the next level's lines say neither, as its level changes neither.
        /// </summary>
        [Test]
        public void Shot_Tooltip_RangeWithBonus()
        {
            var aimed = Id("aimed_shot");
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";

            AssertLines(_facts.Skill(aimed), Lob, "Damage 400% of physical attack", "Range 6", Aimed, "Costs 10 mana", "Cooldown 8 s");
            AssertLines(_facts.Skill(aimed, 1, shotRange: 10), Lob, "Damage 400% of physical attack", "Range 7", Aimed, "Costs 10 mana", "Cooldown 8 s");
            AssertLines(_facts.Skill(aimed, 2, lacksMana: true, shotRange: 15), Lob, "Damage 440% of physical attack", "Range 7.5", Aimed, $"{warning}Costs 10 mana</color>", "Cooldown 8 s");
            Assert.That(_facts.Skill(aimed, 9, shotRange: 10), Is.EqualTo(_facts.Skill(aimed, 2, shotRange: 10)), "cut to the maximum");
            AssertLines(_facts.NextLevel(aimed, 1), "Next level:", "Damage 440% of physical attack");

            Assert.That(_facts.Skill(Id("whirlwind"), 1, shotRange: 10), Is.SameAs(_facts.Skill(Id("whirlwind"))), "a blow reaches as far");
            Assert.That(_facts.Skill(Id("nothing"), 1, shotRange: 10), Is.Empty);
        }

        /// <summary>The words are the content's: shown as written, markup too, and with none the text starts with what the shot does.</summary>
        [Test]
        public void Shot_Tooltip_WordsAsWritten()
        {
            const string bold = "<b>Lobs";
            _aimedShot.ShotText = bold;
            AssertLines(FirstLineOfAimedShot(), default(RawText).AppendName(new StringBuilder(), bold).ToString());

            _aimedShot.ShotText = "";
            AssertLines(FirstLineOfAimedShot(), "Damage 400% of physical attack");
        }

        /// <summary>
        /// An area skill says whom it hits, how far and, with a cap, how many, and that it is aimed when it goes to a place: not one
        /// around its user (nor one whose area is an upgrade's, <see cref="UpgradedSkill_ShowsWorkingUpgrades"/>); the
        /// next level's lines don't, as no level changes them.
        /// </summary>
        [Test]
        public void Area_Tooltip()
        {
            AssertLines(_facts.Skill(Id(AreaContent.Spin)), "Hits every enemy around", "Damage 100% of physical attack", "Radius 1", "Cooldown 1 s");
            AssertLines(_facts.Skill(Id(AreaContent.Blast)), "Hits every enemy within 1 of the target", "Damage 100% of physical attack", "Range 3", Aimed, "Cooldown 1 s");
            AssertLines(_facts.Skill(Id(AreaContent.Sweep)), "Hits every enemy in front", "Damage 100% of physical attack", "Range 2, 90 degrees wide", Aimed, "Cooldown 1 s");
            AssertLines(_facts.Skill(Id("great_spin")), "Hits every enemy around", "Up to 5 targets", "Damage 80% of physical attack", "Radius 1.5", "Cooldown 8 s");
            AssertLines(_facts.Skill(Id("great_blast")), "Hits every enemy within 1.5 of the target", "Up to 5 targets", "Damage 80% of physical attack", "Range 3", Aimed, "Cooldown 8 s");
            AssertLines(_facts.NextLevel(Id("great_spin"), 1), "Next level:", "Damage 95% of physical attack");
        }

        /// <summary>Several hits stand before what each deals, on every level's line (Plan 06 M6).</summary>
        [Test]
        public void Hits_Tooltip()
        {
            AssertLines(_facts.Skill(Id("twin_strike")), "2 hits, each 100% of physical attack", "Range 0.5", Aimed, "Cooldown 6 s");
            AssertLines(_facts.NextLevel(Id("twin_strike"), 1), "Next level:", "2 hits, each 120% of physical attack");
            AssertLines(_facts.Skill(Id("triple_spin")), "Hits every enemy around", "3 hits, each 100% of physical attack + 50% of magic attack (magic)", "Radius 1", "Cooldown 6 s");
            AssertLines(_facts.Skill(Id("twin_poison")), "2 hits", "30% of physical attack per second for 5 s", "Range 0.5", Aimed, "Cooldown 6 s");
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
        }

        /// <summary>
        /// The upgraded skill's lines with what the character's working upgrades add, on every level and in the next level's
        /// lines, beside the shot range and the missing mana.
        /// </summary>
        [Test]
        public void UpgradedSkill_ShowsWorkingUpgrades()
        {
            var storm = Id("blade_storm");
            var shot = Id("power_shot");
            var twice = new SkillBonus { Hits = 1 };
            var burst = new SkillBonus { AreaRadius = 1f };
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";

            AssertLines(_facts.Skill(storm, bonus: twice), "Hits every enemy around", "2 hits, each 80% of physical attack", "Radius 1", "Costs 12 mana", "Cooldown 8 s");
            AssertLines(_facts.Skill(storm, 2, bonus: twice), "Hits every enemy around", "2 hits, each 95% of physical attack", "Radius 1", "Costs 12 mana", "Cooldown 8 s");
            AssertLines(_facts.NextLevel(storm, 1, twice), "Next level:", "2 hits, each 95% of physical attack");
            AssertLines(_facts.NextLevel(storm, 2, twice), "Maximum level");
            AssertLines(_facts.Skill(storm, lacksMana: true, bonus: twice), "Hits every enemy around", "2 hits, each 80% of physical attack", "Radius 1", $"{warning}Costs 12 mana</color>", "Cooldown 8 s");
            AssertLines(_facts.Skill(shot, bonus: burst), "Shoots an arrow", "Hits every enemy within 1 of the target", "Damage 400% of physical attack", "Range 6", Aimed, "Cooldown 8 s");
            AssertLines(_facts.Skill(shot, shotRange: 10, bonus: burst), "Shoots an arrow", "Hits every enemy within 1 of the target", "Damage 400% of physical attack", "Range 7", Aimed, "Cooldown 8 s");
            AssertLines(_facts.Skill(Id("double_strike"), bonus: new SkillBonus { Hits = 2, AreaRadius = 0.5f }), "Hits every enemy within 1.5 of the target", "4 hits, each 100% of physical attack", "Range 0.5", Aimed, "Cooldown 6 s");
            Assert.That(_facts.Skill(Id("nothing"), bonus: twice), Is.Empty);
            Assert.That(_facts.NextLevel(Id("nothing"), 1, twice), Is.Empty);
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
            AssertLines(_facts.Skill(Id("battle_cry")), "Physical attack +20% for 10 s", "Radius 6", "Cooldown 15 s");
        }

        [Test]
        public void Skill_SelfHeal_PercentAndAmount()
        {
            AssertLines(_facts.Skill(Id("second_wind")), "Restores 30% of maximum health", "Cooldown 30 s");
            AssertLines(_facts.Skill(Id("mend")), "Restores 10% of maximum health and 5 health", "Cooldown 30 s");
            AssertLines(_facts.Use(Id("bandage")), "Restores 30 health", "Cooldown 3 s");
        }

        /// <summary>A heal that grows with its user's magic attack says so (Plan 06 M7), with the other parts before it, and in the next level's line.</summary>
        [Test]
        public void Skill_Heal_PercentOfMagicAttack()
        {
            AssertLines(_facts.Skill(Id("magic_heal"), 1), "Restores 150% of magic attack as health", "Range 5", Aimed, "Costs 15 mana", "Cooldown 3 s");
            AssertLines(_facts.NextLevel(Id("magic_heal"), 1), "Next level:", "Restores 180% of magic attack as health");
            AssertLines(_facts.Skill(Id("full_heal")), "Restores 10% of maximum health and 5 health and 150% of magic attack as health", "Cooldown 30 s");
        }

        [Test]
        public void Skill_DebuffWithChance_DamagePerSecondAndChance()
        {
            AssertLines(_facts.Skill(Id("poison_bite")), "Damage 50% of physical attack", "30% of physical attack per second for 5 s (50% chance)", "Range 0.5", Aimed, "Cooldown 5 s");
        }

        [Test]
        public void Skill_DebuffWithModifierAndDamage_OneLine()
        {
            AssertLines(_facts.Skill(Id("throw_flask")), "Physical defense -2, 40% of physical attack per second for 3 s", "Range 3", Aimed, "Cooldown 1 s");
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
        public void ContentFacts_DualWield_SaysOffHand()
        {
            AssertLines(_facts.Skill(Id("dual_wield")), "A one-handed weapon fits the off hand.");
        }

        [Test]
        public void Skill_CooldownNotWhole_OneDecimal()
        {
            AssertLines(_facts.Skill(Id("jab")), "Damage 80% of physical attack", "Range 1.2", Aimed, "Cooldown 2.5 s");
        }

        [Test]
        public void Use_HealPotion_RestoresAndCooldown_NoRange()
        {
            AssertLines(_facts.Use(Id("heal_potion")), "Restores 40% of maximum health", "Cooldown 3 s");
            AssertLines(_facts.Use(Id("mana_potion")), "Restores 40% of maximum mana", "Cooldown 3 s");
            AssertLines(_facts.Use(Id("rage_potion")), "Physical attack +30% for 20 s", "Cooldown 3 s");
            // A use skill's reach is no part of a use.
            AssertLines(_facts.Use(Id("war_horn")), "Physical attack +20% for 10 s", "Cooldown 1 s");
        }

        /// <summary>Whoever reads the scroll goes to the body, so its range and the aiming are said, unlike another use skill's.</summary>
        [Test]
        public void Use_ResurrectionScroll_NamesItsRange()
        {
            AssertLines(_facts.Use(Id(ReviveContent.Scroll)), "Raises a dead member of the group with 30% of health and mana", "Range 2", Aimed, "Cooldown 60 s");
        }

        /// <summary>A bow's shot on one line, its numbers from the skill, rounded as everywhere; nothing for another item.</summary>
        [Test]
        public void BasicAttack_Bow_PercentRangeCooldown()
        {
            Assert.That(_facts.BasicAttack(Id(BowContent.ShortBow)), Is.EqualTo("Shoots an arrow: 180% of physical attack, range 5.5, every 2.5 s"));
            Assert.That(_facts.BasicAttack(Id("iron_sword")), Is.Empty);
            Assert.That(_facts.BasicAttack(Id("no_such_item")), Is.Empty);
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
            AssertLines(_facts.Effect(Id("poison")), "30% of physical attack per second");
            AssertLines(_facts.Effect(Id("burn")), "Physical defense -2", "40% of physical attack per second");
        }

        /// <summary>A taunt (Plan 06 M7): first whom the enemy attacks, then what it loses; the skill's lines are an area skill's.</summary>
        [Test]
        public void Taunt_Tooltip()
        {
            var taunt = Id(TauntContent.Taunt);
            AssertLines(_facts.Effect(Id(TauntContent.Taunted)), "Attacks only the taunter", "Damage dealt -50%");
            AssertLines(_facts.Effect(Id(TauntContent.Taunted), 120, 0), "Attacks only the taunter", "Damage dealt -60%");
            AssertLines(_facts.Skill(taunt), "Hits every enemy around", "Attacks only the taunter, Damage dealt -50% for 6 s", "Radius 4", "Cooldown 15 s");
            AssertLines(_facts.NextLevel(taunt, 1), "Next level:", "Cooldown 13 s");
        }

        /// <summary>A stun (Plan 06 M8), sure on every hit; and the stat that shortens it, named by its line.</summary>
        [Test]
        public void Stun_Tooltip()
        {
            AssertLines(_facts.Effect(Id(StunContent.Stunned)), "Can't do anything");
            AssertLines(_facts.Skill(Id(StunContent.Bash)), "Damage 100% of physical attack", "Can't do anything for 1.5 s", "Range 1", Aimed, "Cooldown 4 s");
            AssertLines(_facts.Effect(Id("steadfast_fx")), "Resistance +25%");
        }

        /// <summary>A shot's magic part (Plan 07 M1), a percent named by its stat line, at the effect's own strength and a raised one.</summary>
        [Test]
        public void ShotMagic_Tooltip()
        {
            AssertLines(_facts.Effect(Id("shot_charm_fx")), "Shot's magic part +60%");
            AssertLines(_facts.Effect(Id("shot_charm_fx"), 130, 0), "Shot's magic part +78%");
        }

        /// <summary>A knockback (Plan 06 M8), the same on every level, so a next level doesn't name it.</summary>
        [Test]
        public void Push_Tooltip()
        {
            var wave = Id(PushContent.Wave);
            AssertLines(_facts.Skill(wave), "Hits every enemy around", "Pushes 2.5 away", "Radius 2", "Cooldown 12 s");
            AssertLines(_facts.NextLevel(wave, 1), "Next level:", "Cooldown 10 s");
            AssertLines(_facts.Skill(Id(PushContent.Shove)), "Damage 100% of physical attack", "Pushes 1 away", "Range 1", Aimed, "Cooldown 1 s");
        }

        /// <summary>A charge (Plan 06 M8): that it runs comes first; its levels only reach farther.</summary>
        [Test]
        public void Charge_Tooltip()
        {
            var charge = Id(ChargeContent.Charge);
            AssertLines(_facts.Skill(charge), "Rushes at the enemy", "Damage 100% of physical attack", "Can't do anything for 1.5 s", "Range 2 to 6", Aimed, "Costs 10 mana", "Cooldown 12 s");
            AssertLines(_facts.NextLevel(charge, 1), "Next level:", "Range 2 to 7");
        }

        /// <summary>A skill that raises a dead member (Plan 06 M7); a level's raise names its own percent alone.</summary>
        [Test]
        public void Resurrection_Tooltip()
        {
            var resurrection = Id(ReviveContent.Resurrection);
            AssertLines(_facts.Skill(resurrection), "Raises a dead member of the group with 30% of health and mana", "Range 5", Aimed, "Costs 40 mana", "Cooldown 60 s");
            AssertLines(_facts.NextLevel(resurrection, 1), "Next level:", "Raises a dead member of the group with 45% of health and mana");
        }

        /// <summary>
        /// A known skill's tooltip by its level (Plan 06 M3 Task 4): "Level 2", what that level gives (its effect at the
        /// level's strength), and under "Next level:" only the next level's lines that differ from this level's (no effect
        /// duration or chance, and a range or a cooldown only when it changes).
        /// A skill of one level has no level lines; a level past the maximum reads as the maximum.
        /// </summary>
        [Test]
        public void Skill_Tooltip_LevelAndNextLevel()
        {
            AssertLines(_facts.SkillLevel(Id("whirlwind"), 2), "Level 2");
            AssertLines(_facts.Skill(Id("whirlwind"), 2), "Damage 175% of physical attack", "Range 0.5", Aimed, "Cooldown 10 s");
            AssertLines(_facts.NextLevel(Id("whirlwind"), 2), "Next level:", "Damage 200% of physical attack");
            AssertLines(_facts.Skill(Id("whirlwind"), 1), "Damage 150% of physical attack", "Range 0.5", Aimed, "Cooldown 10 s");
            Assert.That(_facts.Skill(Id("whirlwind"), 1), Is.EqualTo(_facts.Skill(Id("whirlwind"))), "a skill not known: its level 1");

            AssertLines(_facts.Skill(Id("battle_cry"), 2), "Physical attack +30% for 10 s", "Radius 6", "Cooldown 15 s");
            AssertLines(_facts.NextLevel(Id("battle_cry"), 1), "Next level:", "Physical attack +30%");

            Assert.That(_facts.SkillLevel(Id("pack_mule"), 1), Is.Empty, "one level");
            Assert.That(_facts.NextLevel(Id("pack_mule"), 1), Is.Empty);
            Assert.That(_facts.Skill(Id("whirlwind"), 9), Is.EqualTo(_facts.Skill(Id("whirlwind"), 3)), "cut to the maximum");
            Assert.That(_facts.SkillLevel(Id("nothing"), 1), Is.Empty);
            Assert.That(_facts.Skill(Id("nothing"), 2), Is.Empty);
            Assert.That(_facts.NextLevel(Id("nothing"), 1), Is.Empty);
        }

        /// <summary>A skill with a minimum range (Plan 06 M8) says from where to where it is used.</summary>
        [Test]
        public void Skill_Tooltip_RangeFromTo()
        {
            AssertLines(_facts.Skill(Id("lunge")), "Damage 100% of physical attack", "Range 2 to 6", Aimed, "Cooldown 12 s");
            AssertLines(_facts.Skill(Id("lunge"), 2), "Damage 100% of physical attack", "Range 2 to 7.5", Aimed, "Cooldown 12 s");
        }

        /// <summary>A level that reaches farther says so among the next level's lines, a shot with its user's ShotRange as in the skill's own.</summary>
        [Test]
        public void Skill_Tooltip_NextLevelsRange()
        {
            AssertLines(_facts.NextLevel(Id("lunge"), 1), "Next level:", "Range 2 to 7.5");
            AssertLines(_facts.NextLevel(Id("lunge"), 2), "Next level:", "Damage 120% of physical attack");
            AssertLines(_facts.NextLevel(Id("far_shot"), 1), "Next level:", "Range 8");
            AssertLines(_facts.NextLevel(Id("far_shot"), 1, shotRange: 10), "Next level:", "Range 9");
            AssertLines(_facts.NextLevel(Id("far_shot"), 2, shotRange: 10), "Maximum level");
            Assert.That(_facts.NextLevel(Id("lunge"), 1, shotRange: 10), Is.SameAs(_facts.NextLevel(Id("lunge"), 1)), "a blow reaches as far");
        }

        [Test]
        public void Skill_Tooltip_AtMax()
        {
            AssertLines(_facts.SkillLevel(Id("whirlwind"), 3), "Level 3");
            AssertLines(_facts.Skill(Id("whirlwind"), 3), "Damage 200% of physical attack", "Range 0.5", Aimed, "Cooldown 10 s");
            AssertLines(_facts.NextLevel(Id("whirlwind"), 3), "Maximum level");
        }

        /// <summary>
        /// What a use costs stands before the cooldown (Plan 06 M4), and among the next level's lines when it differs. A level
        /// that costs nothing says nothing, except as the next level of one that costs some.
        /// </summary>
        [Test]
        public void Skill_Tooltip_ManaCost()
        {
            AssertLines(_facts.Skill(Id("mana_strike"), 1), "Damage 100% of physical attack", "Range 0.5", Aimed, "Costs 8 mana", "Cooldown 5 s");
            AssertLines(_facts.NextLevel(Id("mana_strike"), 1), "Next level:", "Damage 120% of physical attack", "Costs 9 mana");
            AssertLines(_facts.NextLevel(Id("mana_strike"), 2), "Next level:", "Damage 140% of physical attack", "Cooldown 4 s");
            AssertLines(_facts.NextLevel(Id("mana_strike"), 3), "Next level:", "Costs 0 mana", "Cooldown 3 s");
            AssertLines(_facts.Skill(Id("mana_strike"), 4), "Damage 140% of physical attack", "Range 0.5", Aimed, "Cooldown 3 s");
        }

        /// <summary>
        /// While the character's mana is short, the level's own cost line is in UiConfig.WarningColor, as an unmet
        /// requirement's; the rest of the text, the next level's cost and a skill that costs nothing stay as they are.
        /// </summary>
        [Test]
        public void Skill_LacksMana_CostInWarningColor()
        {
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_config.WarningColor)}>";
            AssertLines(_facts.Skill(Id("mana_strike"), 1, lacksMana: true), "Damage 100% of physical attack", "Range 0.5", Aimed, $"{warning}Costs 8 mana</color>", "Cooldown 5 s");
            AssertLines(_facts.Skill(Id("mana_strike"), 2, lacksMana: true), "Damage 120% of physical attack", "Range 0.5", Aimed, $"{warning}Costs 9 mana</color>", "Cooldown 5 s");
            AssertLines(_facts.NextLevel(Id("mana_strike"), 1), "Next level:", "Damage 120% of physical attack", "Costs 9 mana");
            Assert.That(_facts.Skill(Id("mana_strike"), 4, lacksMana: true), Is.SameAs(_facts.Skill(Id("mana_strike"), 4)), "free");
            Assert.That(_facts.Skill(Id("nothing"), 1, lacksMana: true), Is.Empty);
        }

        /// <summary>
        /// Each line is in its kind's color (Yura, 2026-12-25), the next level's too: what the skill does, how it is used, its
        /// mana, its cooldown and the level lines.
        /// </summary>
        [Test]
        public void Skill_LineColors_ByKind()
        {
            var colors = _config.SkillLineColors;
            string level = default(ColorTag).Of(colors.Level);
            string gain = default(ColorTag).Of(colors.Gain);
            string use = default(ColorTag).Of(colors.Use);
            string mana = default(ColorTag).Of(colors.Mana);
            string cooldown = default(ColorTag).Of(colors.Cooldown);

            Assert.That(_facts.SkillLevel(Id("aimed_shot"), 2), Is.EqualTo($"{level}Level 2</color>"));
            Assert.That(_facts.NextLevel(Id("aimed_shot"), 2), Is.EqualTo($"{level}Maximum level</color>"));
            Assert.That(_facts.Skill(Id("aimed_shot")).Split('\n'), Is.EqualTo(new[]
            {
                $"{gain}{Lob}</color>", $"{gain}Damage 400% of physical attack</color>", $"{use}Range 6</color>", $"{use}{Aimed}</color>",
                $"{mana}Costs 10 mana</color>", $"{cooldown}Cooldown 8 s</color>",
            }));
            Assert.That(_facts.NextLevel(Id("mana_strike"), 3).Split('\n'), Is.EqualTo(new[] { $"{level}Next level:</color>", $"{mana}Costs 0 mana</color>", $"{cooldown}Cooldown 3 s</color>" }));
            Assert.That(_facts.Skill(Id("war_stance"), 1).Split('\n'), Is.EqualTo(new[]
            {
                $"{gain}Physical attack +25%</color>", $"{use}Stays on until switched off</color>", $"{mana}Drains 0.5 mana per second</color>",
            }));
            Assert.That(_facts.AsleepToggle, Is.EqualTo($"{mana}Asleep: wakes at 30% mana</color>"));
            Assert.That(_facts.Skill(Id("toughness")), Is.EqualTo($"{gain}Max health +10%</color>"), "a passive's bonus");
            Assert.That(_facts.Skill(Id("pack_mule")), Is.EqualTo($"{gain}Inventory +10 slots</color>"));

            // An item's text and an effect's have colors of their own.
            Assert.That(_facts.Use(Id("heal_potion")), Is.Not.Empty.And.Not.Contain("<color"));
            Assert.That(_facts.Use(Id(ReviveContent.Scroll)), Is.Not.Empty.And.Not.Contain("<color"));
            Assert.That(_facts.Effect(Id("poison")), Is.Not.Empty.And.Not.Contain("<color"));
        }

        /// <summary>The shipped colors of a skill's lines are opaque and far enough apart (RGB distance) to tell, as the item card's are.</summary>
        [Test]
        public void UiConfig_SkillLineColors_OpaqueAndApart()
        {
            const float Apart = 0.15f;
            var lines = _config.SkillLineColors;
            var colors = new[] { lines.Level, lines.Gain, lines.Use, lines.Mana, lines.Cooldown, _config.DescriptionColor, _config.TextColor, _config.WarningColor };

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
        /// A toggle (Plan 06 M4) says after its effect, which has no duration, how it works and what it drains; no level
        /// changes how it works, so the next level names the drain only when it differs.
        /// </summary>
        [Test]
        public void Toggle_Tooltip_Lines()
        {
            AssertLines(_facts.Skill(Id("war_stance"), 1), "Physical attack +25%", "Stays on until switched off", "Drains 0.5 mana per second");
            AssertLines(_facts.NextLevel(Id("war_stance"), 1), "Next level:", "Physical attack +30%");
            AssertLines(_facts.NextLevel(Id("war_stance"), 2), "Next level:", "Physical attack +35%", "Drains 1.25 mana per second");
            AssertLines(_facts.NextLevel(Id("war_stance"), 3), "Next level:", "Physical attack +40%", "Drains 0 mana per second");
            AssertLines(_facts.Skill(Id("war_stance"), 4), "Physical attack +40%", "Stays on until switched off");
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

        /// <summary>A mana restore stands after a heal, and among the next level's lines when it differs.</summary>
        [Test]
        public void Skill_Tooltip_ManaRestore()
        {
            AssertLines(_facts.Skill(Id("deep_breath"), 1), "Restores 10% of maximum health", "Restores 20% of maximum mana", "Cooldown 30 s");
            AssertLines(_facts.NextLevel(Id("deep_breath"), 1), "Next level:", "Restores 25% of maximum mana");
        }

        /// <summary>Damage over time that hits less often than every second says how often (Yura, 2026-12-23).</summary>
        [Test]
        public void Effect_HitsEveryThreeSeconds_SaysSo()
        {
            AssertLines(_facts.Effect(Id("venom")), "50% of magic attack every 3 s");
            AssertLines(_facts.Effect(Id("venom"), 100, 12), "12 damage every 3 s");
        }

        /// <summary>Damage over time from both attacks (Plan 07 M1) names both parts, as a hit does; on a unit it is one number.</summary>
        [Test]
        public void Effect_HitsOfBothAttacks_BothNamed()
        {
            AssertLines(_facts.Effect(Id("acid")), "30% of physical attack + 20% of magic attack per second");
            AssertLines(_facts.Effect(Id("acid"), 100, 7), "7 damage per second");
        }

        /// <summary>A level's strength is in the percent its skill's lines name (Plan 07 M1).</summary>
        [Test]
        public void Skill_DamageOverTime_ScaledByLevel()
        {
            AssertLines(_facts.NextLevel(Id("open_wound"), 1), "Next level:", "44% of physical attack per second");
        }

        /// <summary>A strength that leaves less than a percent says 1%, as a hit takes at least 1.</summary>
        [Test]
        public void Skill_DamageOverTime_AtLeastOnePercent()
        {
            AssertLines(_facts.NextLevel(Id("acid_drop"), 1), "Next level:", "1% of physical attack + 1% of magic attack per second");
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
            AssertLines(_facts.Effect(Id("burn"), 150, 6), "Physical defense -3", "6 damage per second");
            AssertLines(_facts.Effect(Id("burn"), 125, 5), "Physical defense -2", "5 damage per second");
            Assert.That(_facts.Effect(Id("battle_cry_fx"), 100, 0), Is.SameAs(_facts.Effect(Id("battle_cry_fx"))));
            Assert.That(_facts.Effect(Id("nothing"), 150, 3), Is.Empty);
        }

        /// <summary>Two archers' bleedings are of one strength and hurt differently: neither shows the other's number.</summary>
        [Test]
        public void Effect_OtherHitDamage_OtherText()
        {
            AssertLines(_facts.Effect(Id("poison"), 100, 3), "3 damage per second");
            AssertLines(_facts.Effect(Id("poison"), 100, 9), "9 damage per second");
            AssertLines(_facts.Effect(Id("poison"), 100, 3), "3 damage per second");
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
            Assert.That(_facts.Requirements(Id("jab"), Holding(WeaponType.Wand)), Is.EqualTo("Weapon: one-handed sword, two-handed axe, spear, shield, physical bow, magic bow, staff, wand"));
            Assert.That(_facts.Requirements(Id("spark"), Holding(WeaponType.OneHandedStaff)), Is.EqualTo("Weapon: one-handed staff"));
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
            _facts.NextLevel(whirlwind, 2);
            // Twice: the first writes the text, the second is the first to compare its key, for which .NET makes each key part's
            // comparer once per process (EqualityComparer<SkillBonus>.Default).
            for (int i = 0; i < 2; i++)
            {
                _facts.Skill(whirlwind, 1, bonus: bonus);
                _facts.NextLevel(whirlwind, 1, bonus);
            }

            _facts.Use(item);
            _facts.Effect(effect);
            _facts.Effect(skillEffect, 150, 0);
            _facts.Effect(effect, 100, 6);
            _facts.Requirements(whirlwind, default);
            _facts.TryGetSetOf(gloves, out var warmSet);
            _ = _facts.SetPieces(warmSet).Count;

            Assert.That(() =>
            {
                _facts.Read();
                _facts.Skill(skill);
                _facts.Skill(whirlwind, 2);
                _facts.Skill(whirlwind, 2, lacksMana: true);
                _facts.Skill(aimed, 1, lacksMana: true, shotRange: 10);
                _facts.SkillLevel(whirlwind, 2);
                _facts.NextLevel(whirlwind, 2);
                _facts.Skill(whirlwind, 1, bonus: bonus);
                _facts.NextLevel(whirlwind, 1, bonus);
                _facts.Use(item);
                _facts.Effect(effect);
                _facts.Effect(skillEffect, 150, 0);
                _facts.Effect(effect, 100, 6);
                _facts.Requirements(whirlwind, default);
                _facts.Requirements(whirlwind, Holding(WeaponType.OneHandedAxe));
                _facts.TryGetSetOf(gloves, out var set);
                _ = _facts.SetPieces(set).Count;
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
        /// A regeneration (Plan 06 M4 Task 1): a final stat's hundredths as points with one decimal, an amount something gives as
        /// whole points, both per regeneration step in seconds; a share of it is a plain percent.
        /// </summary>
        [Test]
        public void StatLine_Regeneration_PerIntervalOfConfig()
        {
            var text = new StringBuilder(64);
            Assert.That(Written(text, StatFormat.PerInterval, 100), Is.EqualTo("1.0 / 5 s"));
            Assert.That(Written(text, StatFormat.PerInterval, 1059), Is.EqualTo("10.5 / 5 s"), "cut to a tenth, never more than it gives");
            Assert.That(Amount(text, StatFormat.PerInterval, 2, false), Is.EqualTo("+2 / 5 s"));
            Assert.That(Amount(text, StatFormat.PerInterval, -2, false), Is.EqualTo("-2 / 5 s"));
            Assert.That(Amount(text, StatFormat.PerInterval, 50, true), Is.EqualTo("+50%"));

            var line = new StatLine { Format = StatFormat.PerInterval };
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
            Assert.That(Written(text, StatFormat.Tiles, 0), Is.EqualTo("+0"));
            Assert.That(Written(text, StatFormat.Tiles, 10), Is.EqualTo("+1 tile"));
            Assert.That(Written(text, StatFormat.Tiles, 25), Is.EqualTo("+2.5 tiles"));
            Assert.That(Amount(text, StatFormat.Tiles, 10, false), Is.EqualTo("+1 tile"));
            Assert.That(Amount(text, StatFormat.Tiles, -5, false), Is.EqualTo("-0.5 tiles"));
            Assert.That(Amount(text, StatFormat.Tiles, 50, true), Is.EqualTo("+50%"));
            var line = new StatLine { Format = StatFormat.Tiles };
            line.AppendTotal(text.Clear(), 10, isPercent: false, _facts.PerInterval);
            Assert.That(text.ToString(), Is.EqualTo("1 tile"));

            Assert.That(() => line.Append(text.Clear(), 25, _facts.PerInterval), Is.Not.AllocatingGCMemory());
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

                AssertLines(_facts.Skill(Id("battle_cry")), "Physical attack +25% for 10 s", "Radius 6", "Cooldown 15 s");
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
                    new SkillLevelDefinition { Range = 7.5f, CooldownTicks = 120, DamagePercent = 120 },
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
            content.Skills.Add(new SkillDefinition { Key = "far_sight", IsPassive = true, PassiveModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.ShotRange, Flat = 10 } } });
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
                    | WeaponType.OneHandedStaff | WeaponType.TwoHandedStaff | WeaponType.Wand,
            });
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
            new StatLine { Format = format }.AppendAmount(text.Clear(), amount, isPercent, _facts.PerInterval);
            return text.ToString();
        }

        private string Written(StringBuilder text, StatFormat format, int value)
        {
            new StatLine { Format = format }.Append(text.Clear(), value, _facts.PerInterval);
            return text.ToString();
        }

        private string FirstLineOfAimedShot()
        {
            var facts = new ContentFacts(_sim.World, _config, _assets);
            facts.Read();
            return facts.Skill(Id("aimed_shot")).Split('\n')[0];
        }

        /// <summary>The lines' words, without their kinds' colors (Skill_LineColors_ByKind has those); the warning color stays.</summary>
        private void AssertLines(string text, params string[] lines)
        {
            Assert.That(text.Split('\n').Select(WordsOf), Is.EqualTo(lines));
        }

        private string WordsOf(string line)
        {
            var colors = _config.SkillLineColors;
            foreach (var color in new[] { colors.Level, colors.Gain, colors.Use, colors.Mana, colors.Cooldown })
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
