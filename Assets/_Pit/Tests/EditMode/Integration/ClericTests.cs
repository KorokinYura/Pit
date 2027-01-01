using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// What the Cleric learns (Plan 07 M3), played on the shipped content with a warrior and a mage: its blessings beside Battle
    /// cry, and its whole bar looped. Except in the long fight, the rats have 100 000 health and stand still.
    /// </summary>
    public sealed class ClericTests
    {
        private const string Arena = "arena";
        private const string BattleCry = "battle_cry";
        private const string BattleCryEffect = "battle_cry_fx";
        private const int RatHealth = 100_000;
        private const int FightTicks = 6000;
        // Holy bolt's cooldown, the longest wait with an attack looped.
        private const int LongestPause = 15;
        // With the walk to an enemy that has just come.
        private const int LongestWithoutSwing = 20;
        // When the mage and then the warrior are struck dead: Resurrection is ready again by the second.
        private const int MageFalls = 1500;
        private const int WarriorFalls = 4000;
        /// <summary>Of the maximum: under the default heal threshold, and more than the wolves take before the heal lands.</summary>
        private const int WoundedPercent = 40;

        /// <summary>From when on the warrior and the mage are wounded at once, each time as soon as the Cleric could heal both: away from the deaths.</summary>
        private static readonly int[] Wounds = { 700, 2700, 5200 };

        /// <summary>The bar of the plan, in its order.</summary>
        private static readonly string[] FullBar =
        {
            HealerContent.Resurrection, HealerContent.GroupHeal, HealerContent.Renewal, HealerContent.Heal, HealerContent.ManaTransfer,
            HealerContent.WarBlessing, HealerContent.GuardBlessing, HealerContent.HolyBolt,
        };

        /// <summary>Battle cry and both blessings add up on every member, and the cry's end takes only its own part.</summary>
        [Test]
        public void BlessingsAndBattleCry_AddUp_CryEnds()
        {
            using var sim = NewSim(decisions: false);
            var (cleric, warrior, mage) = SendGroup(sim);
            sim.SetKnownLevel(warrior, BattleCry, 1);
            sim.Tick(2);
            var members = new[] { cleric, warrior, mage };
            var before = members.Select(member => StatsOf(sim, member)).ToArray();

            sim.OrderSkill(cleric, HealerContent.WarBlessing, cleric);
            sim.Tick(25);
            sim.OrderSkill(cleric, HealerContent.GuardBlessing, cleric);
            sim.Tick(25);
            sim.OrderSkill(warrior, BattleCry, warrior);
            sim.Tick(10);

            for (int i = 0; i < members.Length; i++)
            {
                Assert.That(EffectsOf(sim, members[i]), Is.EquivalentTo(new[] { Id(HealerContent.WarBlessingEffect), Id(HealerContent.GuardBlessingEffect), Id(BattleCryEffect) }), $"member {i}");
                AssertRaised(before[i], StatsOf(sim, members[i]), attackPercent: 30, $"member {i}");
            }

            sim.Tick(100);

            for (int i = 0; i < members.Length; i++)
            {
                Assert.That(EffectsOf(sim, members[i]), Is.EquivalentTo(new[] { Id(HealerContent.WarBlessingEffect), Id(HealerContent.GuardBlessingEffect) }), $"member {i}, the cry over");
                AssertRaised(before[i], StatsOf(sim, members[i]), attackPercent: 10, $"member {i}, the cry over");
            }
        }

        /// <summary>No mana goes on blessings while no enemy is near; with one near, one cast of each serves the whole group.</summary>
        [Test]
        public void Autobattle_EnemyNear_EachBlessingOnce()
        {
            using var sim = NewSim(decisions: true);
            var (cleric, warrior, mage) = SendGroup(sim);
            Loop(sim, cleric, HealerContent.WarBlessing, HealerContent.GuardBlessing);

            Assert.That(sim.SkillsSwung(cleric, 150), Is.Empty, "nobody to fight");

            sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            Assert.That(sim.SkillsSwung(cleric, 300), Is.EqualTo(new[] { Id(HealerContent.WarBlessing), Id(HealerContent.GuardBlessing) }), "past their cooldowns too");
            foreach (var member in new[] { cleric, warrior, mage })
            {
                Assert.That(EffectsOf(sim, member), Is.SupersetOf(new[] { Id(HealerContent.WarBlessingEffect), Id(HealerContent.GuardBlessingEffect) }));
            }
        }

        /// <summary>Who was raised has lost its blessings, so the group is blessed once more.</summary>
        [Test]
        public void Autobattle_MemberRaised_BlessesAgain()
        {
            using var sim = NewSim(decisions: true);
            var (cleric, _, mage) = SendGroup(sim);
            Loop(sim, cleric, HealerContent.Resurrection, HealerContent.WarBlessing, HealerContent.GuardBlessing);
            sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(200);
            Assert.That(EffectsOf(sim, mage), Has.Member(Id(HealerContent.GuardBlessingEffect)), "precondition: blessed");

            sim.RequestDamage(mage, RatHealth);
            sim.Tick();
            Assert.That(IsFallen(sim, mage), Is.True, "precondition: dead");

            Assert.That(sim.SkillsSwung(cleric, 300), Is.EqualTo(new[] { Id(HealerContent.Resurrection), Id(HealerContent.WarBlessing), Id(HealerContent.GuardBlessing) }));
            Assert.That(EffectsOf(sim, mage), Is.SupersetOf(new[] { Id(HealerContent.WarBlessingEffect), Id(HealerContent.GuardBlessingEffect) }));
        }

        /// <summary>Everything looped and nobody in need: once the group is blessed the Cleric goes on with Holy bolt, and does so without mana too.</summary>
        [Test]
        public void EverythingLooped_NobodyInNeed_HolyBolt([Values] bool hasMana)
        {
            using var sim = NewSim(decisions: true);
            var (cleric, _, mage) = SendGroup(sim);
            Loop(sim, cleric, FullBar);
            // It casts nothing, so it needs no mana.
            Loop(sim, mage);
            if (!hasMana)
            {
                sim.SetMana(cleric, 0);
            }

            sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            var swings = sim.SkillsSwung(cleric, 100);

            var blessings = hasMana ? new[] { Id(HealerContent.WarBlessing), Id(HealerContent.GuardBlessing) } : new ContentId[0];
            Assert.That(swings.Take(blessings.Length), Is.EqualTo(blessings));
            Assert.That(swings.Count, Is.GreaterThan(blessings.Length + 2));
            Assert.That(swings.Skip(blessings.Length).Distinct(), Is.EqualTo(new[] { Id(HealerContent.HolyBolt) }));
        }

        /// <summary>Every skill of the class is learned and raised at its character level for its gold, and not a level earlier.</summary>
        [Test]
        public void EverySkill_LearnedAndRaised_AtItsLevel()
        {
            var steps = new (string Skill, int SkillLevel, int Level, int Gold)[]
            {
                (HealerContent.Heal, 2, 4, 400), (HealerContent.Heal, 3, 7, 1000),
                (HealerContent.Resurrection, 2, 5, 800), (HealerContent.Resurrection, 3, 8, 2000),
                (HealerContent.HolyBolt, 2, 3, 200), (HealerContent.HolyBolt, 3, 6, 600),
                (HealerContent.Renewal, 1, 2, 300), (HealerContent.Renewal, 2, 5, 400), (HealerContent.Renewal, 3, 8, 1000),
                (HealerContent.ManaTransfer, 1, 2, 300), (HealerContent.ManaTransfer, 2, 5, 400), (HealerContent.ManaTransfer, 3, 8, 1000),
                (HealerContent.WarBlessing, 1, 3, 500), (HealerContent.WarBlessing, 2, 6, 400), (HealerContent.WarBlessing, 3, 9, 1000),
                (HealerContent.GuardBlessing, 1, 4, 500), (HealerContent.GuardBlessing, 2, 7, 400), (HealerContent.GuardBlessing, 3, 10, 1000),
                (HealerContent.GroupHeal, 1, 5, 800), (HealerContent.GroupHeal, 2, 8, 400), (HealerContent.GroupHeal, 3, 11, 1000),
                (RenewalContent.Mending, 1, 2, 300), (MageContent.RobeMastery, 1, 3, 500), (HealerContent.InnerPeace, 1, 4, 600),
            };
            using var sim = NewSim(decisions: false);
            var cleric = sim.HireAfterStarter("cleric", HealerContent.Healer);
            foreach (var (skill, skillLevel, level, gold) in steps)
            {
                sim.Gold = gold;
                sim.SetLevel(cleric, level - 1);
                Advance(sim, cleric, skill, skillLevel);
                Assert.That((sim.KnownLevel(cleric, skill), sim.Gold), Is.EqualTo((skillLevel - 1, (long)gold)), $"{skill} {skillLevel}, a level too early");

                sim.SetLevel(cleric, level);
                Advance(sim, cleric, skill, skillLevel);
                Assert.That((sim.KnownLevel(cleric, skill), sim.Gold), Is.EqualTo((skillLevel, 0L)), $"{skill} {skillLevel}");
            }

            AssertNothingLeft(sim, cleric);
        }

        /// <summary>
        /// Ten minutes of a warrior, a mage and a Cleric on autobattle with everything looped, against wolves that come back, the
        /// mage and later the warrior struck dead, and both badly wounded at once three times: every skill of the Cleric is used,
        /// nobody stands for long with an enemy there and something to use on it, the Cleric doesn't walk for long without a swing
        /// either, Group heal comes first after each such wounding, and the same seed gives the same state.
        /// </summary>
        [Test]
        public void LongFight_EverySkillUsed_NobodyIdle_SameSeedSameState()
        {
            ulong first = PlayLongFight(seed: 7);

            Assert.That(PlayLongFight(seed: 7), Is.EqualTo(first));
        }

        private ulong PlayLongFight(uint seed)
        {
            using var subscene = new SimulationSubscene();
            var shipped = new ShippedContent();
            var content = shipped.Create();
            shipped.UseTestMaps(content);
            shipped.MakeEnemiesAggressive(content);
            var zone = new TestContent().Zone("wolf", 150, new int2(8, 8), new int2(8, 2));
            zone.Count = 2;
            content.Locations.Find(location => location.Key == Arena).SpawnZones.Add(zone);
            using var sim = new SimTestWorld(content, seed, subscene.Find<SimConfigAuthoring>(), ticks: 1);
            sim.Gold = 2 * sim.GetSingleton<EconomyRules>().HireCost;
            var (cleric, warrior, mage) = SendGroup(sim, level: 5);
            foreach (string passive in new[] { RenewalContent.Mending, MageContent.RobeMastery, HealerContent.InnerPeace })
            {
                sim.SetKnownLevel(cleric, passive, 1);
            }

            Loop(sim, cleric, FullBar);
            sim.SetKnownLevel(warrior, BattleCry, 1);
            sim.PutOnBar(warrior, 1, BattleCry, isLooped: true);

            var members = new[] { cleric, warrior, mage };
            var swung = new List<ContentId>();
            // How many swings the Cleric had begun when both were wounded.
            var wounded = new List<int>();
            int lowest = 100;
            int withoutSwing = 0;
            int longestWithoutSwing = 0;
            var pause = new int[members.Length];
            var longest = new int[members.Length];
            using var enemies = sim.EntityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<EnemyUnit, LocationId>().WithDisabled<Dead>());
            enemies.SetSharedComponentFilter(new LocationId { Index = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Arena)).Index });
            for (int tick = 0; tick < FightTicks; tick++)
            {
                if (tick == MageFalls || tick == WarriorFalls)
                {
                    sim.RequestDamage(tick == MageFalls ? mage : warrior, RatHealth);
                }

                if (wounded.Count < Wounds.Length && tick >= Wounds[wounded.Count] && CanHealBoth(sim, cleric, warrior, mage))
                {
                    Wound(sim, warrior);
                    Wound(sim, mage);
                    wounded.Add(swung.Count);
                }

                swung.AddRange(sim.SkillsSwung(cleric, 1));
                Assert.That(IsFallen(sim, cleric), Is.False, $"precondition: the Cleric lives, tick {tick}");
                lowest = math.min(lowest, sim.EntityManager.GetComponentData<Health>(cleric).Current * 100 / StatsOf(sim, cleric).MaxHp);
                withoutSwing = enemies.IsEmpty || sim.EntityManager.IsComponentEnabled<Swing>(cleric) ? 0 : withoutSwing + 1;
                longestWithoutSwing = math.max(longestWithoutSwing, withoutSwing);
                for (int i = 0; i < members.Length; i++)
                {
                    bool isIdle = !enemies.IsEmpty && StandsIdle(sim, members[i], members[i] == mage);
                    pause[i] = isIdle ? pause[i] + 1 : 0;
                    longest[i] = math.max(longest[i], pause[i]);
                }
            }

            TestContext.WriteLine($"seed {seed}, uses: {string.Join(", ", FullBar.Select(skill => $"{skill} {swung.Count(use => use == Id(skill))}"))}; longest pauses: {string.Join(", ", longest)}, the Cleric's longest time without a swing {longestWithoutSwing}; its lowest health {lowest}%");
            Assert.That(wounded, Has.Count.EqualTo(Wounds.Length), "precondition: two were wounded at once");
            Assert.That(wounded.Select(swings => swung.Skip(swings).FirstOrDefault()), Is.All.EqualTo(Id(HealerContent.GroupHeal)), "the first swing after both were wounded");
            Assert.That(FullBar.Where(skill => !swung.Contains(Id(skill))), Is.Empty, "never used");
            Assert.That(swung.Except(FullBar.Select(Id)).Select(skill => skill.Value), Is.Empty, "used, but not on the bar");
            Assert.That(longest, Is.All.LessThanOrEqualTo(LongestPause), "the Cleric, the warrior, the mage");
            Assert.That(longestWithoutSwing, Is.LessThanOrEqualTo(LongestWithoutSwing), "the Cleric without a swing, walking too");
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>The Cleric could start Group heal now, and both others live within its reach.</summary>
        private bool CanHealBoth(SimTestWorld sim, Entity cleric, Entity warrior, Entity mage)
        {
            return !sim.EntityManager.IsComponentEnabled<Swing>(cleric)
                && new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(cleric, true)).IsReady(Id(HealerContent.GroupHeal), sim.CurrentTick + 1)
                && sim.EntityManager.GetComponentData<Mana>(cleric).Current >= CostOf(sim, HealerContent.GroupHeal)
                && new[] { warrior, mage }.All(member => !IsFallen(sim, member) && math.distance(sim.LocalPosition(cleric), sim.LocalPosition(member)) <= RangeOf(sim, HealerContent.GroupHeal));
        }

        private void Wound(SimTestWorld sim, Entity member)
        {
            sim.EntityManager.SetComponentData(member, new Health { Current = StatsOf(sim, member).MaxHp / 100 * WoundedPercent });
        }

        /// <summary>It neither swings nor walks, and it is alive. A mage that can't pay its cheapest spell has nothing to do: its auto-attack is off.</summary>
        private bool StandsIdle(SimTestWorld sim, Entity member, bool needsMana)
        {
            return !IsFallen(sim, member)
                && sim.EntityManager.HasComponent<Swing>(member)
                && !sim.EntityManager.IsComponentEnabled<Swing>(member)
                && !sim.EntityManager.IsComponentEnabled<MoveIntent>(member)
                && !(needsMana && sim.EntityManager.GetComponentData<Mana>(member).Current < CostOf(sim, MageContent.Spark));
        }

        private float RangeOf(SimTestWorld sim, string skill)
        {
            var blob = sim.GetSingleton<ContentDatabase>().Blob;
            ref var content = ref blob.Value;
            return content.Skills[content.FindSkill(Id(skill))].AtLevel(1).Range;
        }

        private int CostOf(SimTestWorld sim, string skill)
        {
            var blob = sim.GetSingleton<ContentDatabase>().Blob;
            ref var content = ref blob.Value;
            return content.Skills[content.FindSkill(Id(skill))].AtLevel(1).ManaCost;
        }

        /// <summary>Nothing the class knows or learns, its basic attack aside, has a level above the known one.</summary>
        private void AssertNothingLeft(SimTestWorld sim, Entity cleric)
        {
            var blob = sim.GetSingleton<ContentDatabase>().Blob;
            ref var content = ref blob.Value;
            ref var characterClass = ref content.Classes[content.FindClass(Id(HealerContent.Healer))];
            var known = sim.EntityManager.GetBuffer<KnownSkill>(cleric).AsNativeArray().ToArray().ToDictionary(skill => skill.SkillId, skill => skill.Level);
            var basicAttack = characterClass.BasicAttackSkillId;
            foreach (var skill in characterClass.SkillIds.ToArray().Where(skill => skill != basicAttack).Concat(characterClass.Learnable.ToArray().Select(learnable => learnable.SkillId)))
            {
                Assert.That(known.TryGetValue(skill, out int level) ? level : 0, Is.EqualTo(content.Skills[content.FindSkill(skill)].MaxLevel), $"skill {skill.Value}");
            }
        }

        private void Advance(SimTestWorld sim, Entity cleric, string skill, int toLevel)
        {
            if (toLevel == 1)
            {
                sim.Learn(cleric, skill);
            }
            else
            {
                sim.Raise(cleric, skill);
            }
        }

        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(new ShippedContent().CreateOnTestMaps(RatHealth), decisions: decisions, enemyDecisions: false);
        }

        /// <summary>A Cleric with nothing on its bar, a warrior that leads and a mage, at the arena's entry; the Cleric knows its whole bar.</summary>
        private (Entity Cleric, Entity Warrior, Entity Mage) SendGroup(SimTestWorld sim, int level = 1)
        {
            var cleric = sim.HireAfterStarter("cleric", HealerContent.Healer);
            var warrior = sim.FindCharacter("starter");
            var mage = sim.Hire("mage", MageContent.Mage);
            foreach (var member in new[] { cleric, warrior, mage })
            {
                sim.SetLevel(member, level);
            }

            foreach (string skill in FullBar)
            {
                sim.SetKnownLevel(cleric, skill, 1);
            }

            Loop(sim, cleric);
            sim.SendGroup(sim.CreateGroup(warrior, mage, cleric), Arena);
            return (cleric, warrior, mage);
        }

        /// <summary>The bar holds these skills in this order, looped, and nothing else.</summary>
        private void Loop(SimTestWorld sim, Entity character, params string[] skills)
        {
            for (int slot = 0; slot < FullBar.Length; slot++)
            {
                bool isUsed = slot < skills.Length;
                sim.PutOnBar(character, slot, isUsed ? skills[slot] : null, isLooped: isUsed);
            }
        }

        private void AssertRaised(StatBlock before, StatBlock after, int attackPercent, string who)
        {
            Assert.That((after.Attack, after.MagicAttack), Is.EqualTo((Raised(before.Attack, attackPercent), Raised(before.MagicAttack, 10))), who);
            Assert.That((after.AttackSpeed, after.CastSpeed), Is.EqualTo((Raised(before.AttackSpeed, 10), Raised(before.CastSpeed, 10))), who);
            Assert.That((after.Defense, after.MagicDefense), Is.EqualTo((Raised(before.Defense, 15), Raised(before.MagicDefense, 15))), who);
        }

        /// <summary>Of the final stat: right while no member has a percent of its own, which would add to this one instead.</summary>
        private int Raised(int value, int percent)
        {
            return value * (100 + percent) / 100;
        }

        private StatBlock StatsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value;
        }

        private ContentId[] EffectsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Select(effect => effect.EffectId).ToArray();
        }

        private bool IsFallen(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.IsComponentEnabled<Fallen>(character);
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
