using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The Cleric (its key: healer) from the hire to the field, on the shipped content: Heal (reach 5) every 3
    /// seconds, Resurrection (reach 5) every 60 and Holy bolt (reach 5) every 1.5 between them. The groups arrive at the arena's
    /// entry (1.5, 1.5), bodies are 0.3 in radius, and the rats have 100 000 health and stand still
    /// but in the same-seed run.
    /// </summary>
    public sealed class HealerTests
    {
        private const string Arena = "arena";
        private const int RatHealth = 100_000;
        // The heal of a new healer, in hundredths: 165% of its magic attack, the staff's 16.
        private const int HealedHealth = 2640;
        // From the start of a resurrection's cast through the tick the member stands in, by the skill and the test config.
        private const int UntilStands = 40 + 1 + 10;

        [Test]
        public void Healer_NotAStarter()
        {
            using var sim = NewSim(decisions: false);

            Assert.That(sim.Hire("first", HealerContent.Healer), Is.EqualTo(Entity.Null));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { RosterRefusals.NotStarter }));

            Assert.That(HireHealer(sim), Is.Not.EqualTo(Entity.Null), "after a starter class it can be hired");
        }

        /// <summary>It can use all three at once: it knows them, they are looped on its bar in the class's order, and they need nothing else.</summary>
        [Test]
        public void Hire_Healer_ThreeSkillsLooped_InOrder()
        {
            using var sim = NewSim(decisions: false);
            var healer = HireHealer(sim);
            var layout = default(EquipmentLayout);

            var gear = sim.EntityManager.GetBuffer<EquipmentSlot>(healer);
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.MainHand)].ItemId, Is.EqualTo(Id(HealerContent.WoodenStaff)));
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.Armor)].ItemId, Is.EqualTo(Id(HealerContent.ClothArmor)));
            Assert.That(gear.AsNativeArray().ToArray().Count(slot => !slot.IsEmpty), Is.EqualTo(2), "nothing else");

            var skills = new[] { HealerContent.Heal, HealerContent.Resurrection, HealerContent.HolyBolt };
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(healer).AsNativeArray().ToArray();
            Assert.That(bar.Take(3).Select(slot => (slot.SkillId, slot.IsLooped)), Is.EqualTo(skills.Select(skill => (Id(skill), true))));
            Assert.That(bar.Skip(3).All(slot => slot.SkillId.IsNone && slot.ItemId.IsNone), Is.True);
            foreach (string skill in skills)
            {
                Assert.That((sim.KnownLevel(healer, skill), sim.AreRequirementsMet(healer, skill)), Is.EqualTo((1, true)), skill);
            }

            Assert.That(sim.EntityManager.GetComponentData<AutoAttack>(healer).IsOn, Is.False, "as the mage");
        }

        /// <summary>The casts are long enough for cast speed to matter, the healing spells cheap (Yura), alike on every level.</summary>
        [Test]
        public void EverySkill_CastTicksAndMana([Values(1, 2, 3)] int level)
        {
            using var sim = NewSim(decisions: false);
            var healer = HireHealer(sim);
            var wounded = sim.FindCharacter("starter");
            var dead = sim.Hire("dead", "warrior");
            sim.SendGroup(sim.CreateGroup(healer, dead, wounded), Arena);
            Kill(sim, dead);
            sim.EntityManager.SetHealth(wounded, 10);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            foreach (string skill in new[] { HealerContent.Heal, HealerContent.Resurrection, HealerContent.HolyBolt })
            {
                sim.SetKnownLevel(healer, skill, level);
            }

            Assert.That(CastOf(sim, healer, HealerContent.Heal, wounded), Is.EqualTo((15, 5)));
            Assert.That(CastOf(sim, healer, HealerContent.Resurrection, dead), Is.EqualTo((40, 13)));
            Assert.That(CastOf(sim, healer, HealerContent.HolyBolt, rat), Is.EqualTo((10, 0)));
        }

        /// <summary>A wounded member and a dead one, both in reach: the living first, by the order on its bar.</summary>
        [Test]
        public void Healer_HealsBeforeRaising()
        {
            using var sim = NewSim(decisions: false);
            var healer = HireHealer(sim);
            var wounded = sim.FindCharacter("starter");
            var dead = sim.Hire("dead", "warrior");
            sim.SendGroup(sim.CreateGroup(healer, dead, wounded), Arena);
            Kill(sim, dead);
            sim.EntityManager.SetHealth(wounded, 10);
            sim.EnableSystem<CharacterDecisionSystem>();

            var swings = sim.SkillsSwung(healer, 40);

            Assert.That(swings.Take(2), Is.EqualTo(new[] { Id(HealerContent.Heal), Id(HealerContent.Resurrection) }));
            Assert.That(HealthOf(sim, wounded), Is.GreaterThanOrEqualTo(PointReads.Hundredths(10) + HealedHealth));
        }

        /// <summary>Alone, unhurt, with the rat 6.4 from its edge: it walks no nearer than Holy bolt needs and shoots nothing else.</summary>
        [Test]
        public void Healer_KeepsDistance()
        {
            using var sim = NewSim(decisions: true);
            var healer = SendHealer(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            var swings = sim.SkillsSwung(healer, 100);

            Assert.That(swings.Count, Is.GreaterThan(3));
            Assert.That(swings.Distinct(), Is.EqualTo(new[] { Id(HealerContent.HolyBolt) }), "neither a heal nor the basic attack");
            Assert.That(EdgeDistance(sim, healer, rat), Is.InRange(4.5f, 5f));
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>
        /// Only Heal looped: it keeps to the warrior through its fight, in spread too, heals it, and strikes nobody, not even the rat
        /// beside it.
        /// </summary>
        [Test]
        public void Healer_OnlyHealLooped_FollowsItsLeader_StrikesNobody([Values] GroupTargetMode mode)
        {
            using var sim = NewSim(decisions: true);
            var healer = HireHealer(sim);
            LoopOnlyHeal(sim, healer);
            var warrior = sim.FindCharacter("starter");
            var group = sim.CreateGroup(warrior, healer);
            sim.SetGroupTargetMode(group, mode);
            sim.SendGroup(group, Arena);
            var fought = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            Assert.That(sim.SkillsSwung(healer, 80), Is.Empty);
            var rules = sim.GetSingleton<DecisionRules>();
            Assert.That(EdgeDistance(sim, warrior, fought), Is.LessThanOrEqualTo(0.5f), "precondition: the warrior fights");
            Assert.That(EdgeDistance(sim, healer, warrior), Is.LessThanOrEqualTo(rules.RegroupDistance), "it followed");

            var beside = sim.SpawnEnemy("rat", Arena, sim.LocalPosition(healer) + new float2(0f, 0.9f));
            sim.EntityManager.SetHealth(warrior, 10);
            Assert.That(sim.SkillsSwung(healer, 40).Distinct(), Is.EqualTo(new[] { Id(HealerContent.Heal) }));
            Assert.That(sim.EntityManager.Exists(beside), Is.True, "precondition");
        }

        /// <summary>Alone or leading it stands where it is.</summary>
        [Test]
        public void Healer_OnlyHealLooped_AloneOrLeading_Stands([Values] bool isLeading, [Values] GroupTargetMode mode)
        {
            using var sim = NewSim(decisions: true);
            var healer = HireHealer(sim);
            LoopOnlyHeal(sim, healer);
            var group = isLeading ? sim.CreateGroup(healer, sim.FindCharacter("starter")) : sim.CreateGroup(healer);
            sim.SetGroupTargetMode(group, mode);
            sim.SendGroup(group, Arena);
            sim.Tick();
            var start = sim.LocalPosition(healer);
            sim.SpawnEnemy("rat", Arena, start + new float2(0f, 0.9f));
            // Not beyond the healer, which the warrior would push along on its way there.
            sim.SpawnEnemy("rat", Arena, new float2(1.5f, 8.5f));

            Assert.That(sim.SkillsSwung(healer, 60), Is.Empty);
            // The warrior may brush it.
            Assert.That(math.distance(sim.LocalPosition(healer), start), Is.LessThan(0.3f));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(healer), Is.False);
        }

        /// <summary>It attacks nobody, so it takes no enemy away from the others: the warrior goes for the nearest one, the healer's pick.</summary>
        [Test]
        public void Healer_OnlyHealLooped_LeadsInSpread_ClaimsNobody()
        {
            using var sim = NewSim(decisions: true);
            var healer = HireHealer(sim);
            LoopOnlyHeal(sim, healer);
            var warrior = sim.FindCharacter("starter");
            var group = sim.CreateGroup(healer, warrior);
            sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
            sim.SendGroup(group, Arena);
            sim.Teleport(warrior, new float2(1.5f, 4.5f));
            var near = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 4.5f));
            var far = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 8.5f));

            sim.Tick(80);

            Assert.That(HealthOf(sim, near), Is.LessThan(PointReads.Hundredths(RatHealth)));
            Assert.That(HealthOf(sim, far), Is.EqualTo(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>In spread with nobody to fight the others stand; it goes to its leader all the same.</summary>
        [Test]
        public void Healer_OnlyHealLooped_SpreadWithoutEnemies_FollowsItsLeader()
        {
            using var sim = NewSim(decisions: true);
            var healer = HireHealer(sim);
            LoopOnlyHeal(sim, healer);
            var warrior = sim.FindCharacter("starter");
            var group = sim.CreateGroup(warrior, healer);
            sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
            sim.SendGroup(group, Arena);
            sim.Teleport(warrior, new float2(8.5f, 8.5f));

            sim.Tick(100);

            Assert.That(EdgeDistance(sim, healer, warrior), Is.LessThanOrEqualTo(sim.GetSingleton<DecisionRules>().RegroupDistance));
        }

        /// <summary>With its auto-attack on the healer that has nothing else to attack with walks up and strikes.</summary>
        [Test]
        public void Healer_OnlyHealLooped_AutoAttackOn_Strikes()
        {
            using var sim = NewSim(decisions: true);
            var healer = SendHealer(sim);
            LoopOnlyHeal(sim, healer);
            sim.SetAutoAttack(healer, true);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));

            Assert.That(sim.SkillsSwung(healer, 100).Distinct(), Is.EqualTo(new[] { Id("slash") }));
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
        }

        /// <summary>No skill of a healer asks for a weapon (Yura, 2026-12-28): on autobattle it uses all three with anything in its hands, or nothing.</summary>
        [Test]
        public void EverySkill_Autobattle_UsedWithAnyWeapon([Values("", "rusty_sword", "short_bow")] string held)
        {
            using var sim = NewSim(decisions: false);
            var healer = HireHealer(sim);
            int mainHand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            sim.MoveItem(sim.EquipmentOf(healer), mainHand, sim.InventoryOf(healer), 0);
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(healer)[mainHand].IsEmpty, Is.True, "precondition: no staff");
            if (held.Length > 0)
            {
                sim.Equip(healer, held, mainHand);
            }

            var wounded = sim.FindCharacter("starter");
            var dead = sim.Hire("dead", "warrior");
            sim.SendGroup(sim.CreateGroup(healer, dead, wounded), Arena);
            Kill(sim, dead);
            sim.EntityManager.SetHealth(wounded, 10);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = healer });
            sim.EnableSystem<CharacterDecisionSystem>();

            var swings = sim.SkillsSwung(healer, 100);

            Assert.That(swings.Distinct(), Is.EquivalentTo(new[] { Id(HealerContent.Heal), Id(HealerContent.Resurrection), Id(HealerContent.HolyBolt) }));
            Assert.That(IsFallen(sim, dead), Is.False, "raised");
            Assert.That(HealthOf(sim, wounded), Is.GreaterThan(PointReads.Hundredths(10)), "healed");
        }

        /// <summary>With only a skill whose weapon it lacks it strikes nobody, not even the rat beside it.</summary>
        [Test]
        public void Healer_OnlyUnmetSkill_StrikesNobody()
        {
            using var sim = NewSim(decisions: true);
            var healer = SendHealer(sim);
            LoopOnlyABowSkill(sim, healer);
            sim.SpawnEnemy("rat", Arena, new float2(2.4f, 1.5f));

            Assert.That(sim.SkillsSwung(healer, 100), Is.Empty);
        }

        /// <summary>
        /// A skill for enemies whose weapon it lacks is none to stand off for, since waiting wouldn't cure it: with its auto-attack
        /// off it follows its leader, on it walks up and strikes.
        /// </summary>
        [Test]
        public void Healer_OnlyUnmetSkill_LeavesItsPlace([Values] bool autoAttacks)
        {
            using var sim = NewSim(decisions: true);
            var healer = HireHealer(sim);
            sim.SendGroup(sim.CreateGroup(sim.FindCharacter("starter"), healer), Arena);
            sim.SetAutoAttack(healer, autoAttacks);
            LoopOnlyABowSkill(sim, healer);
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));
            // Not in line with the leader, which would stand between it and the rat.
            sim.Teleport(healer, new float2(1.5f, 4.5f));
            var start = sim.LocalPosition(healer);

            var swings = sim.SkillsSwung(healer, 200);

            Assert.That(swings.Distinct(), Is.EqualTo(autoAttacks ? new[] { Id("slash") } : new ContentId[0]));
            Assert.That(math.distance(sim.LocalPosition(healer), start), Is.GreaterThan(2f), "it went along");
        }

        /// <summary>
        /// A warrior and a healer fight on autobattle and the warrior falls: the healer raises it where it lies, heals it, since it
        /// got up below its heal threshold, and the warrior fights on.
        /// </summary>
        [Test]
        public void Group_WithHealer_RaisesItsWarrior()
        {
            using var sim = NewSim(decisions: true);
            var healer = HireHealer(sim);
            var warrior = sim.FindCharacter("starter");
            sim.SendGroup(sim.CreateGroup(warrior, healer), Arena);
            sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.Tick(30);
            int mana = sim.EntityManager.GetComponentData<Mana>(healer).Current;
            Kill(sim, warrior);

            for (int tick = 0; tick < 2 * UntilStands && IsFallen(sim, warrior); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsFallen(sim, warrior), Is.False, "it stands");
            int maxHealth = sim.EntityManager.GetComponentData<FinalStats>(warrior).Value.MaxHp;
            Assert.That(HealthOf(sim, warrior), Is.EqualTo(maxHealth * 30 / 100));
            Assert.That(sim.EntityManager.GetComponentData<Mana>(healer).Current, Is.LessThan(mana), "the cast was paid");
            // A Holy bolt begun while the warrior was getting up lands first; the heal is next.
            int boltTicks = CastTicksOf(sim, HealerContent.HolyBolt);
            for (int tick = 0; tick < boltTicks && !IsSwinging(sim, healer, HealerContent.Heal); tick++)
            {
                sim.Tick();
            }

            AssertSwings(sim, healer, HealerContent.Heal, warrior);
            sim.Tick(20);
            Assert.That(HealthOf(sim, warrior), Is.GreaterThanOrEqualTo(maxHealth * 30 / 100 + HealedHealth));
            Assert.That(sim.SkillsSwung(warrior, 50), Is.Not.Empty, "it fights on");
        }

        /// <summary>
        /// A calm rat beside it doesn't keep it from a dead member out of its reach (Yura, 2026-12-28), and Holy bolt spares that rat until
        /// the resurrection has landed; an angry one it fights.
        /// </summary>
        [Test]
        public void Healer_FarBody_WalksPastACalmRat([Values] bool isAngry)
        {
            using var sim = NewSim(decisions: true);
            var (healer, warrior, rat) = HealerFarBodyAndRat(sim);
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = isAngry ? healer : Entity.Null });
            int health = HealthOf(sim, rat);

            for (int tick = 0; tick < 100 && !IsRaising(sim, healer); tick++)
            {
                sim.Tick();
            }

            Assert.That((IsRaising(sim, healer), HealthOf(sim, rat) < health), Is.EqualTo((!isAngry, isAngry)));
            sim.Tick(UntilStands);
            Assert.That(IsFallen(sim, warrior), Is.EqualTo(isAngry));
        }

        /// <summary>A resurrection it can't use now is no reason to spare the rat.</summary>
        [Test]
        public void Healer_FarBody_NoManaToRaise_StrikesTheCalmRat()
        {
            using var sim = NewSim(decisions: true);
            var (healer, _, rat) = HealerFarBodyAndRat(sim);
            sim.EntityManager.SetComponentData(healer, new Mana { Current = 0 });

            sim.Tick();

            AssertSwings(sim, healer, HealerContent.HolyBolt, rat);
        }

        [Test]
        public void Healer_FarBody_WoundedMember_HealedFirst()
        {
            using var sim = NewSim(decisions: true);
            var (healer, _, _) = HealerFarBodyAndRat(sim, out var other);
            sim.EntityManager.SetHealth(other, 1);

            sim.Tick();

            AssertSwings(sim, healer, HealerContent.Heal, other);
        }

        /// <summary>Only who goes to raise spares the calm rat.</summary>
        [Test]
        public void Healer_FarBody_TheOtherMemberAttacksTheCalmRat()
        {
            using var sim = NewSim(decisions: true);
            var (healer, warrior, rat) = HealerFarBodyAndRat(sim, out var other);

            sim.Tick();

            var body = sim.EntityManager.GetComponentData<Fallen>(warrior).Body;
            Assert.That(MoveTarget(sim, healer), Is.EqualTo(sim.EntityManager.GetComponentData<LocalTransform>(body).Position.xy));
            for (int tick = 0; tick < 100 && LastAttackerOf(sim, rat) == Entity.Null; tick++)
            {
                sim.Tick();
            }

            Assert.That(LastAttackerOf(sim, rat), Is.EqualTo(other));
        }

        /// <summary>What autobattle does with a healer and a scroll carrier, twice from one seed.</summary>
        [Test]
        public void SameSeed_SameResult()
        {
            ulong first = RaisingFight(seed: 7);

            Assert.That(RaisingFight(seed: 7), Is.EqualTo(first));
            Assert.That(RaisingFight(seed: 8), Is.Not.EqualTo(first), "the seed matters: a crit");
        }

        /// <summary>
        /// A healer, a warrior and a warrior with one looped scroll against a rat, all on autobattle: both warriors
        /// come in wounded, and the first dies twice, the second time while the healer's resurrection cools down. The state
        /// hash after 30 seconds; also checks that the most wounded was healed first and that both ways to raise were used.
        /// </summary>
        private ulong RaisingFight(uint seed)
        {
            const string Scroll = "resurrection_scroll";
            const int LastSlot = 9;
            var content = new ShippedContent().CreateOnTestMaps(RatHealth);
            using var sim = new SimTestWorld(content, seed);
            var healer = HireHealer(sim);
            var warrior = sim.FindCharacter("starter");
            var reader = sim.Hire("reader", "warrior");
            sim.Give(reader, Scroll, 1);
            sim.PutOnBar(reader, LastSlot, itemKey: Scroll, isLooped: true);
            sim.SendGroup(sim.CreateGroup(healer, warrior, reader), Arena);
            sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            sim.EntityManager.SetHealth(warrior, 30);
            sim.EntityManager.SetHealth(reader, 10);

            var uses = new List<(Entity User, ContentId Skill, Entity Target)>();
            for (int tick = 0; tick < 300; tick++)
            {
                if (tick == 40 || tick == 200)
                {
                    Assert.That(IsFallen(sim, warrior), Is.False, $"precondition: alive before tick {tick}");
                    sim.RequestDamage(warrior, 100_000);
                }

                sim.Tick();
                foreach (var user in new[] { healer, reader })
                {
                    var swing = sim.EntityManager.GetComponentData<Swing>(user);
                    if (swing.StartTick == sim.CurrentTick)
                    {
                        uses.Add((user, swing.SkillId, swing.Target));
                    }
                }
            }

            Assert.That(uses.First(use => use.Skill == Id(HealerContent.Heal)), Is.EqualTo((healer, Id(HealerContent.Heal), reader)), "precondition: the most wounded first, not the group's order");
            Assert.That(uses, Has.Member((healer, Id(HealerContent.Resurrection), warrior)), "precondition: raised by the healer");
            Assert.That(uses, Has.Member((reader, Id("read_resurrection"), warrior)), "precondition: raised by the scroll");
            Assert.That(IsFallen(sim, warrior), Is.False, "precondition: it stands again");
            return new SimStateHasher().Hash(sim);
        }

        private SimTestWorld NewSim(bool decisions)
        {
            return new SimTestWorld(new ShippedContent().CreateOnTestMaps(RatHealth), decisions: decisions, enemyDecisions: false);
        }

        /// <summary>A healer, after the starter class a new game asks for first.</summary>
        private Entity HireHealer(SimTestWorld sim)
        {
            return sim.HireAfterStarter("healer", HealerContent.Healer);
        }

        private Entity SendHealer(SimTestWorld sim)
        {
            var healer = HireHealer(sim);
            sim.SendGroup(sim.CreateGroup(healer), Arena);
            return healer;
        }

        /// <summary>
        /// A healer with the bar it comes with at the entry, a dead warrior 9.6 from its edge, and a calm rat 2.4 from it, within
        /// Holy bolt's reach. The characters have decided nothing yet.
        /// </summary>
        private (Entity Healer, Entity Dead, Entity Rat) HealerFarBodyAndRat(SimTestWorld sim)
        {
            var healer = HireHealer(sim);
            return FarBodyAndRat(sim, healer, sim.CreateGroup(healer, sim.FindCharacter("starter")));
        }

        /// <summary>The same with a second warrior beside the healer.</summary>
        private (Entity Healer, Entity Dead, Entity Rat) HealerFarBodyAndRat(SimTestWorld sim, out Entity other)
        {
            var healer = HireHealer(sim);
            other = sim.Hire("other", "warrior");
            return FarBodyAndRat(sim, healer, sim.CreateGroup(healer, sim.FindCharacter("starter"), other));
        }

        private (Entity Healer, Entity Dead, Entity Rat) FarBodyAndRat(SimTestWorld sim, Entity healer, Entity group)
        {
            var warrior = sim.FindCharacter("starter");
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.SendGroup(group, Arena);
            sim.Teleport(warrior, new float2(8.5f, 8.5f));
            Kill(sim, warrior);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 4.5f));
            sim.EnableSystem<CharacterDecisionSystem>();
            return (healer, warrior, rat);
        }

        /// <summary>Uses the skill and waits its swing out: the ticks from its start to its impact and the mana it took.</summary>
        private (int Ticks, int Mana) CastOf(SimTestWorld sim, Entity healer, string skill, Entity target)
        {
            int before = sim.EntityManager.GetComponentData<Mana>(healer).Current;
            sim.OrderSkill(healer, skill, target);
            sim.Tick();
            AssertSwings(sim, healer, skill, target);
            int spent = before - sim.EntityManager.GetComponentData<Mana>(healer).Current;
            var swing = sim.EntityManager.GetComponentData<Swing>(healer);
            int ticks = (int)(swing.ImpactTick - swing.StartTick);
            sim.Tick(ticks - 1);
            Assert.That(IsSwinging(sim, healer, skill), Is.True, "it still casts");
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(healer), Is.False, "it has landed");
            return (ticks, spent);
        }

        private void AssertSwings(SimTestWorld sim, Entity unit, string skill, Entity target)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(unit), Is.True, "it swings");
            var swing = sim.EntityManager.GetComponentData<Swing>(unit);
            Assert.That((swing.SkillId, swing.Target), Is.EqualTo((Id(skill), target)));
        }

        private bool IsRaising(SimTestWorld sim, Entity healer)
        {
            return IsSwinging(sim, healer, HealerContent.Resurrection);
        }

        private bool IsSwinging(SimTestWorld sim, Entity unit, string skill)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit) && sim.EntityManager.GetComponentData<Swing>(unit).SkillId == Id(skill);
        }

        private int CastTicksOf(SimTestWorld sim, string skill)
        {
            var blob = sim.GetSingleton<ContentDatabase>().Blob;
            ref var content = ref blob.Value;
            return content.Skills[content.FindSkill(Id(skill))].ImpactTicks;
        }

        private Entity LastAttackerOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<LastAttacker>(enemy).Unit;
        }

        private float2 MoveTarget(SimTestWorld sim, Entity unit)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(unit), Is.True, "it walks");
            return sim.EntityManager.GetComponentData<MoveIntent>(unit).TargetPosition;
        }

        /// <summary>Its bar holds nothing but Heal.</summary>
        private void LoopOnlyHeal(SimTestWorld sim, Entity healer)
        {
            sim.PutOnBar(healer, 1);
            sim.PutOnBar(healer, 2);
        }

        /// <summary>The healer, a staff in its hand, has nothing on its bar but a looped shot for enemies that needs a bow.</summary>
        private void LoopOnlyABowSkill(SimTestWorld sim, Entity healer)
        {
            LoopOnlyHeal(sim, healer);
            sim.SetKnownLevel(healer, "frost_arrow", 1);
            sim.PutOnBar(healer, 0, "frost_arrow", isLooped: true);
            Assert.That(sim.AreRequirementsMet(healer, "frost_arrow"), Is.False, "precondition: no bow");
        }

        private void Kill(SimTestWorld sim, Entity character)
        {
            sim.RequestDamage(character, 100_000);
            sim.Tick();
            Assert.That(IsFallen(sim, character), Is.True, "precondition: dead");
        }

        private bool IsFallen(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.IsComponentEnabled<Fallen>(character);
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthInHundredths(unit);
        }

        private float EdgeDistance(SimTestWorld sim, Entity unit, Entity other)
        {
            float radii = sim.EntityManager.GetComponentData<BodyRadius>(unit).Value + sim.EntityManager.GetComponentData<BodyRadius>(other).Value;
            return math.distance(sim.LocalPosition(unit), sim.LocalPosition(other)) - radii;
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
