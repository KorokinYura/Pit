using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Save;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The pack leader in its den on the shipped content and config: a group's whole run, the wolves it calls, its bite on a shield, and
    /// a game closed in the middle. What a run and a howl are: BossRunTests and SummonTests.
    /// </summary>
    public sealed class PackLeaderTests
    {
        private const string Den = "pack_leader_den";
        private const string Key = "wolf_lure";
        private const string Leader = "pack_leader";
        private const string Wolf = "wolf";
        private const int SturdyHealth = 100_000;
        private const int Level = 10;
        /// <summary>Twenty minutes: no run is as long.</summary>
        private const int MostTicks = 12_000;
        /// <summary>For the called wolves to come to whoever the leader fights: ten tiles, and round it.</summary>
        private const int TicksToCome = 80;
        /// <summary>In tiles from the one they fight: nobody at home is as near.</summary>
        private const float InTheFight = 4f;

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

        /// <summary>
        /// A Guardian, a Cleric, an archer and a mage of level 10 in gear of rank 0, on autobattle: they go to the leader, it howls twice,
        /// and the run ends with the group in the village, whoever won. Four are one more than a new game lets be active at that point
        /// (StartingActiveCharacterLimit): the fight takes each of the four classes. The same seed gives the same state.
        /// </summary>
        [Test]
        public void GroupOnAutobattle_FightsTheRunToItsEnd_SameSeedSameState()
        {
            ulong first = Fight(seed: 7);

            Assert.That(Fight(seed: 7), Is.EqualTo(first));
        }

        /// <summary>
        /// Wherever in the den the leader fights, the wolves of both howls come to that fight and stay in it while it stays there. It never
        /// tries their leash: whoever stands still is inside the territory of a wolf called within SummonMaxDistance.
        /// </summary>
        [TestCase(8.5f, 18.5f)]
        [TestCase(4.5f, 19.5f)]
        [TestCase(23.5f, 17.5f)]
        [TestCase(12.5f, 7.5f)]
        [TestCase(16.5f, 10.5f)]
        public void CalledWolves_ComeToTheFight_AndStay(float x, float y)
        {
            using var sim = NewSim(Sturdy(), decisions: false);
            var hero = EnterAlone(sim, "warrior");
            var leader = Only(sim, Leader);
            sim.StandForGood(hero, new float2(x, y));
            sim.RequestDamage(leader, 1, source: hero);
            TickUntilNear(sim, leader, hero);

            foreach (int percent in new[] { 70, 35 })
            {
                sim.EntityManager.SetHealth(leader, MaxHealthOf(sim, Leader) * percent / 100);
                sim.Tick(TicksToCome);
                AssertAllFight(percent);
                sim.Tick(300);
                AssertAllFight(percent);
            }

            void AssertAllFight(int percent)
            {
                var wolves = InTheDen(sim, Wolf);
                Assert.That(wolves, Has.Length.EqualTo(percent == 70 ? 4 : 8), $"called at {percent}%");
                foreach (var wolf in wolves)
                {
                    Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(wolf).Value, Is.EqualTo(hero), $"at {percent}%");
                    Assert.That(math.distance(sim.LocalPosition(wolf), sim.LocalPosition(hero)), Is.LessThan(InTheFight), $"at {percent}%");
                }
            }
        }

        /// <summary>
        /// The one they fight crosses the den with the leader after it. A called wolf acts within its own territory, as any other: one whose
        /// home is then farther than its LeashRange turns back, and so does one left behind by more than its AggroRange. Each does so once, goes home
        /// and stays calm there, also when the target is back; only a blow brings it again. The others stay in the fight. The
        /// run ends with the leader, whoever of them lives. How many turn back depends on where the seed puts them.
        /// </summary>
        /// <param name="turnedBack">Of the four called.</param>
        /// <param name="leashed">Of those, the ones whose target had gone past their LeashRange; the others were left behind.</param>
        [TestCase(1u, 1, 1)]
        [TestCase(4u, 3, 2)]
        public void FightGoesAcrossTheDen_WolvesFarFromHome_TurnBack_TheRunStillEnds(uint seed, int turnedBack, int leashed)
        {
            var (start, farSide) = (new float2(4.5f, 19.5f), new float2(23.5f, 17.5f));
            using var sim = NewSim(Sturdy(), decisions: false, seed);
            var hero = EnterAlone(sim, "warrior");
            var leader = Only(sim, Leader);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            sim.Teleport(hero, start);
            sim.RequestDamage(leader, 1, source: hero);
            TickUntilNear(sim, leader, hero);
            sim.EntityManager.SetHealth(leader, MaxHealthOf(sim, Leader) * 70 / 100);
            sim.Tick(TicksToCome);
            var wolves = InTheDen(sim, Wolf);
            Assert.That((wolves.Length, wolves.All(IsAfterTheHero)), Is.EqualTo((4, true)), "precondition: called, and in the fight");

            sim.OrderMove(hero, farSide);
            var gone = new List<Entity>();
            int outside = 0;
            for (int tick = 0; tick < 600; tick++)
            {
                sim.Tick();
                Assert.That(gone.Any(IsAfterTheHero), Is.False, "none changes its mind");
                foreach (var wolf in wolves.Except(gone).Where(wolf => !IsAfterTheHero(wolf)).ToList())
                {
                    bool isOutside = DistanceFromHome(wolf, hero) > DefinitionOf(wolf).LeashRange;
                    outside += isOutside ? 1 : 0;
                    Assert.That(isOutside || Distance(wolf, hero) > DefinitionOf(wolf).AggroRange, Is.True, "it had a reason");
                    gone.Add(wolf);
                }
            }

            Assert.That(gone, Has.Count.EqualTo(turnedBack));
            Assert.That(outside, Is.EqualTo(leashed), "by their leash");
            Assert.That(Distance(leader, hero), Is.LessThan(InTheFight), "the leader came along");
            AssertTheGoneAtHome();

            sim.OrderMove(hero, start);
            sim.Tick(600);
            AssertTheGoneAtHome();

            gone.ForEach(wolf => sim.RequestDamage(wolf, 1, source: hero));
            sim.Tick(TicksToCome);
            Assert.That(wolves.All(wolf => IsAfterTheHero(wolf) && Distance(wolf, hero) < InTheFight), Is.True, "struck, they come again");

            sim.RequestDamage(leader, 100 * MaxHealthOf(sim, Leader), source: hero);
            sim.Tick();
            Assert.That((InTheDen(sim, Leader).Length, InTheDen(sim, Wolf).Length), Is.EqualTo((0, 4)), "precondition: only the leader is dead");
            sim.Tick(sim.GetSingleton<SimConfig>().BossRunLootTicks + 5);
            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, hero)).Location, Is.EqualTo(Entity.Null), "the run ended");
            Assert.That(InTheDen(sim, Wolf), Is.Empty);

            void AssertTheGoneAtHome()
            {
                foreach (var wolf in wolves)
                {
                    Assert.That(IsAfterTheHero(wolf), Is.EqualTo(!gone.Contains(wolf)));
                    Assert.That(gone.Contains(wolf) ? DistanceFromHome(wolf, wolf) : Distance(wolf, hero), Is.LessThan(gone.Contains(wolf) ? 1f : InTheFight));
                }
            }

            bool IsAfterTheHero(Entity wolf) => sim.EntityManager.GetComponentData<EnemyTarget>(wolf).Value == hero;

            float Distance(Entity a, Entity b) => math.distance(sim.LocalPosition(a), sim.LocalPosition(b));

            float DistanceFromHome(Entity wolf, Entity unit) => math.distance(sim.EntityManager.GetComponentData<HomePosition>(wolf).Value, sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy);

            (float LeashRange, float AggroRange) DefinitionOf(Entity wolf)
            {
                ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
                ref var definition = ref content.Enemies[content.FindEnemy(sim.EntityManager.GetComponentData<EnemyUnit>(wolf).DefinitionId)];
                return (definition.LeashRange, definition.AggroRange);
            }
        }

        /// <summary>Its bite is a physical blow: a Guardian's shield takes a part of some.</summary>
        [Test]
        public void Bite_BlockedByAShield_HurtsLess()
        {
            using var sim = NewSim(Sturdy(), decisions: false);
            var guardian = EnterAlone(sim, GuardianContent.Guardian);
            var leader = Only(sim, Leader);
            sim.StandForGood(guardian, sim.LocalPosition(leader) + new float2(1.5f, 0f));
            var bites = new List<HitEvent>();
            for (int tick = 0; tick < 600; tick++)
            {
                sim.Tick();
                bites.AddRange(sim.Events<HitEvent>().Where(hit => hit.Target == guardian && hit.SkillId == new ContentId("leader_bite")));
            }

            var (blocked, whole) = (bites.Where(bite => bite.IsBlocked).ToList(), bites.Where(bite => !bite.IsBlocked).ToList());

            Assert.That((blocked.Count, whole.Count), Is.Not.EqualTo((0, 0)), "it bites");
            Assert.That(blocked, Is.Not.Empty, "some are blocked");
            Assert.That(whole, Is.Not.Empty, "and some are not");
            Assert.That(blocked.Max(bite => bite.Amount), Is.LessThan(whole.Min(bite => bite.Amount)));
        }

        /// <summary>Review Focus 1 of the old forest's plan: the game closed in the middle of a run leaves the key spent and the group alive in the village.</summary>
        [Test]
        public void ClosedInTheMiddle_KeySpent_GroupAliveInTheVillage()
        {
            string json;
            using (var original = NewSim(new ShippedContent().Create(), decisions: true))
            {
                original.Give(original.Stash, Key, 1);
                EnterAs(original, Hire(original, "warrior"), Hire(original, "archer"));
                original.Tick(50);
                Assert.That(InTheDen(original, Leader), Has.Length.EqualTo(1), "precondition: in the middle");
                Assert.That(original.CountOf(original.Stash, Key), Is.EqualTo(1), "precondition: of two keys one is spent");
                json = new SaveSerializer().Serialize(new SaveWriter().Write(original.World));
            }

            using var sim = NewSim(new ShippedContent().Create(), decisions: true);
            var report = new SaveLoader().Load(sim.World, new SaveSerializer().Deserialize(json));
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            foreach (string name in new[] { "warrior", "archer" })
            {
                var hero = sim.FindCharacter(name);
                Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, hero)).Location, Is.EqualTo(Entity.Null), $"{name} in the village");
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False, $"{name} alive");
            }

            Assert.That(sim.CountOf(sim.Stash, Key), Is.EqualTo(1));
        }

        private ulong Fight(uint seed)
        {
            var content = new ShippedContent().Create();
            using var sim = NewSim(content, decisions: true, seed);
            var members = new[]
            {
                Hire(sim, GuardianContent.Guardian, ("fang_spear", EquipmentSlotKind.MainHand), ("boarhide_shield", EquipmentSlotKind.OffHand), ("battered_cuirass", EquipmentSlotKind.Armor)),
                Hire(sim, HealerContent.Healer, ("fang_staff", EquipmentSlotKind.MainHand), ("boarhide_shield", EquipmentSlotKind.OffHand), ("cloth_armor", EquipmentSlotKind.Armor)),
                Hire(sim, ArcherContent.Archer, ("fang_bow", EquipmentSlotKind.MainHand), ("leather_armor", EquipmentSlotKind.Armor)),
                Hire(sim, MageContent.Mage, ("fang_tall_staff", EquipmentSlotKind.MainHand), ("cloth_armor", EquipmentSlotKind.Armor)),
            };
            foreach (var member in members)
            {
                TeachSkills(sim, content, member);
            }

            var group = EnterAs(sim, members);
            var leader = Only(sim, Leader);
            int howls = 0;
            bool isStruck = false;
            int ticks = 0;
            for (; ticks < MostTicks && sim.EntityManager.GetComponentData<Group>(group).Location != Entity.Null; ticks++)
            {
                sim.Tick();
                isStruck |= sim.Events<HitEvent>().Any(hit => hit.Target == leader && members.Contains(hit.Source));
                howls = sim.EntityManager.Exists(leader) ? sim.EntityManager.GetComponentData<SummonState>(leader).Used : howls;
            }

            bool isWon = members.Any(member => sim.CountOf(member, "leaders_claw") > 0);
            TestContext.WriteLine($"seed {seed}: the run took {ticks} ticks, {howls} howls, {(isWon ? "the group has the claw" : "no claw")}");
            Assert.That(isStruck, Is.True, "they went for it");
            Assert.That(howls, Is.EqualTo(2));
            Assert.That(ticks, Is.LessThan(MostTicks), "the run ended");
            Assert.That(members.Select(member => sim.EntityManager.IsComponentEnabled<Fallen>(member)), Is.All.False, "all alive in the village");
            Assert.That(sim.CountOf(sim.Stash, Key), Is.Zero);
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>Everything of its class its level allows without a book, each active skill used whenever it can be but the stances, which are the player's choice.</summary>
        private void TeachSkills(SimTestWorld sim, ContentDefinitions content, Entity member)
        {
            string classKey = sim.EntityManager.GetComponentData<CharacterName>(member).Value.ToString();
            foreach (var learnable in content.Classes.Single(definition => definition.Key == classKey).Learnable.Where(entry => entry.Level <= Level && string.IsNullOrEmpty(entry.Book)))
            {
                sim.SetKnownLevel(member, learnable.Skill, 1);
                var skill = content.Skills.Single(definition => definition.Key == learnable.Skill);
                int free = System.Array.FindIndex(sim.BarOf(member), slot => slot.Skill.IsNone);
                if (!skill.IsPassive && !skill.IsToggle && free >= 0)
                {
                    sim.PutOnBar(member, free, learnable.Skill, isLooped: true);
                }
            }
        }

        /// <summary>A hire of the class, named after it, at the level, with these in its slots.</summary>
        private Entity Hire(SimTestWorld sim, string classKey, params (string Item, EquipmentSlotKind Kind)[] gear)
        {
            sim.Gold = 1_000_000;
            if (sim.FindCharacter("starter") == Entity.Null)
            {
                // A class that is no starter can't be hired first.
                sim.Hire("starter", "warrior");
            }

            var hero = sim.Hire(classKey, classKey);
            Assert.That(hero, Is.Not.EqualTo(Entity.Null), $"precondition: hired {classKey}");
            sim.SetLevel(hero, Level);
            foreach (var (item, kind) in gear)
            {
                sim.Equip(hero, item, default(EquipmentLayout).SlotOf(kind));
            }

            return hero;
        }

        private Entity EnterAlone(SimTestWorld sim, string classKey)
        {
            var hero = Hire(sim, classKey);
            EnterAs(sim, hero);
            return hero;
        }

        /// <summary>A group of them in the den, for a key.</summary>
        private Entity EnterAs(SimTestWorld sim, params Entity[] members)
        {
            sim.ActiveCharacterLimit = members.Length;
            sim.Give(sim.Stash, Key, 1);
            var group = sim.CreateGroup(members);
            sim.SendGroup(group, Den);
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: sent");
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation(Den)), "precondition: in the den");
            return group;
        }

        private void TickUntilNear(SimTestWorld sim, Entity leader, Entity hero)
        {
            for (int tick = 0; tick < 200 && math.distance(sim.LocalPosition(leader), sim.LocalPosition(hero)) > 2f; tick++)
            {
                sim.Tick();
            }

            Assert.That(math.distance(sim.LocalPosition(leader), sim.LocalPosition(hero)), Is.LessThan(2f), "precondition: the leader came");
        }

        private Entity Only(SimTestWorld sim, string enemy) => InTheDen(sim, enemy).Single();

        /// <summary>The living enemies of this kind in the one den there is.</summary>
        private Entity[] InTheDen(SimTestWorld sim, string enemy)
        {
            int index = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Den)).Index;
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<EnemyUnit, LocationId>().WithDisabled<Dead>().Build(sim.EntityManager);
            query.SetSharedComponentFilter(new LocationId { Index = index });
            return query.ToEntityArray(Allocator.Temp).ToArray().Where(unit => sim.EntityManager.GetComponentData<EnemyUnit>(unit).DefinitionId == new ContentId(enemy)).ToArray();
        }

        private Entity GroupOf(SimTestWorld sim, Entity hero) => sim.EntityManager.GetComponentData<GroupMember>(hero).Group;

        private int MaxHealthOf(SimTestWorld sim, string enemy)
        {
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            return content.Enemies[content.FindEnemy(new ContentId(enemy))].Stats.MaxHp;
        }

        /// <summary>Nobody of a class dies of the den.</summary>
        private ContentDefinitions Sturdy()
        {
            var content = new ShippedContent().Create();
            content.Classes.ForEach(characterClass => characterClass.BaseStats.MaxHp = SturdyHealth);
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions content, bool decisions, uint seed = 1)
        {
            var sim = new SimTestWorld(content, seed, _config, ticks: 1);
            if (!decisions)
            {
                sim.DisableSystem<CharacterDecisionSystem>();
            }

            return sim;
        }
    }
}
