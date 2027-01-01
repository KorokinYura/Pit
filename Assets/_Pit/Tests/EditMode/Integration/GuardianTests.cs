using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Save;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The Guardian (Plan 07 M4 Task 4) from the hire to the field, on the shipped content and config: its chances to block, its
    /// stun, what it does without its shield, and its walk in Bulwark at a fifth of the speed, alone and before a group.
    /// </summary>
    public sealed class GuardianTests
    {
        private const string Arena = "arena";
        private const int SturdyHealth = 100_000;
        private const int FightTicks = 1200;
        private const int MainHand = 0;
        private const int OffHand = 1;
        /// <summary>Tiles the leader goes before its group.</summary>
        private const float LedWay = 10f;
        /// <summary>World units a second: slower than this a unit doesn't walk, a neighbour's body pushes it a little as it stands.</summary>
        private const float Nudge = 0.1f;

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

        [Test]
        public void NewHire_ItsGearAndBar()
        {
            using var sim = NewSim(ShippedOnTestMaps(), decisions: false);
            var guardian = Hire(sim);
            var layout = default(EquipmentLayout);
            var gear = sim.EntityManager.GetBuffer<EquipmentSlot>(guardian);

            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.MainHand)].ItemId, Is.EqualTo(Id(GuardianContent.OldSpear)));
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.OffHand)].ItemId, Is.EqualTo(Id(GuardianContent.WoodenShield)));
            Assert.That(gear[layout.SlotOf(EquipmentSlotKind.Armor)].ItemId, Is.EqualTo(Id(GuardianContent.BatteredCuirass)));
            Assert.That(gear.AsNativeArray().ToArray().Count(slot => !slot.IsEmpty), Is.EqualTo(3), "nothing else");
            var bar = sim.BarOf(guardian);
            Assert.That(bar.Take(2), Is.EqualTo(new[] { (Id(GuardianContent.Taunt), true), (Id(GuardianContent.SpearThrust), true) }));
            Assert.That(bar.Skip(2).All(slot => slot.Skill.IsNone), Is.True, "no passive on the bar");
        }

        /// <summary>Two minutes on autobattle against rats that come back, as it was hired: it lives, jabs, taunts and thrusts; the same seed gives the same state.</summary>
        [Test]
        public void NewHire_Autobattle_FightsTauntsAndThrusts_SameSeedSameState()
        {
            ulong first = Fight(seed: 7);

            Assert.That(Fight(seed: 7), Is.EqualTo(first));
        }

        /// <summary>The shield alone, Shield mastery, Bulwark, and Shield wall over the cap.</summary>
        [Test]
        public void BlockChances_AddUp_ToTheCap()
        {
            using var sim = NewSim(ShippedOnTestMaps(), decisions: false);
            var guardian = Send(sim);
            sim.Tick();
            Assert.That(ChanceOf(sim, guardian), Is.EqualTo(200), "the shield");

            sim.SetKnownLevel(guardian, GuardianContent.ShieldMastery, 1);
            sim.Tick();
            Assert.That(ChanceOf(sim, guardian), Is.EqualTo(350), "and Shield mastery");

            EnterBulwark(sim, guardian);
            sim.Tick();
            Assert.That(ChanceOf(sim, guardian), Is.EqualTo(550), "and Bulwark");

            sim.SetKnownLevel(guardian, GuardianContent.ShieldWall, 1);
            sim.OrderSkill(guardian, GuardianContent.ShieldWall, guardian);
            sim.Tick(10);
            Assert.That(ChanceOf(sim, guardian), Is.EqualTo(900), "and Shield wall: the cap");

            sim.Tick(60);
            Assert.That(ChanceOf(sim, guardian), Is.EqualTo(550), "6 seconds later");
        }

        /// <summary>A bandit it stuns; the rat king, whom no stun holds, it only hurts.</summary>
        [TestCase("bandit", true)]
        [TestCase("rat_king", false)]
        public void ShieldBash_StunsABandit_NotTheRatKing(string enemyKey, bool isStunned)
        {
            var content = ShippedOnTestMaps();
            content.Enemies.Find(enemy => enemy.Key == enemyKey).Stats.MaxHp = SturdyHealth;
            using var sim = NewSim(content, decisions: false);
            var guardian = Send(sim);
            sim.SetKnownLevel(guardian, GuardianContent.ShieldBash, 1);
            var enemy = sim.SpawnEnemy(enemyKey, Arena, new float2(2.5f, 1.5f));
            sim.Tick();
            int health = HealthOf(sim, enemy);

            sim.OrderSkill(guardian, GuardianContent.ShieldBash, enemy);
            sim.Tick(8);

            Assert.That(HealthOf(sim, enemy), Is.LessThan(health), "it hits");
            Assert.That(EffectsOf(sim, enemy), Is.EqualTo(isStunned ? new[] { Id("stunned") } : new ContentId[0]));
        }

        /// <summary>
        /// Without its shield Shield mastery gives nothing and the two skills of the shield can't be used, while Bulwark, which
        /// needs nothing, stays on with a chance that has nothing to block with.
        /// </summary>
        [Test]
        public void ShieldTakenOff_PassiveAndItsSkillsEnd_BulwarkStays()
        {
            using var sim = NewSim(ShippedOnTestMaps(), decisions: false);
            var guardian = Send(sim);
            foreach (string skill in new[] { GuardianContent.ShieldMastery, GuardianContent.ShieldBash, GuardianContent.ShieldWall })
            {
                sim.SetKnownLevel(guardian, skill, 1);
            }

            EnterBulwark(sim, guardian);
            sim.Tick();
            Assert.That(ChanceOf(sim, guardian), Is.EqualTo(550), "precondition: with the shield");
            Assert.That(ShieldSkills(sim, guardian), Is.EqualTo((true, true)), "precondition: with the shield");

            sim.MoveItem(sim.EquipmentOf(guardian), OffHand, sim.InventoryOf(guardian), 0);
            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(guardian)[OffHand].IsEmpty, Is.True, "precondition: taken off");
            Assert.That((ChanceOf(sim, guardian), StatsOf(sim, guardian).BlockDefense), Is.EqualTo((200, 0)), "Bulwark's chance alone, and nothing to block with");
            Assert.That(ShieldSkills(sim, guardian), Is.EqualTo((false, false)), "dim");
            Assert.That(sim.AreRequirementsMet(guardian, GuardianContent.SpearThrust), Is.True, "the spear's");
            AssertInBulwark(sim, guardian);
        }

        /// <summary>A Guardian with all it learns, a raised skill, its own bar and Bulwark on.</summary>
        [Test]
        public void SavedAndLoaded_Alike()
        {
            var (writer, serializer) = (new SaveWriter(), new SaveSerializer());
            string json;
            StatBlock stats;
            using (var original = NewSim(ShippedOnTestMaps(), decisions: false))
            {
                var guardian = Hire(original);
                original.SetLevel(guardian, 6);
                foreach (string skill in Learned())
                {
                    original.Learn(guardian, skill);
                    Assert.That(original.KnownLevel(guardian, skill), Is.EqualTo(1), $"precondition: learned {skill}");
                }

                original.Raise(guardian, GuardianContent.WideSweep);
                original.PutOnBar(guardian, 2, GuardianContent.WideSweep, isLooped: true);
                original.PutOnBar(guardian, 3, GuardianContent.ShieldWall, isLooped: true);
                EnterBulwark(original, guardian);
                original.Tick(2);
                stats = StatsOf(original, guardian);
                json = serializer.Serialize(writer.Write(original.World));
            }

            using var sim = NewSim(ShippedOnTestMaps(), decisions: false);
            var report = new SaveLoader().Load(sim.World, serializer.Deserialize(json));

            Assert.That(report.Warnings, Is.Empty);
            var again = writer.Write(sim.World);
            again.NextPersistentId = serializer.Deserialize(json).NextPersistentId;
            Assert.That(serializer.Serialize(again), Is.EqualTo(json));
            sim.Tick();
            var loaded = sim.FindCharacter("guardian");
            Assert.That(sim.KnownLevel(loaded, GuardianContent.WideSweep), Is.EqualTo(2));
            AssertInBulwark(sim, loaded);
            Assert.That(StatsOf(sim, loaded), Is.EqualTo(stats));
        }

        /// <summary>
        /// Twenty tiles of open ground in Bulwark to an enemy that stands still: the whole way it walks to that enemy, isn't taken
        /// for a stuck one and drops nobody, and it arrives in the time its speed needs, and hits.
        /// </summary>
        [Test]
        public void Bulwark_AutobattleOverTwentyTiles_ArrivesAndHits()
        {
            const float way = 20f;
            using var sim = NewSim(Field(), decisions: true);
            var guardian = Send(sim);
            sim.Teleport(guardian, new float2(2.5f, 6.5f));
            SlowInBulwark(sim, guardian);
            sim.SetSearchRadius(guardian, 20f);
            var place = new float2(2.5f + way, 6.5f);
            var rat = sim.SpawnEnemy("rat", Arena, place);
            sim.SetControlMode(guardian, ControlMode.Auto);
            sim.Tick();
            float step = SpeedOf(sim, guardian);
            int most = (int)(way / step);
            int ticks = 0;

            for (; ticks < most && HealthOf(sim, rat) == PointReads.Hundredths(SturdyHealth); ticks++)
            {
                if (sim.EntityManager.IsComponentEnabled<Swing>(guardian))
                {
                    // The taunt on its way in reaches farther than the spear, then the blow itself.
                    sim.Tick();
                    continue;
                }

                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(guardian), Is.True, $"walks, tick {ticks}");
                Assert.That(math.distance(sim.EntityManager.GetComponentData<MoveIntent>(guardian).TargetPosition, sim.ToWorld(Arena, place)), Is.LessThan(0.5f), $"to the same enemy, tick {ticks}");
                var path = sim.EntityManager.GetComponentData<PathState>(guardian);
                Assert.That((path.IsStuck, path.PathFailed), Is.EqualTo((false, false)), $"gets on, tick {ticks}");
                Assert.That(sim.EntityManager.GetComponentData<DroppedTarget>(guardian).Entries.Length, Is.Zero, $"drops nobody, tick {ticks}");
                sim.Tick();
            }

            TestContext.WriteLine($"{way} tiles in Bulwark at {step:F3} tiles a tick: hits after {ticks} ticks, no later than {most}");
            Assert.That(HealthOf(sim, rat), Is.LessThan(PointReads.Hundredths(SturdyHealth)), "arrived and hits");
            AssertInBulwark(sim, guardian);
        }

        /// <summary>
        /// Led by hand over ten tiles, its group on autobattle follows it: nobody falls farther behind than where a member sets out
        /// after its leader and a tile more, in Bulwark nobody farther than at full speed and a tile more, and nobody runs to
        /// and fro.
        /// </summary>
        [Test]
        public void Bulwark_LeadingAGroupOverTenTiles_NobodyLeftBehindOrJittering()
        {
            var fast = Lead(isInBulwark: false);
            var slow = Lead(isInBulwark: true);

            float most = _config.RegroupDistance + 1f;
            TestContext.WriteLine($"walked at full speed: {Numbers(fast.Walked)}; in Bulwark: {Numbers(slow.Walked)}");
            TestContext.WriteLine($"farthest from the leader at full speed: {Numbers(fast.Farthest)}; in Bulwark: {Numbers(slow.Farthest)}; least ticks between two turns in Bulwark: {string.Join(", ", slow.LeastBetweenTurns)}");
            for (int i = 0; i < slow.Farthest.Length; i++)
            {
                Assert.That(math.max(fast.Farthest[i], slow.Farthest[i]), Is.LessThanOrEqualTo(most), $"member {i} keeps up");
                Assert.That(slow.Farthest[i], Is.LessThanOrEqualTo(fast.Farthest[i] + 1f), $"member {i}");
                Assert.That(math.min(fast.Walked[i], slow.Walked[i]), Is.GreaterThan(LedWay / 2f), $"member {i} follows most of the way");
                Assert.That(slow.LeastBetweenTurns[i], Is.GreaterThanOrEqualTo(20), $"member {i}: it turned back twice within 20 ticks");
            }
        }

        private ulong Fight(uint seed)
        {
            var content = ShippedOnTestMaps();
            new ShippedContent().MakeEnemiesAggressive(content);
            var zone = new TestContent().Zone("rat", 50, new int2(7, 7), new int2(7, 2), new int2(2, 7));
            zone.Count = 3;
            content.Locations.Find(location => location.Key == Arena).SpawnZones.Add(zone);
            using var sim = NewSim(content, decisions: true, seed: seed, enemyDecisions: true);
            var guardian = Send(sim);
            sim.SetControlMode(guardian, ControlMode.Auto);

            var swings = sim.SkillsSwung(guardian, FightTicks);

            var counts = swings.GroupBy(skill => skill).ToDictionary(uses => uses.Key, uses => uses.Count());
            int health = HealthOf(sim, guardian);
            TestContext.WriteLine($"seed {seed}: {string.Join(", ", new[] { GuardianContent.SpearJab, GuardianContent.Taunt, GuardianContent.SpearThrust }.Select(skill => $"{skill} {counts.GetValueOrDefault(Id(skill))}"))}; health {health} of {StatsOf(sim, guardian).MaxHp}");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(guardian), Is.False, "it lives");
            Assert.That(counts.Keys, Is.EquivalentTo(new[] { Id(GuardianContent.SpearJab), Id(GuardianContent.Taunt), Id(GuardianContent.SpearThrust) }));
            Assert.That(counts.Values, Is.All.GreaterThan(2));
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>How far each member got from the leader, edge to edge, how far it came, and the fewest ticks between two of its turns back.</summary>
        private (float[] Farthest, float[] Walked, int[] LeastBetweenTurns) Lead(bool isInBulwark)
        {
            using var sim = NewSim(Field(), decisions: true);
            var guardian = Hire(sim);
            var members = new[] { sim.FindCharacter("starter"), sim.Hire("archer", ArcherContent.Archer), sim.Hire("cleric", HealerContent.Healer) };
            sim.ActiveCharacterLimit = 4;
            var group = sim.CreateGroup(guardian, members[0], members[1], members[2]);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            if (isInBulwark)
            {
                SlowInBulwark(sim, guardian);
            }

            for (int i = 0; i < members.Length; i++)
            {
                sim.Teleport(members[i], new float2(1.5f, 4.5f + (2f * i)));
                sim.SetControlMode(members[i], ControlMode.Auto);
            }

            var start = new float2(3.5f, 6.5f);
            sim.Teleport(guardian, start);
            sim.SetControlMode(guardian, ControlMode.Manual);
            var goal = start + new float2(LedWay, 0f);
            var starts = members.Select(member => sim.LocalPosition(member)).ToArray();
            var farthest = new float[members.Length];
            var between = Enumerable.Repeat(int.MaxValue, members.Length).ToArray();
            var lastTurn = new int?[members.Length];
            var ways = new float2[members.Length];
            sim.OrderManualMove(guardian, goal);
            int standing = 0;
            // On for a while after the leader stopped, until its group has come to rest.
            for (int tick = 0; tick < 1000 && standing < 50; tick++)
            {
                sim.Tick();
                standing = sim.EntityManager.IsComponentEnabled<MoveIntent>(guardian) ? 0 : standing + 1;
                for (int i = 0; i < members.Length; i++)
                {
                    farthest[i] = math.max(farthest[i], BodyOf(sim, members[i]).EdgeDistanceTo(BodyOf(sim, guardian)));
                    var velocity = sim.EntityManager.GetComponentData<PhysicsVelocity>(members[i]).Linear.xy;
                    if (math.length(velocity) < Nudge)
                    {
                        continue;
                    }

                    if (math.dot(velocity, ways[i]) < 0f)
                    {
                        between[i] = math.min(between[i], tick - (lastTurn[i] ?? int.MinValue / 2));
                        lastTurn[i] = tick;
                    }

                    ways[i] = velocity;
                }
            }

            Assert.That(math.distance(sim.LocalPosition(guardian), goal), Is.LessThan(0.3f), "precondition: the leader arrived");
            return (farthest, members.Select((member, i) => math.distance(sim.LocalPosition(member), starts[i])).ToArray(), between);
        }

        /// <summary>Everything the class learns, in the order of its levels.</summary>
        private string[] Learned()
        {
            return new[]
            {
                GuardianContent.ShieldBash, GuardianContent.ShieldMastery, GuardianContent.WideSweep, GuardianContent.Toughness, GuardianContent.Bulwark,
                GuardianContent.HeavyArmorMastery, GuardianContent.ShieldWall, GuardianContent.Steadfast,
            };
        }

        /// <summary>It knows Bulwark, has it on its bar and switches it on.</summary>
        private void EnterBulwark(SimTestWorld sim, Entity guardian)
        {
            sim.SetKnownLevel(guardian, GuardianContent.Bulwark, 1);
            sim.PutOnBar(guardian, 5, GuardianContent.Bulwark);
            sim.SwitchToggle(guardian, GuardianContent.Bulwark, true);
            AssertInBulwark(sim, guardian);
        }

        /// <summary>Enters Bulwark, which leaves it a fifth of its speed.</summary>
        private void SlowInBulwark(SimTestWorld sim, Entity guardian)
        {
            sim.Tick();
            float before = SpeedOf(sim, guardian);
            EnterBulwark(sim, guardian);
            sim.Tick();
            Assert.That(SpeedOf(sim, guardian) / before, Is.EqualTo(0.2f).Within(0.01f), "Bulwark leaves a fifth of the speed");
        }

        private void AssertInBulwark(SimTestWorld sim, Entity guardian)
        {
            var toggles = sim.EntityManager.GetBuffer<ActiveToggle>(guardian, true).AsNativeArray().ToArray();
            Assert.That(toggles.Select(toggle => (toggle.SkillId, toggle.IsAsleep)), Is.EqualTo(new[] { (Id(GuardianContent.Bulwark), false) }));
        }

        private (bool Bash, bool Wall) ShieldSkills(SimTestWorld sim, Entity guardian)
        {
            return (sim.AreRequirementsMet(guardian, GuardianContent.ShieldBash), sim.AreRequirementsMet(guardian, GuardianContent.ShieldWall));
        }

        private Entity Hire(SimTestWorld sim)
        {
            sim.Gold = 100_000;
            return sim.HireAfterStarter("guardian", GuardianContent.Guardian);
        }

        /// <summary>A new Guardian alone in the arena, under manual control.</summary>
        private Entity Send(SimTestWorld sim)
        {
            var guardian = Hire(sim);
            sim.SendGroup(sim.CreateGroup(guardian), Arena);
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(guardian)[MainHand].ItemId, Is.EqualTo(Id(GuardianContent.OldSpear)), "precondition: armed");
            return guardian;
        }

        private SimTestWorld NewSim(ContentDefinitions content, bool decisions, uint seed = 1, bool enemyDecisions = false)
        {
            return new SimTestWorld(content, seed, _config, decisions: decisions, enemyDecisions: enemyDecisions, ticks: 1);
        }

        private ContentDefinitions ShippedOnTestMaps()
        {
            var shipped = new ShippedContent();
            var content = shipped.Create();
            shipped.UseTestMaps(content);
            return content;
        }

        /// <summary>The arena as open ground 40 tiles long, its rats too sturdy to die.</summary>
        private ContentDefinitions Field()
        {
            var content = ShippedOnTestMaps();
            content.Locations.Find(location => location.Key == Arena).Size = new int2(40, 13);
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = SturdyHealth;
            return content;
        }

        /// <summary>World units a tick.</summary>
        private float SpeedOf(SimTestWorld sim, Entity unit)
        {
            return sim.GetSingleton<MovementRules>().CalculateMoveSpeed(StatsOf(sim, unit).MoveSpeed) / sim.GetSingleton<SimConfig>().TicksPerSecond;
        }

        private UnitBody BodyOf(SimTestWorld sim, Entity unit)
        {
            return new UnitBody(sim.LocalPosition(unit), sim.EntityManager.GetComponentData<BodyRadius>(unit).Value);
        }

        private StatBlock StatsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value;
        }

        private int ChanceOf(SimTestWorld sim, Entity unit)
        {
            return StatsOf(sim, unit).BlockChance;
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        private ContentId[] EffectsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Select(effect => effect.EffectId).ToArray();
        }

        private string Numbers(IEnumerable<float> values)
        {
            return string.Join(", ", values.Select(value => value.ToString("F2")));
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
