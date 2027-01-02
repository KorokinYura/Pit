using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    public sealed class CharacterAITests
    {
        private const int TargetHealth = 100_000;
        private const string AllyHeal = "ally_heal";
        /// <summary>Center to center: a target out of the reach of every skill here.</summary>
        private const float TargetFar = 7f;

        [Test]
        public void AutoWarrior_KillsRat()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            var rat = Rat(sim);

            for (int tick = 0; tick < 600 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            // A dead enemy is removed in its death tick.
            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.GreaterThan(0));
        }

        [Test]
        public void GroupBuff_UsedWhenLooped()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.Tick(2);

            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);
        }

        /// <summary>Autobattle's looped buff counts at the level the caster knows it at (LevelledContent: battle_cry level 3, power 150).</summary>
        [Test]
        public void Autobattle_LoopedBuff_CastAtKnownLevel()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create());
            var hero = sim.Hire("hero", "warrior");
            sim.SetKnownLevel(hero, "battle_cry", 3);
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.Tick(2);

            var cry = sim.EntityManager.GetBuffer<ActiveEffect>(hero).AsNativeArray().ToArray().Single(effect => effect.EffectId == new ContentId("battle_cry_fx"));
            Assert.That((cry.Level, cry.PowerPercent), Is.EqualTo((3, 150)));
        }

        /// <summary>A looped mana potion is drunk below the character's own threshold (30% at the hire).</summary>
        [Test]
        public void Autobattle_BelowManaThreshold_DrinksLoopedPotion()
        {
            using var sim = PotionDrinker(out var hero, "mana_potion");

            sim.SetMana(hero, 29);
            sim.Tick(3);

            Assert.That(ManaOf(sim, hero), Is.EqualTo(69));
            Assert.That(sim.CountOf(hero, "mana_potion"), Is.EqualTo(2));

            sim.SetManaThreshold(hero, 70);
            sim.Tick(40);
            Assert.That(sim.CountOf(hero, "mana_potion"), Is.EqualTo(1), "its own threshold, raised");
        }

        [Test]
        public void Autobattle_AtThreshold_KeepsPotion()
        {
            using var sim = PotionDrinker(out var hero, "mana_potion");

            sim.SetMana(hero, 30);
            sim.Tick(5);
            Assert.That(sim.CountOf(hero, "mana_potion"), Is.EqualTo(3));

            sim.SetManaThreshold(hero, 0);
            sim.SetMana(hero, 0);
            sim.Tick(5);
            Assert.That(sim.CountOf(hero, "mana_potion"), Is.EqualTo(3), "0: never");
        }

        /// <summary>Both low: the earlier slot's potion first, the other in a later decision.</summary>
        [Test]
        public void Autobattle_ManaAndHealthLow_SlotOrder([Values] bool isManaFirst)
        {
            string first = isManaFirst ? "mana_potion" : "heal_potion";
            string second = isManaFirst ? "heal_potion" : "mana_potion";
            using var sim = PotionDrinker(out var hero, first, second);
            sim.SetMana(hero, 10);
            sim.EntityManager.SetHealth(hero, 20);

            for (int tick = 0; tick < 5 && sim.CountOf(hero, first) == 3; tick++)
            {
                sim.Tick();
            }

            Assert.That((sim.CountOf(hero, first), sim.CountOf(hero, second)), Is.EqualTo((2, 3)), "the earlier slot");
            sim.Tick(3);
            Assert.That((sim.CountOf(hero, first), sim.CountOf(hero, second)), Is.EqualTo((2, 2)), "then the later one");
        }

        /// <summary>A looped group or ally skill that restores mana waits until someone it reaches is below its own threshold.</summary>
        [TestCase(SkillTarget.Group)]
        [TestCase(SkillTarget.Ally)]
        public void Autobattle_ManaRestoreForOthers_WhenOneIsBelowItsThreshold(SkillTarget target)
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "clear_mind", Target = target, Range = 6f, CooldownTicks = 300, ManaPercent = 25 });
            using var sim = new SimTestWorld(content);
            var caster = sim.Hire("caster", "warrior");
            var other = sim.Hire("other", "warrior");
            sim.SetKnownLevel(caster, "clear_mind", 1);
            sim.SetSkillBarSlot(caster, 0, "clear_mind", null, true);
            sim.SendGroup(sim.CreateGroup(caster, other), "arena");
            sim.SetMana(other, 30);

            sim.Tick(5);
            Assert.That(ManaOf(sim, other), Is.EqualTo(30), "nobody is below: it waits");

            sim.SetMana(other, 29);
            sim.Tick(3);
            Assert.That(ManaOf(sim, other), Is.EqualTo(54));
        }

        /// <summary>
        /// A looped ally heal goes to the member with the lowest share of its health (Yura, 2026-12-23), neither the first in the
        /// group's order nor the one with the least health.
        /// </summary>
        [Test]
        public void Autobattle_HealsMostWounded_NotFirst()
        {
            using var sim = new SimTestWorld(AllyHealContent());
            var (caster, first, second) = HealerAndTwo(sim);
            sim.AddModifier(second, StatType.MaxHp, 100);
            sim.Tick();
            Assert.That(sim.EntityManager.StatsInPoints(second).MaxHp, Is.EqualTo(200), "precondition");

            SetHealth(sim, first, 40);
            SetHealth(sim, second, 60);
            sim.Tick();

            AssertHealed(sim, caster, second);
        }

        /// <summary>Autobattle's heal is lost on a member out of its range at the impact, unlike one on a member named by hand.</summary>
        [Test]
        public void Autobattle_Heal_MemberLeavesReachDuringCast_Lost()
        {
            var content = AllyHealContent();
            content.Skills.Find(skill => skill.Key == AllyHeal).ImpactTicks = 4;
            using var sim = new SimTestWorld(content);
            var (caster, _, wounded) = HealerAndTwo(sim);
            SetHealth(sim, wounded, 40);
            sim.Tick();
            AssertHealed(sim, caster, wounded);
            uint impact = sim.EntityManager.GetComponentData<Swing>(caster).ImpactTick;

            sim.Teleport(wounded, new float2(8.5f, 8.5f));
            while (sim.CurrentTick <= impact)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(caster), Is.False, "precondition: over");
            Assert.That(sim.EntityManager.HealthOf(wounded), Is.EqualTo(40));
        }

        /// <summary>The order the group lists them in doesn't break a tie, the lower id does, as for a use by hand.</summary>
        [Test]
        public void Autobattle_HealTie_LowerIdWins()
        {
            using var sim = new SimTestWorld(AllyHealContent());
            var (caster, first, second) = HealerAndTwo(sim, isLowerIdLast: true);
            Assert.That(sim.EntityManager.GetComponentData<PersistentId>(second).Value, Is.LessThan(sim.EntityManager.GetComponentData<PersistentId>(first).Value), "precondition");

            SetHealth(sim, first, 40);
            SetHealth(sim, second, 40);
            sim.Tick();

            AssertHealed(sim, caster, second);
        }

        /// <summary>One above its own threshold is no patient, however wounded: the heal goes to one below its own.</summary>
        [Test]
        public void Autobattle_EachMembersOwnThreshold()
        {
            using var sim = new SimTestWorld(AllyHealContent());
            var (caster, first, second) = HealerAndTwo(sim);
            sim.SetHealThreshold(first, 20);
            sim.SetHealThreshold(second, 80);

            SetHealth(sim, first, 30);
            SetHealth(sim, second, 70);
            sim.Tick();

            AssertHealed(sim, caster, second);
        }

        /// <summary>A looped ally skill reaches as far as at the level its user knows it at: 3 at the first, 6 at the second.</summary>
        [Test]
        public void Autobattle_AllyHeal_ReachesAtKnownLevel([Values] bool isRaised)
        {
            var content = AllyHealContent();
            var heal = content.Skills.Find(skill => skill.Key == AllyHeal);
            heal.Range = 3f;
            heal.Raises.Add(new SkillLevelDefinition { CooldownTicks = heal.CooldownTicks, HealAmount = heal.HealAmount, Range = 6f });
            using var sim = new SimTestWorld(content, decisions: false);
            var (caster, wounded, _) = HealerAndTwo(sim);
            sim.SetKnownLevel(caster, AllyHeal, isRaised ? 2 : 1);
            // Centers 5 apart: edges 4.4, between the two ranges.
            sim.Teleport(caster, new float2(2f, 5f));
            sim.Teleport(wounded, new float2(7f, 5f));
            SetHealth(sim, wounded, 40);

            sim.EnableSystem<CharacterDecisionSystem>();
            sim.Tick();

            AssertTried(sim, caster, isRaised ? AllyHeal : null);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(caster).Target, Is.EqualTo(isRaised ? wounded : Entity.Null));
        }

        /// <summary>A looped ally skill that heals nobody still goes to the first member in the group's order that lacks its effect.</summary>
        [Test]
        public void Autobattle_AllyBuff_FirstInGroupOrder()
        {
            var content = AllyHealContent();
            var skill = content.Skills.Find(definition => definition.Key == AllyHeal);
            (skill.HealAmount, skill.Effect) = (0, "rage_fx");
            using var sim = new SimTestWorld(content, decisions: false);
            var (caster, first, second) = HealerAndTwo(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(caster).Add(new ActiveEffect { EffectId = new ContentId("rage_fx"), Source = caster, RemainingTicks = 100, Level = 1, PowerPercent = 100 });
            SetHealth(sim, second, 10);

            sim.EnableSystem<CharacterDecisionSystem>();
            sim.Tick();

            AssertHealed(sim, caster, first);
        }

        /// <summary>
        /// A looped healing over time goes, with no enemy anywhere, to one below its heal threshold that holds none, and to nobody
        /// else: of several to the lowest share of health, as a heal at once.
        /// </summary>
        [Test]
        public void Autobattle_HealOverTime_MostWoundedWithoutOne()
        {
            using var sim = new SimTestWorld(RenewingContent());
            var (caster, first, second) = HealerAndTwo(sim);
            Renews(sim, caster);
            sim.AddModifier(second, StatType.MaxHp, 100);
            sim.Tick(5);
            Assert.That(sim.SkillsSwung(caster, 40), Is.Empty, "nobody is hurt");

            SetHealth(sim, first, 40);
            SetHealth(sim, second, 60);
            sim.Tick();
            Assert.That(SwingOn(sim, caster), Is.EqualTo((RenewalContent.Renewal, second)), "30% against 40%");

            var targets = TargetsOf(sim, caster, 60);
            Assert.That(targets, Is.EqualTo(new[] { first }), "the other one while the first runs");
        }

        /// <summary>Above its threshold, or with one that runs, whoever's and however weak, nobody gets one.</summary>
        [Test]
        public void Autobattle_HealOverTime_HeldOrUnhurt_None([Values] bool isHeld)
        {
            using var sim = new SimTestWorld(RenewingContent(), decisions: false);
            var (caster, first, second) = HealerAndTwo(sim);
            Renews(sim, caster);
            sim.SetKnownLevel(caster, RenewalContent.Renewal, 3);
            sim.Tick();
            SetHealth(sim, first, isHeld ? 20 : 60);
            if (isHeld)
            {
                new ExclusiveBuffStage(sim).AddEffect(first, RenewalContent.RenewalEffect, level: 1, source: second, hitDamage: 1);
            }

            sim.EnableSystem<CharacterDecisionSystem>();

            Assert.That(sim.SkillsSwung(caster, 20), Is.Empty);
        }

        /// <summary>
        /// Two with a looped Renewal, the weaker staff's of the higher level, and one who stays wounded for a minute: each is cast
        /// only while none runs, none is tried over a stronger one, and it never runs out of Renewals.
        /// </summary>
        [Test]
        public void Autobattle_TwoHealersOverTime_NeverRecastOverOne()
        {
            var content = RenewingContent();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = TargetHealth;
            using var sim = new SimTestWorld(content);
            var (strong, wounded, weak) = HealerAndTwo(sim);
            Renews(sim, strong, RenewalContent.HeavyStaff);
            Renews(sim, weak);
            sim.SetKnownLevel(weak, RenewalContent.Renewal, 3);
            sim.Tick();
            SetHealth(sim, wounded, 100);
            var casts = new List<Entity>();
            int without = 0;
            for (int tick = 0; tick < 600; tick++)
            {
                bool isHeld = HasEffect(sim, wounded, RenewalContent.RenewalEffect);
                sim.Tick();
                without += isHeld ? 0 : 1;
                foreach (var healer in new[] { strong, weak })
                {
                    Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(healer).Value, Is.Not.EqualTo(SkillUseResult.StrongerEffectActive), $"tick {tick}");
                    var swing = sim.EntityManager.GetComponentData<Swing>(healer);
                    if (swing.StartTick == sim.CurrentTick)
                    {
                        Assert.That((swing.Target, isHeld), Is.EqualTo((wounded, false)), $"tick {tick}");
                        casts.Add(healer);
                    }
                }
            }

            Assert.That(casts, Has.Count.InRange(5, 10), "one a healer at most each time one is over");
            Assert.That(without, Is.LessThan(60), "a cast apart");
        }

        /// <summary>Autobattle walks the whole skill bar, whichever page the player sees, in slot order.</summary>
        [Test]
        public void LoopedSlotOnHiddenPage_StillUsedByAutobattle()
        {
            using var sim = new SimTestWorld();
            // Nothing is used before the tick counting below.
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Solo(sim, "arena");
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            Assert.That(bar.Length, Is.EqualTo(30), "precondition: three pages");
            bar[0] = new SkillBarSlot { ItemId = new ContentId("rage_potion"), IsLooped = true };
            bar[25] = new SkillBarSlot { SkillId = new ContentId("battle_cry"), IsLooped = true };
            sim.Give(hero, "rage_potion", 1);
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.EnableSystem<CharacterDecisionSystem>();
            int potionTick = -1, cryTick = -1;

            for (int tick = 0; tick < 20; tick++)
            {
                sim.Tick();
                potionTick = potionTick < 0 && HasEffect(sim, hero, "rage_fx") ? tick : potionTick;
                cryTick = cryTick < 0 && HasEffect(sim, hero, "battle_cry_fx") ? tick : cryTick;
            }

            Assert.That(cryTick, Is.GreaterThanOrEqualTo(0), "slot 25 is used");
            Assert.That(potionTick, Is.GreaterThanOrEqualTo(0).And.LessThan(cryTick), "slot 0 goes first");
        }

        /// <summary>
        /// Review focus 2 (M2): a looped skill the swing start would refuse, for its requirements (whirlwind tied to swords and
        /// axes, the warrior holding no weapon) or for its mana (M4: whirlwind costs more than is left), is skipped for the
        /// next looped one, and the warrior keeps fighting with its basic attack instead of standing there trying it.
        /// </summary>
        [Test]
        public void Autobattle_SkipsUnusableLoopedSkill_UsesNext([Values] bool lacksMana)
        {
            var content = lacksMana ? new TestContent().Create() : new TestContent().CreateWithBoundWhirlwind();
            content.Skills.Find(skill => skill.Key == "whirlwind").ManaCost = lacksMana ? 8 : 0;
            using var sim = new SimTestWorld(content);
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Solo(sim, "arena");
            sim.SetMana(hero, 7);
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                bar[slot] = default;
            }

            bar[0] = new SkillBarSlot { SkillId = new ContentId("whirlwind"), IsLooped = true };
            bar[1] = new SkillBarSlot { SkillId = new ContentId("battle_cry"), IsLooped = true };
            var rat = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 4.5f));
            sim.EnableSystem<CharacterDecisionSystem>();
            var whirlwind = new ContentId("whirlwind");
            var slash = new ContentId("slash");
            bool slashed = false;

            for (int tick = 0; tick < 600 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
                var swing = sim.EntityManager.GetComponentData<Swing>(hero);
                var last = sim.EntityManager.GetComponentData<LastSkillResult>(hero);
                Assert.That(swing.SkillId, Is.Not.EqualTo(whirlwind), $"whirlwind swung in tick {tick}");
                Assert.That(last.Value, Is.Not.EqualTo(SkillUseResult.RequirementsNotMet).And.Not.EqualTo(SkillUseResult.NoMana), $"whirlwind tried in tick {tick}");
                slashed |= swing.SkillId == slash;
            }

            var cry = new ContentId("battle_cry");
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(hero).AsNativeArray().ToArray().Any(cooldown => cooldown.SkillId == cry), Is.True, "the next looped skill is used");
            Assert.That(slashed, Is.True, "the basic attack is used");
            Assert.That(sim.EntityManager.Exists(rat), Is.False, "the rat is fought to death");
        }

        /// <summary>
        /// The same for a charge, used from 2 to 6 away (Plan 06 M8), at a rat beside the warrior: it is passed over and not even
        /// tried, and nobody steps back for it. At a rat 4.4 away it goes first.
        /// </summary>
        [Test]
        public void Autobattle_SkipsUnusableLoopedSkill_UsesNext_TooClose([Values] bool isTooClose)
        {
            const string charge = ChargeContent.Charge;
            var content = new ChargeContent().Add(new StunContent().Add(new TestContent().Create()));
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = TargetHealth;
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Solo(sim, "arena");
            sim.PutOnBar(hero, 0, charge, isLooped: true);
            sim.PutOnBar(hero, 1, "battle_cry", isLooped: true);
            sim.SpawnEnemy("rat", "arena", new float2(isTooClose ? 2.5f : 6.5f, 1.5f));
            sim.Tick();
            var place = sim.LocalPosition(hero);
            sim.EnableSystem<CharacterDecisionSystem>();

            var swings = sim.SkillsSwung(hero, 60);

            Assert.That(swings, Has.Member(Id("battle_cry")).And.Member(Id("slash")));
            Assert.That(swings[0], Is.EqualTo(Id(isTooClose ? "battle_cry" : charge)));
            Assert.That(swings, isTooClose ? Has.No.Member(Id(charge)) : Has.Member(Id(charge)));
            if (isTooClose)
            {
                Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).SkillId, Is.Not.EqualTo(Id(charge)), "not even tried");
                Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.1f), "it stands");
            }
        }

        /// <summary>A looped area skill (Plan 06 M6) waits until the target is within its reach: it isn't swung at nobody on the way.</summary>
        [Test]
        public void Autobattle_AreaSkill_NobodyInRadius_WalksOn()
        {
            var content = new AreaContent().Add(new TestContent().Create());
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = TargetHealth;
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = Solo(sim, "arena");
            sim.PutOnBar(hero, 0, AreaContent.Spin, isLooped: true);
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 1.5f));
            sim.Tick();
            var start = sim.LocalPosition(hero);

            Assert.That(sim.SkillsSwung(hero, 10), Has.No.Member(Id(AreaContent.Spin)), "nobody around");
            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).SkillId, Is.Not.EqualTo(Id(AreaContent.Spin)), "not even tried");
            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(start.x + 0.5f), "it walks to the rat");
            Assert.That(sim.SkillsSwung(hero, 100), Does.Contain(Id(AreaContent.Spin)), "used once the rat is around it");
        }

        /// <summary>The shipped Blade storm is worth its use on a single enemy too: autobattle doesn't wait for a crowd.</summary>
        [Test]
        public void Autobattle_BladeStorm_OneEnemy_Used()
        {
            AssertUsedOnOneRat("blade_storm");
        }

        /// <summary>The shipped Cleave too, on the target its reach covers.</summary>
        [Test]
        public void Autobattle_Cleave_Used()
        {
            AssertUsedOnOneRat("cleave", "hatchet");
        }

        /// <summary>The shipped Double strike too.</summary>
        [Test]
        public void Autobattle_DoubleStrike_Used()
        {
            AssertUsedOnOneRat("double_strike");
        }

        /// <summary>
        /// A looped wave is used on whoever stands within its circle, also when that is not the target, and only a boss, which
        /// nothing pushes (Yura, 2026-12-24); then the hero goes on toward its target.
        /// </summary>
        [TestCase("rat")]
        [TestCase("rat_king")]
        public void Autobattle_Wave_EnemyNearIsNotTheTarget_UsedThenWalksOn(string nearKey)
        {
            using var sim = new SimTestWorld(WaveContent(), decisions: false);
            var (hero, near, far) = BesideOneAttackedByAnother(sim, nearKey, 1.5f, TargetFar, PushContent.Wave);

            sim.Tick();
            AssertTried(sim, hero, PushContent.Wave);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Target, Is.EqualTo(near), "it turns to the one it hits");

            sim.Tick();
            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, far)));
        }

        /// <summary>With both in the circle it is used on the hero's own target, though the other stands nearer.</summary>
        [Test]
        public void Autobattle_Wave_TargetAndNearerEnemy_TurnsToTheTarget()
        {
            using var sim = new SimTestWorld(WaveContent(), decisions: false);
            var (hero, _, target) = BesideOneAttackedByAnother(sim, "rat", 1.5f, 2.2f, PushContent.Wave);

            sim.Tick();

            AssertTried(sim, hero, PushContent.Wave);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Target, Is.EqualTo(target));
        }

        /// <summary>
        /// The one near is walled in, so nobody is a target: the wave needs none. It is used again only when its cooldown is over,
        /// and the hero stands meanwhile.
        /// </summary>
        [Test]
        public void Autobattle_Wave_NoTarget_UsedOncePerCooldown()
        {
            using var sim = new SimTestWorld(WithWalledInCell(WaveContent()), decisions: false);
            var hero = BesideWalledInKing(sim);
            var place = sim.LocalPosition(hero);

            Assert.That(sim.SkillsSwung(hero, PushContent.WaveCooldown), Is.EqualTo(new[] { Id(PushContent.Wave) }));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "precondition: no target");
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f), "precondition: it stands");
            Assert.That(sim.SkillsSwung(hero, 5), Is.EqualTo(new[] { Id(PushContent.Wave) }), "ready again");
        }

        [Test]
        public void Autobattle_Wave_NoMana_NotTried()
        {
            var content = WithWalledInCell(WaveContent());
            content.Skills.Find(skill => skill.Key == PushContent.Wave).ManaCost = 8;
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = BesideWalledInKing(sim);

            sim.SetMana(hero, 7);
            sim.Tick(5);
            AssertTried(sim, hero, null);

            sim.SetMana(hero, 8);
            sim.Tick();
            AssertTried(sim, hero, PushContent.Wave);
        }

        /// <summary>The circle is the one at the known level, from edge to edge: 2 at the first, 3 at the second.</summary>
        [TestCase(1, 1.9f, true)]
        [TestCase(1, 2.1f, false)]
        [TestCase(2, 2.9f, true)]
        [TestCase(2, 3.1f, false)]
        public void Autobattle_Wave_OnlyWithinItsCircle(int level, float edges, bool isUsed)
        {
            var content = WaveContent();
            content.Skills.Find(skill => skill.Key == PushContent.Wave).Raises[0].Range = 3f;
            using var sim = new SimTestWorld(content, decisions: false);
            var (hero, _, _) = BesideOneAttackedByAnother(sim, "rat", edges + 0.6f, TargetFar, PushContent.Wave);
            sim.SetKnownLevel(hero, PushContent.Wave, level);

            sim.Tick();

            AssertTried(sim, hero, isUsed ? PushContent.Wave : null);
        }

        [Test]
        public void Autobattle_Wave_EnemyInAnotherLocation_NotTried()
        {
            using var sim = new SimTestWorld(WaveContent(), decisions: false);
            var hero = Solo(sim, "arena");
            LoopOnly(sim, hero, PushContent.Wave);
            sim.SpawnEnemy("rat", "field", sim.LocalPosition(hero) + new float2(0f, 1.5f));
            sim.Tick();

            sim.EnableSystem<CharacterDecisionSystem>();
            sim.Tick(5);

            AssertTried(sim, hero, null);
        }

        /// <summary>The wave waits for its slot's turn as any skill, also with only a boss near (Yura, 2026-12-24).</summary>
        [Test]
        public void Autobattle_Wave_OnlyBossNear_SlotOrder([Values] bool isWaveFirst)
        {
            var order = isWaveFirst ? new[] { PushContent.Wave, "battle_cry" } : new[] { "battle_cry", PushContent.Wave };
            using var sim = new SimTestWorld(WaveContent(), decisions: false);
            var (hero, _, _) = BesideOneAttackedByAnother(sim, "rat_king", 1.5f, TargetFar, order);

            Assert.That(sim.SkillsSwung(hero, 2), Is.EqualTo(order.Select(Id)));
        }

        /// <summary>
        /// Every other skill on enemies still asks for its target, whoever else is near: one that strikes all around, the taunt,
        /// and one that pushes a single enemy.
        /// </summary>
        [TestCase(AreaContent.Spin)]
        [TestCase(TauntContent.Taunt)]
        [TestCase(PushContent.Shove)]
        public void Autobattle_OtherSkill_EnemyNearIsNotTheTarget_WalksOn(string skill)
        {
            var content = new TauntContent().Add(new AreaContent().Add(WaveContent()));
            using var sim = new SimTestWorld(content, decisions: false);
            var (hero, _, far) = BesideOneAttackedByAnother(sim, "rat", 1.5f, TargetFar, skill);

            sim.Tick();

            AssertTried(sim, hero, null);
            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, far)));
        }

        /// <summary>
        /// A skill for whoever comes near (Ring of frost, Plan 07 M2) leaves a calm enemy within its circle alone: the hero goes on
        /// to its target.
        /// </summary>
        [Test]
        public void Autobattle_NearSkill_CalmEnemyNear_WalksOn()
        {
            using var sim = new SimTestWorld(NearSkillContent(), decisions: false);
            var (hero, _, far) = BesideOneAttackedByAnother(sim, "rat", 1.5f, TargetFar, AreaContent.Spin);

            sim.Tick();

            AssertTried(sim, hero, null);
            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, far)));
        }

        [Test]
        public void Autobattle_NearSkill_TargetWithin_TurnsToTheTarget()
        {
            using var sim = new SimTestWorld(NearSkillContent(), decisions: false);
            var (hero, _, target) = BesideOneAttackedByAnother(sim, "rat", 1.5f, 2.2f, AreaContent.Spin);

            sim.Tick();

            AssertTried(sim, hero, AreaContent.Spin);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Target, Is.EqualTo(target));
        }

        /// <summary>
        /// The one near is walled in, so it is nobody's target: it is used while that one is after a member of the hero's group,
        /// the hero or another, and neither while it is calm nor while it is after a stranger.
        /// </summary>
        [TestCase("hero", true)]
        [TestCase("friend", true)]
        [TestCase("stranger", false)]
        [TestCase(null, false)]
        public void Autobattle_NearSkill_EnemyNearIsNotTheTarget_UsedIfItFightsTheGroup(string? isAfter, bool isUsed)
        {
            using var sim = new SimTestWorld(WithWalledInCell(NearSkillContent()), decisions: false);
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, sim.Hire("friend", "warrior")), "arena");
            sim.SendGroup(sim.CreateGroup(sim.Hire("stranger", "warrior")), "arena");
            LoopOnly(sim, hero, AreaContent.Spin);
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            var king = sim.SpawnEnemy("rat_king", "arena", new float2(3.5f, 5.5f));
            sim.EntityManager.SetComponentData(king, new EnemyTarget { Value = isAfter == null ? Entity.Null : sim.FindCharacter(isAfter) });
            sim.Tick();
            sim.EnableSystem<CharacterDecisionSystem>();

            sim.Tick();

            AssertTried(sim, hero, isUsed ? AreaContent.Spin : null);
        }

        /// <summary>
        /// The same for a skill tied to a kind of bow (M5): with the Rune bow in its hands the archer passes over Power shot, looped
        /// before Arcane arrow, which any bow shoots, and shoots on; with the Short bow it uses both.
        /// </summary>
        [Test]
        public void Autobattle_SkipsUnusableLoopedSkill_UsesNext_BowSkills()
        {
            using var sim = NewShootingRange(out var archer);
            sim.SetKnownLevel(archer, ArcherContent.ArcaneArrow, 1);
            sim.PutOnBar(archer, 0, ArcherContent.PowerShot, isLooped: true);
            sim.PutOnBar(archer, 1, ArcherContent.ArcaneArrow, isLooped: true);
            sim.Equip(archer, BowContent.RuneBow, 0);
            sim.Tick();
            sim.SpawnEnemy("rat", "arena", new float2(6.5f, 1.5f));

            var withRuneBow = sim.SkillsSwung(archer, 100);
            sim.Equip(archer, BowContent.ShortBow, 0);
            sim.Tick();
            var withShortBow = sim.SkillsSwung(archer, 100);

            Assert.That(withRuneBow, Has.Member(Id(ArcherContent.ArcaneArrow)).And.Member(Id(BowContent.Shot)).And.No.Member(Id(ArcherContent.PowerShot)));
            Assert.That(withShortBow, Has.Member(Id(ArcherContent.PowerShot)).And.Member(Id(ArcherContent.ArcaneArrow)).And.Member(Id(BowContent.Shot)));
        }

        /// <summary>
        /// Power shot goes first and again as soon as it is ready, Hobbling shot right after it; between them the bow's own shots,
        /// from where the archer stands.
        /// </summary>
        [Test]
        public void Autobattle_Archer_PowerShotThenShots()
        {
            using var sim = NewShootingRange(out var archer);
            var place = sim.LocalPosition(archer);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(6.5f, 1.5f));

            var swings = sim.SkillsSwung(archer, 85);

            Assert.That(swings.Take(2), Is.EqualTo(new[] { Id(ArcherContent.PowerShot), Id(ArcherContent.HobblingShot) }));
            Assert.That(swings.Skip(2).TakeWhile(skill => skill == Id(BowContent.Shot)).Count(), Is.InRange(3, 4), "8 seconds of a shot every 2");
            Assert.That(swings.Skip(2).First(skill => skill != Id(BowContent.Shot)), Is.EqualTo(Id(ArcherContent.PowerShot)), "ready again");
            Assert.That(math.distance(sim.LocalPosition(archer), place), Is.LessThan(0.01f), "it stands");
            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(PointReads.Hundredths(TargetHealth)));
        }

        /// <summary>Learned, Eagle eye lets it shoot at a target 6.9 from its edge without a step; without it the archer walks up to 6 first.</summary>
        [Test]
        public void EagleEye_ShootsFromSeven([Values] bool knowsIt)
        {
            using var sim = NewShootingRange(out var archer);
            if (knowsIt)
            {
                sim.Gold = 500;
                sim.SetLevel(archer, 3);
                sim.Learn(archer, ArcherContent.EagleEye);
                sim.Tick();
            }

            var place = sim.LocalPosition(archer);
            sim.SpawnEnemy("rat", "arena", place + new float2(7.5f, 0f));

            var swings = sim.SkillsSwung(archer, 40);

            Assert.That(swings, Is.Not.Empty);
            Assert.That(math.distance(sim.LocalPosition(archer), place), knowsIt ? Is.LessThan(0.01f) : Is.GreaterThan(0.5f));
        }

        /// <summary>Without its bow it is a poor warrior: its two shots, looped, hold nothing up, and it walks to the target and slashes.</summary>
        [Test]
        public void Autobattle_ArcherWithoutBow_WalksUpAndSlashes()
        {
            using var sim = NewShootingRange(out var archer);
            sim.MoveItem(sim.EquipmentOf(archer), 0, sim.InventoryOf(archer), 0);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(6.5f, 1.5f));

            var swings = sim.SkillsSwung(archer, 100);

            Assert.That(swings.Distinct(), Is.EqualTo(new[] { Id("slash") }));
            Assert.That(math.distance(sim.LocalPosition(archer), sim.LocalPosition(rat)) - 0.6f, Is.LessThan(0.6f), "at melee range");
            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(PointReads.Hundredths(TargetHealth)));
        }

        /// <summary>Every looped skill costs more mana than there is: it fights on with its basic attack, which is free.</summary>
        [Test]
        public void Autobattle_NoManaAtAll_BasicAttacks()
        {
            var content = new TestContent().Create();
            var costly = new[] { "whirlwind", "battle_cry", "second_wind" };
            foreach (string key in costly)
            {
                content.Skills.Find(skill => skill.Key == key).ManaCost = 1;
            }

            using var sim = new SimTestWorld(content);
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Solo(sim, "arena");
            sim.SetMana(hero, 0);
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                bar[slot] = new SkillBarSlot { SkillId = new ContentId(costly[slot % costly.Length]), IsLooped = true };
            }

            var rat = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 4.5f));
            sim.EnableSystem<CharacterDecisionSystem>();

            for (int tick = 0; tick < 600 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.Not.EqualTo(SkillUseResult.NoMana), $"a costly skill tried in tick {tick}");
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "the rat is fought to death");
            var used = sim.EntityManager.GetBuffer<SkillCooldown>(hero).AsNativeArray().ToArray().Select(cooldown => cooldown.SkillId);
            Assert.That(used, Is.EqualTo(new[] { new ContentId("slash") }));
        }

        /// <summary>A looped Group buff is wanted while any living member of the group lacks it, not only the caster.</summary>
        [Test]
        public void GroupBuff_RecastWhenAMemberLacksIt()
        {
            using var sim = new SimTestWorld();
            var caster = sim.Hire("caster", "warrior");
            var member = sim.Hire("member", "warrior");
            // Only the caster has the buff on its bar.
            var memberBar = sim.EntityManager.GetBuffer<SkillBarSlot>(member);
            memberBar[0] = default;
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.SendGroup(sim.CreateGroup(caster, member), "arena");
            sim.EntityManager.GetBuffer<ActiveEffect>(caster).Add(new ActiveEffect { EffectId = new ContentId("battle_cry_fx"), Source = caster, RemainingTicks = 100, Level = 1, PowerPercent = 100 });
            sim.EnableSystem<CharacterDecisionSystem>();

            sim.Tick();

            Assert.That(HasEffect(sim, member, "battle_cry_fx"), Is.True);
        }

        /// <summary>Only a member within the group buff's Range (battle_cry: 6, edge to edge) makes it wanted.</summary>
        [Test]
        public void Autobattle_GroupBuff_EffectMissingOnlyOnFarMember_NotUsed()
        {
            using var sim = new SimTestWorld();
            // Centers 8 apart: edges 7, past the range.
            var (caster, member) = BuffedCasterAndMember(sim, centers: 8f);

            sim.Tick();

            Assert.That(HasEffect(sim, member, "battle_cry_fx"), Is.False);
            var cry = new ContentId("battle_cry");
            var cooldowns = sim.EntityManager.GetBuffer<SkillCooldown>(caster).AsNativeArray().ToArray();
            Assert.That(cooldowns.Any(cooldown => cooldown.SkillId == cry && cooldown.ReadyTick > sim.CurrentTick), Is.False, "not used");
        }

        [Test]
        public void Autobattle_GroupBuff_EffectMissingOnNearMember_Used()
        {
            using var sim = new SimTestWorld();
            // Centers 7 apart: edges exactly 6, the range.
            var (_, member) = BuffedCasterAndMember(sim, centers: 7f);

            sim.Tick();

            Assert.That(HasEffect(sim, member, "battle_cry_fx"), Is.True);
        }

        /// <summary>A looped group skill reaches as far as at the level its user knows it at: 6 at the first, 8 at the second.</summary>
        [Test]
        public void Autobattle_GroupBuff_ReachesAtKnownLevel([Values] bool isRaised)
        {
            var content = new TestContent().Create();
            var cry = content.Skills.Find(skill => skill.Key == "battle_cry");
            cry.Raises.Add(new SkillLevelDefinition { CooldownTicks = cry.CooldownTicks, Range = 8f });
            using var sim = new SimTestWorld(content);
            // Centers 8 apart: edges 7, between the two ranges.
            var (caster, member) = BuffedCasterAndMember(sim, centers: 8f, level: isRaised ? 2 : 1);

            sim.Tick();

            AssertTried(sim, caster, isRaised ? "battle_cry" : null);
            Assert.That(HasEffect(sim, member, "battle_cry_fx"), Is.EqualTo(isRaised));
        }

        [Test]
        public void Manual_Observed_MoveCommandReachesPoint()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);

            sim.OrderManualMove(hero, new float2(1.5f, 6.5f));
            sim.Tick(30);

            Assert.That(math.distance(sim.LocalPosition(hero), new float2(1.5f, 6.5f)), Is.LessThan(0.15f));
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        /// <summary>A click on a pond: the hero walks to the shore nearest to the click, the order holds that cell's center.</summary>
        [Test]
        public void MoveOrder_OnWater_WalksToTheShore()
        {
            using var sim = new SimTestWorld(WithPond());
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);

            sim.OrderManualMove(hero, new float2(3.5f, 4.6f));
            Assert.That(OrderOf(sim, hero).Position, Is.EqualTo(sim.ToWorld("arena", new float2(2.5f, 4.5f))));
            sim.Tick(30);

            Assert.That(math.distance(sim.LocalPosition(hero), new float2(2.5f, 4.5f)), Is.LessThan(0.15f));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void MoveOrder_OnWater_NearestShoreCutOff_TakesOneItCanReach()
        {
            var content = WithPond();
            content.Locations.Find(location => location.Key == "arena").BlockedCells.AddRange(new[] { new int2(1, 4), new int2(2, 3), new int2(2, 5) });
            using var sim = new SimTestWorld(content);
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);

            sim.OrderManualMove(hero, new float2(3.5f, 4.6f));
            sim.Tick(30);

            Assert.That(math.distance(sim.LocalPosition(hero), new float2(3.5f, 2.5f)), Is.LessThan(0.15f));
        }

        /// <summary>
        /// A click on the far half of a fence one cell thick: the hero walks up to it on its own side, not round to the other, though the
        /// click is nearer to that.
        /// </summary>
        [TestCase(2.5f, 3.5f)]
        [TestCase(6.5f, 5.5f)]
        public void MoveOrder_OnAFence_StaysOnItsSide(float from, float expected)
        {
            var content = new TestContent().Create();
            new TestContent().AddLow(content.Locations.Find(location => location.Key == "arena"), Enumerable.Range(0, 6).Select(y => new int2(4, y)).ToArray());
            using var sim = new SimTestWorld(content);
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);
            sim.Teleport(hero, new float2(from, 2.5f));
            float farHalf = from < 4.5f ? 4.9f : 4.1f;

            sim.OrderManualMove(hero, new float2(farHalf, 3.5f));

            Assert.That(OrderOf(sim, hero).Position, Is.EqualTo(sim.ToWorld("arena", new float2(expected, 3.5f))));
        }

        /// <summary>Only something low is walked up to: an order onto a wall ends without a step, as ever.</summary>
        [Test]
        public void MoveOrder_OnWall_EndsWithoutAStep()
        {
            var content = new TestContent().Create();
            content.Locations.Find(location => location.Key == "arena").BlockedCells.Add(new int2(4, 4));
            using var sim = new SimTestWorld(content);
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);
            var start = sim.LocalPosition(hero);

            sim.OrderManualMove(hero, new float2(4.5f, 4.5f));
            sim.Tick(5);

            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void Manual_AttackOrder_ChasesAndKills()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            TakeControl(sim, hero);
            sim.SetAutoAttack(hero, false);
            var rat = sim.SpawnEnemy("rat", "field", new float2(1.5f, 6.5f));

            sim.OrderManualAttack(hero, rat);
            for (int tick = 0; tick < 200 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "the rat died and was removed");
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        /// <summary>Manual control doesn't turn into autobattle while the player looks elsewhere (Yura, 2026-12-25).</summary>
        [Test]
        public void Manual_NotObserved_BehavesAsObserved()
        {
            ulong auto = RunInField(ControlMode.Auto, observe: false);
            ulong manualElsewhere = RunInField(ControlMode.Manual, observe: false);
            ulong manualObserved = RunInField(ControlMode.Manual, observe: true);

            Assert.That(manualElsewhere, Is.EqualTo(manualObserved));
            Assert.That(manualElsewhere, Is.Not.EqualTo(auto), "a manual hero without orders looks no farther than its auto-attack");
        }

        /// <summary>The view goes to the hub or to another group and comes back: the hero walks on to where it was sent.</summary>
        [Test]
        public void MoveOrder_ViewGoesAwayAndComesBack_WalksOn([Values] bool toOtherGroup)
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);
            var elsewhere = Entity.Null;
            if (toOtherGroup)
            {
                elsewhere = sim.CreateGroup(sim.Hire("other", "warrior"));
                sim.SendGroup(elsewhere, "cellar");
            }

            var place = new float2(8.5f, 8.5f);
            sim.OrderManualMove(hero, place);
            sim.Tick(3);

            foreach (var watched in new[] { elsewhere, sim.EntityManager.GetComponentData<GroupMember>(hero).Group })
            {
                var before = sim.LocalPosition(hero);
                sim.Observe(watched);
                sim.Tick(3);
                Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move));
                Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(math.distance(before, place) - 0.5f), "it walks on");
            }

            sim.Tick(60);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.15f));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void ControlMode_Unknown_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");

            sim.SetControlMode(hero, (ControlMode)5);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo("Unknown control mode."));
            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Auto));
        }

        [Test]
        public void ManualCommand_RejectedWhenNotObserved()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.SetControlMode(hero, ControlMode.Manual);
            var start = sim.LocalPosition(hero);

            sim.OrderManualMove(hero, new float2(1.5f, 6.5f));

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
            sim.Tick(10);
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        [Test]
        public void SetControlMode_ResetsOrder()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);
            sim.OrderManualMove(hero, new float2(8.5f, 8.5f));

            sim.SetControlMode(hero, ControlMode.Auto);

            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Auto));
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void Manual_NoOrders_AttacksInRangeWithoutMoving()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            TakeControl(sim, hero);
            sim.Teleport(hero, new float2(11.5f, 10.5f));
            sim.Tick();
            var start = sim.LocalPosition(hero);
            var rat = Rat(sim);

            // Two hits (12 each) leave the 30 HP rat alive, so it can still be inspected.
            sim.Tick(15);

            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(PointReads.Hundredths(30)));
        }

        [Test]
        public void UnreachableEnemy_UnitIdlesWithoutException()
        {
            using var sim = new SimTestWorld(FieldWithWalledInSpawn());
            var hero = Solo(sim, "field");
            var start = sim.LocalPosition(hero);
            Assert.That(sim.EntityManager.Exists(Rat(sim)), Is.True);

            Assert.DoesNotThrow(() => sim.Tick(300));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        [Test]
        public void UnreachableEnemy_SkippedForReachableOne()
        {
            using var sim = new SimTestWorld(FieldWithWalledInSpawn());
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "field");
            var reachable = sim.SpawnEnemy("rat", "field", new float2(1.5f, 15.5f));

            for (int tick = 0; tick < 200 && sim.EntityManager.Exists(reachable); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(reachable), Is.False, "the walled-in rat is nearer but unreachable");
        }

        /// <summary>
        /// A path search that fails (a budget of one cell closes only the start) drops the target: the next decision picks
        /// another enemy.
        /// </summary>
        [Test]
        public void Autobattle_PathFails_PicksAnotherEnemy()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            var near = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 5.5f));
            var far = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);

            sim.Tick();
            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(path.PathFailed, Is.True, "precondition: the path to the nearest rat failed");
            Assert.That(path.PlannedTarget, Is.EqualTo(Position(sim, near)), "precondition: it went for the nearest rat");
            // Back to the normal budget, so the walk to the next pick is found (a failed walk would end at once).
            sim.SetSearchBudget(budget);

            sim.Tick();

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, far)), "the dropped rat is skipped");
        }

        [Test]
        public void Autobattle_DroppedTarget_NotPickedUntilRetryTicks()
        {
            using var sim = new SimTestWorld();
            int retryTicks = DropOnlyRat(sim, out var hero, out _);

            for (int tick = 1; tick < retryTicks; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, $"{tick} ticks after the drop, a path would be found now");
            }
        }

        [Test]
        public void Autobattle_DroppedTarget_PickedAgainAfterRetryTicks()
        {
            using var sim = new SimTestWorld();
            int retryTicks = DropOnlyRat(sim, out var hero, out var rat);

            sim.Tick(retryTicks);

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, rat)), "picked again in the tick UnreachableRetryTicks after the drop");
        }

        /// <summary>
        /// Three unreachable rats (every search fails): each costs one failed search, then stays dropped, so over
        /// UnreachableRetryTicks ticks there are at most three, not one per tick.
        /// </summary>
        [Test]
        public void Autobattle_ThreeUnreachable_AtMostThreeFailedSearchesPerRetryTicks()
        {
            using var sim = new SimTestWorld();
            int retryTicks = SetRetryTicks(sim, 20);
            sim.DisableSystem<EnemyDecisionSystem>();
            Solo(sim, "arena");
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.5f));
            sim.SetSearchBudget(1);

            int failed = 0;
            for (int tick = 0; tick < retryTicks; tick++)
            {
                sim.Tick();
                failed += sim.LastPathSearches().FailedPaths;
            }

            Assert.That(failed, Is.EqualTo(3), "one failed search per rat, then each stays dropped");
        }

        /// <summary>
        /// Five rats dropped one after another: the fifth drop replaces the oldest, so the first rat is picked again. The
        /// replaced drop was still waiting, so the walk to it starts only at RepathTick.
        /// </summary>
        [Test]
        public void Autobattle_FifthDrop_ReplacesOldest()
        {
            using var sim = new SimTestWorld();
            SetRetryTicks(sim, 100);
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            // Nearest first: each is picked after the ones before it are dropped.
            var first = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.5f));
            sim.SpawnEnemy("rat", "arena", new float2(7.5f, 1.5f));
            var fifth = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);

            // Tick 1 fails toward the first rat; ticks 2 to 5 drop one rat each and fail toward the next.
            sim.Tick(5);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PlannedTarget, Is.EqualTo(Position(sim, fifth)), "precondition: four rats dropped, the fifth failed");
            sim.SetSearchBudget(budget);

            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "a waiting drop was pushed out: no new walk before RepathTick");
            int interval = sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            for (int tick = 0; tick < interval && !sim.EntityManager.IsComponentEnabled<MoveIntent>(hero); tick++)
            {
                sim.Tick();
            }

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, first)), "the fifth drop pushed out the first, the oldest");
        }

        /// <summary>
        /// Six unreachable rats (every search fails) are more than DroppedTarget.Capacity: once a drop pushes out an enemy
        /// still waiting for its RetryTick, the character starts no walk toward a new target before its RepathTick, so it
        /// fails at most one search per RepathIntervalTicks (main's rate), not one per tick, and keeps trying.
        /// </summary>
        [Test]
        public void Autobattle_SixUnreachable_AtMostOneFailedSearchPerRepathInterval()
        {
            using var sim = new SimTestWorld();
            SetRetryTicks(sim, 1000);
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.5f));
            sim.SpawnEnemy("rat", "arena", new float2(7.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.SetSearchBudget(1);
            int interval = sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            Assert.That(DroppedTarget.Capacity, Is.LessThan(6), "precondition: more unreachable rats than the drops remembered");

            // Ticks 1 to 5 fail toward five rats; the drops of the first four fill DroppedTarget.
            sim.Tick(5);
            var failedTicks = new System.Collections.Generic.List<uint>();
            for (int tick = 0; tick < interval * 4; tick++)
            {
                sim.Tick();
                int failed = sim.LastPathSearches().FailedPaths;
                Assert.That(failed, Is.LessThanOrEqualTo(1), "one character");
                if (failed > 0)
                {
                    failedTicks.Add(sim.EntityManager.GetComponentData<PathState>(hero).SearchTick);
                }
            }

            Assert.That(failedTicks.Count, Is.GreaterThanOrEqualTo(3), "it keeps trying the rats");
            for (int i = 1; i < failedTicks.Count; i++)
            {
                Assert.That(failedTicks[i] - failedTicks[i - 1], Is.GreaterThanOrEqualTo((uint)interval), $"failed searches at ticks {string.Join(", ", failedTicks)}");
            }
        }

        /// <summary>
        /// Four unreachable rats fill DroppedTarget without pushing a waiting one out: the reachable rat behind them is
        /// walked to in the decision that drops the fourth, with no wait for RepathTick.
        /// </summary>
        [Test]
        public void Autobattle_FourUnreachable_ReachableOneWalkedToAtOnce()
        {
            using var sim = new SimTestWorld();
            SetRetryTicks(sim, 100);
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            // Nearest first: each is picked after the ones before it are dropped.
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.5f));
            sim.SpawnEnemy("rat", "arena", new float2(7.5f, 1.5f));
            var reachable = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);

            // Tick 1 fails toward the first rat; ticks 2 to 4 drop one rat each and fail toward the next.
            sim.Tick(4);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition: the fourth failed");
            sim.SetSearchBudget(budget);

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<DroppedTarget>(hero).Entries.Length, Is.EqualTo(DroppedTarget.Capacity), "precondition: four dropped");
            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, reachable)));
        }

        /// <summary>
        /// A failed walk toward loot drops the enemy standing within RetargetDistance of the loot (Yura, 2026-12-08), as
        /// a failed walk toward an enemy does.
        /// </summary>
        [Test]
        public void Autobattle_LootWalkFails_DropsEnemyAtLoot()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            // 7 from the hero, beyond LootSafeRadius (5): the loot is walked to before the rat on it is fought.
            var tail = sim.DropItem("rat_tail", 1, "arena", new float2(1.5f, 8.5f));
            var rat = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.LessThan(6f), "precondition");
            sim.SetSearchBudget(1);

            sim.Tick();
            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(path.PathFailed, Is.True, "precondition: the walk failed");
            Assert.That(path.PlannedTarget, Is.EqualTo(Position(sim, tail)), "precondition: it walked toward the loot");

            sim.Tick();

            var dropped = sim.EntityManager.GetComponentData<DroppedTarget>(hero).Entries;
            Assert.That(dropped.Length, Is.EqualTo(1));
            Assert.That(dropped[0].Target, Is.EqualTo(rat));
        }

        /// <summary>A dropped rat that comes within basic attack range is still fought (it hits back in melee).</summary>
        [Test]
        public void Autobattle_DroppedTargetInReach_StillFought()
        {
            using var sim = new SimTestWorld();
            DropOnlyRat(sim, out var hero, out var rat, retryTicks: 100);
            for (int tick = 0; tick < 6; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "precondition: dropped, though a path would be found");
            }

            // 0.3 from the hero's edge: within the slash's 0.5.
            sim.Teleport(rat, sim.LocalPosition(hero) + new float2(0f, 0.9f));
            sim.Tick(10);

            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(PointReads.Hundredths(30)));
        }

        [Test]
        public void Autobattle_DroppedTargetInReach_AutoAttackOff_LeftAlone()
        {
            using var sim = new SimTestWorld();
            DropOnlyRat(sim, out var hero, out var rat, retryTicks: 100);
            sim.SetAutoAttack(hero, false);

            sim.Teleport(rat, sim.LocalPosition(hero) + new float2(0f, 0.9f));
            sim.Tick(10);

            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.EqualTo(PointReads.Hundredths(30)));
        }

        /// <summary>
        /// Only an enemy within RetargetDistance of the failed search's goal is dropped: a rat that moved farther from
        /// that point is picked again (and its new spot is searched for).
        /// </summary>
        [Test]
        public void Autobattle_EnemyFartherThanRetargetDistanceFromFailedGoal_NotDropped()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            var rat = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 5.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition: the path failed");
            sim.SetSearchBudget(budget);

            // 1.0 from the failed goal, beyond RetargetDistance (0.5).
            sim.Teleport(rat, new float2(2.5f, 5.5f));
            Assert.That(sim.GetSingleton<MovementRules>().RetargetDistance, Is.LessThan(1f), "precondition");
            sim.Tick();

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, rat)), "not dropped: it goes for the rat's new spot");
        }

        /// <summary>
        /// A looped shot whose line a tree blocks is skipped, not tried every tick: the warrior walks toward its target for
        /// its melee attack, and shoots on the way as soon as the line opens.
        /// </summary>
        [Test]
        public void Autobattle_LoopedShot_BlockedLine_Walks()
        {
            var content = new ShootContent().Add(new TestContent().Create(), cooldownTicks: 1000);
            content.Locations.Find(location => location.Key == "arena").BlockedCells.Add(new int2(4, 1));
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = sim.Hire("hero", "warrior");
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            bar[0] = new SkillBarSlot { SkillId = new ContentId(ShootContent.Shoot), IsLooped = true };
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            var start = sim.LocalPosition(hero);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 1.5f));

            sim.Tick();
            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, rat)));
            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.None), "not tried");
            for (int tick = 0; tick < 100 && sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value == SkillUseResult.None; tick++)
            {
                sim.Tick();
            }

            var result = sim.EntityManager.GetComponentData<LastSkillResult>(hero);
            Assert.That((result.SkillId, result.Value), Is.EqualTo((new ContentId(ShootContent.Shoot), SkillUseResult.Used)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.GreaterThan(0.2f), "it walked first");
            Assert.That(math.distance(sim.LocalPosition(hero), sim.LocalPosition(rat)), Is.GreaterThan(2f), "from far out of melee reach");
        }

        private int SetRetryTicks(SimTestWorld sim, int retryTicks)
        {
            var rules = sim.GetSingleton<DecisionRules>();
            rules.UnreachableRetryTicks = retryTicks;
            sim.SetSingleton(rules);
            return retryTicks;
        }

        /// <summary>
        /// A lone hero in the arena whose path to the only rat failed, then decided once more (the drop tick); the search
        /// budget is back to normal, so a new search would find the path. Returns UnreachableRetryTicks.
        /// </summary>
        private int DropOnlyRat(SimTestWorld sim, out Entity hero, out Entity rat, int retryTicks = 10)
        {
            SetRetryTicks(sim, retryTicks);
            sim.DisableSystem<EnemyDecisionSystem>();
            hero = Solo(sim, "arena");
            rat = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 5.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition: the path failed");
            sim.SetSearchBudget(budget);

            sim.Tick();
            return retryTicks;
        }

        private float2 MoveTarget(SimTestWorld sim, Entity character)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(character), Is.True, "it walks");
            return sim.EntityManager.GetComponentData<MoveIntent>(character).TargetPosition;
        }

        private float2 Position(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;
        }

        /// <summary>Test content whose field rat zone (its one cell (10, 10)) is enclosed by walls.</summary>
        private ContentDefinitions FieldWithWalledInSpawn()
        {
            var content = new TestContent().Create();
            var field = content.Locations.Find(l => l.Key == "field");
            for (int x = 9; x <= 11; x++)
            {
                for (int y = 9; y <= 11; y++)
                {
                    if (x != 10 || y != 10)
                    {
                        field.BlockedCells.Add(new int2(x, y));
                    }
                }
            }

            return content;
        }

        /// <summary>The hash after a lone warrior spent 500 ticks in the field with the given control.</summary>
        private ulong RunInField(ControlMode mode, bool observe)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            sim.EntityManager.SetComponentData(hero, new Control { Mode = mode });
            var group = sim.CreateGroup(hero);
            sim.Observe(observe ? group : Entity.Null);
            sim.SendGroup(group, "field");
            sim.Tick(500);
            // The hash includes the watched group and the control mode; what is compared is the outcome.
            sim.Observe(Entity.Null);
            sim.EntityManager.SetComponentData(hero, new Control { Mode = ControlMode.Auto });
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>A hero alone in the arena, nobody to fight, with three of each potion looped from the bar's first slot on.</summary>
        private SimTestWorld PotionDrinker(out Entity hero, params string[] potions)
        {
            var sim = new SimTestWorld();
            try
            {
                hero = sim.Hire("hero", "warrior");
                for (int slot = 0; slot < potions.Length; slot++)
                {
                    sim.Give(hero, potions[slot], 3);
                    sim.SetSkillBarSlot(hero, slot, null, potions[slot], true);
                }

                sim.SendGroup(sim.CreateGroup(hero), "arena");
                return sim;
            }
            catch
            {
                // The test's using never runs for a helper that did not return.
                sim.Dispose();
                throw;
            }
        }

        /// <summary>The shipped archer, as hired, alone in the arena at (1.5, 1.5), with enemies that stand still and that no test kills.</summary>
        private SimTestWorld NewShootingRange(out Entity archer)
        {
            var content = new ArcherContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = TargetHealth;
            var sim = new SimTestWorld(content, enemyDecisions: false);
            try
            {
                archer = sim.HireAfterStarter("archer", ArcherContent.Archer);
                sim.SendGroup(sim.CreateGroup(archer), "arena");
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>A warrior that knows the shipped skill, loops it and holds this weapon swings it at the one rat near it.</summary>
        private void AssertUsedOnOneRat(string skill, string weapon = "rusty_sword")
        {
            var content = new ShippedContent().Create();
            new ShippedContent().UseTestMaps(content);
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = TargetHealth;
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = Solo(sim, "arena");
            sim.Equip(hero, weapon, 0);
            sim.SetKnownLevel(hero, skill, 1);
            sim.PutOnBar(hero, 0, skill, isLooped: true);
            sim.SpawnEnemy("rat", "arena", new float2(3.5f, 1.5f));

            Assert.That(sim.SkillsSwung(hero, 50), Does.Contain(Id(skill)));
        }

        /// <summary>The test content with the pushing skills, and a rat king nothing pushes.</summary>
        private ContentDefinitions WaveContent()
        {
            var content = new PushContent().Add(new TestContent().Create());
            content.Enemies.Find(enemy => enemy.Key == "rat_king").IsControlImmune = true;
            return content;
        }

        /// <summary>The wave's content with spin, two tiles wide and for whoever comes near.</summary>
        private ContentDefinitions NearSkillContent()
        {
            var content = new AreaContent().Add(WaveContent());
            var spin = content.Skills.Find(skill => skill.Key == AreaContent.Spin);
            (spin.Range, spin.StrikesWhoComesNear) = (2f, true);
            return content;
        }

        /// <summary>The arena's cell (3, 5) with a wall all around it.</summary>
        private ContentDefinitions WithWalledInCell(ContentDefinitions content)
        {
            var arena = content.Locations.Find(location => location.Key == "arena");
            for (int x = 2; x <= 4; x++)
            {
                for (int y = 4; y <= 6; y++)
                {
                    if (x != 3 || y != 5)
                    {
                        arena.BlockedCells.Add(new int2(x, y));
                    }
                }
            }

            return content;
        }

        /// <summary>
        /// In a world made with decisions held: a hero with only these skills looped, an enemy this far from it, center to center,
        /// and its target, a rat so far from it to the side that is after it (defend goes for that one first). The characters
        /// decide from the next tick on; the enemies stand.
        /// </summary>
        private (Entity Hero, Entity Near, Entity Far) BesideOneAttackedByAnother(SimTestWorld sim, string nearKey, float centers, float targetCenters, params string[] skills)
        {
            var place = new float2(1.5f, 5f);
            var hero = Solo(sim, "arena");
            LoopOnly(sim, hero, skills);
            sim.Teleport(hero, place);
            var near = sim.SpawnEnemy(nearKey, "arena", place + new float2(0f, centers));
            var far = sim.SpawnEnemy("rat", "arena", place + new float2(targetCenters, 0f));
            sim.EntityManager.SetComponentData(far, new EnemyTarget { Value = hero });
            // The physics world has them after a tick.
            sim.Tick();
            sim.EnableSystem<CharacterDecisionSystem>();
            return (hero, near, far);
        }

        /// <summary>
        /// In a world made with decisions held and the arena's walled-in cell: a hero with only the wave looped, and in that cell a
        /// rat king, 1.4 from edge to edge, out of the reach of its slash. The characters decide from the next tick on.
        /// </summary>
        private Entity BesideWalledInKing(SimTestWorld sim)
        {
            var hero = Solo(sim, "arena");
            LoopOnly(sim, hero, PushContent.Wave);
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            sim.SpawnEnemy("rat_king", "arena", new float2(3.5f, 5.5f));
            sim.Tick();
            sim.EnableSystem<CharacterDecisionSystem>();
            return hero;
        }

        /// <summary>The character knows these skills, looped from the bar's first slot on, and has nothing else on the bar.</summary>
        private void LoopOnly(SimTestWorld sim, Entity character, params string[] skills)
        {
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                bar[slot] = default;
            }

            for (int slot = 0; slot < skills.Length; slot++)
            {
                sim.SetKnownLevel(character, skills[slot], 1);
                sim.PutOnBar(character, slot, skills[slot], isLooped: true);
            }
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }

        /// <summary>The test content and a skill that heals an ally within 6; the enemies are far from the arena.</summary>
        private ContentDefinitions AllyHealContent()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = AllyHeal, Target = SkillTarget.Ally, Range = 6f, CooldownTicks = 300, HealAmount = 5 });
            return content;
        }

        /// <summary>The same with the skills and staves of RenewalContent.</summary>
        private ContentDefinitions RenewingContent()
        {
            return new RenewalContent().Add(AllyHealContent());
        }

        /// <summary>From here on the character has nothing looped but Renewal, and a staff to cast it with.</summary>
        private void Renews(SimTestWorld sim, Entity character, string staff = RenewalContent.LightStaff)
        {
            sim.SetKnownLevel(character, RenewalContent.Renewal, 1);
            sim.PutOnBar(character, 0, RenewalContent.Renewal, isLooped: true);
            sim.Equip(character, staff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
        }

        private (string Skill, Entity Target) SwingOn(SimTestWorld sim, Entity caster)
        {
            var swing = sim.EntityManager.GetComponentData<Swing>(caster);
            return (swing.SkillId == new ContentId(RenewalContent.Renewal) ? RenewalContent.Renewal : "another", swing.Target);
        }

        /// <summary>Whom the casts begun in this many ticks are on, in order.</summary>
        private List<Entity> TargetsOf(SimTestWorld sim, Entity caster, int ticks)
        {
            var targets = new List<Entity>();
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.Tick();
                var swing = sim.EntityManager.GetComponentData<Swing>(caster);
                if (swing.StartTick == sim.CurrentTick)
                {
                    targets.Add(swing.Target);
                }
            }

            return targets;
        }

        /// <summary>In the group's order: one with nothing but the looped ally heal on its bar, and two with empty bars.</summary>
        private (Entity Caster, Entity First, Entity Second) HealerAndTwo(SimTestWorld sim, bool isLowerIdLast = false)
        {
            var caster = sim.Hire("caster", "warrior");
            var hired = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior") };
            var (first, second) = isLowerIdLast ? (hired[1], hired[0]) : (hired[0], hired[1]);
            foreach (var character in new[] { caster, first, second })
            {
                var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(character);
                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bar[slot] = default;
                }
            }

            sim.SetKnownLevel(caster, AllyHeal, 1);
            sim.PutOnBar(caster, 0, AllyHeal, isLooped: true);
            sim.SendGroup(sim.CreateGroup(caster, first, second), "arena");
            return (caster, first, second);
        }

        private void SetHealth(SimTestWorld sim, Entity unit, int health)
        {
            sim.EntityManager.SetHealth(unit, health);
        }

        /// <summary>The caster started its ally skill in this tick, on this member.</summary>
        private void AssertHealed(SimTestWorld sim, Entity caster, Entity member)
        {
            var swing = sim.EntityManager.GetComponentData<Swing>(caster);
            Assert.That((swing.SkillId, swing.Target, swing.StartTick), Is.EqualTo((new ContentId(AllyHeal), member, sim.CurrentTick)));
        }

        /// <summary>The one skill the character has tried so far, and it was used; null: it has tried none.</summary>
        private void AssertTried(SimTestWorld sim, Entity character, string? skillKey)
        {
            var last = sim.EntityManager.GetComponentData<LastSkillResult>(character);
            var expected = skillKey != null ? (Id(skillKey), SkillUseResult.Used) : (default, SkillUseResult.None);
            Assert.That((last.SkillId, last.Value), Is.EqualTo(expected));
        }

        private int ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit).Current;
        }

        /// <summary>A warrior sent alone to the location on autobattle; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim, string locationKey)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), locationKey);
            return hero;
        }

        /// <summary>The test content with a pond on the arena, (3, 3) to (6, 6).</summary>
        private ContentDefinitions WithPond()
        {
            var content = new TestContent().Create();
            var cells = Enumerable.Range(0, 16).Select(i => new int2(3 + i % 4, 3 + i / 4)).ToArray();
            new TestContent().AddLow(content.Locations.Find(location => location.Key == "arena"), cells);
            return content;
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(hero);
        }

        /// <summary>Manual control and observation of the hero's group, as the player taking over.</summary>
        private void TakeControl(SimTestWorld sim, Entity hero)
        {
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
        }

        private Entity Rat(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var id = new ContentId("rat");
            return enemies.ToArray().Single(enemy => sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == id);
        }

        /// <summary>
        /// A caster with battle_cry looped, known at this level, and its effect on at the same one, and a member without
        /// the effect or the skill on its bar, sent to the arena as one group with decisions held; bodies of radius 0.5 on
        /// one row, their centers this far apart.
        /// </summary>
        private (Entity Caster, Entity Member) BuffedCasterAndMember(SimTestWorld sim, float centers, int level = 1)
        {
            var caster = sim.Hire("caster", "warrior");
            sim.SetKnownLevel(caster, "battle_cry", level);
            var member = sim.Hire("member", "warrior");
            var memberBar = sim.EntityManager.GetBuffer<SkillBarSlot>(member);
            memberBar[0] = default;
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.SendGroup(sim.CreateGroup(caster, member), "arena");
            sim.EntityManager.GetBuffer<ActiveEffect>(caster).Add(new ActiveEffect { EffectId = new ContentId("battle_cry_fx"), Source = caster, RemainingTicks = 100, Level = level, PowerPercent = 100 });
            foreach (var (unit, x) in new[] { (caster, 1f), (member, 1f + centers) })
            {
                sim.EntityManager.SetComponentData(unit, new BodyRadius { Value = 0.5f });
                sim.Teleport(unit, new float2(x, 5f));
            }

            sim.EnableSystem<CharacterDecisionSystem>();
            return (caster, member);
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == id);
        }
    }
}
