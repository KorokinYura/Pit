using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Save;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// The shipped training played on the shipped outpost and in its cellar with the shipped config, from a new game: every starter class
    /// finishes it alone, a group wiped out with nothing left comes back wherever it fell, and a load anywhere goes on from there.
    /// </summary>
    public sealed class TrainingTests
    {
        private const string Outpost = "outpost";
        private const string Cellar = "cellar";
        private const string King = "rat_king";
        /// <summary>The king's step, the sergeant's last one.</summary>
        private const int KingStep = 8;
        private const string Bruna = "sergeant_bruna";
        private const string Cloak = "cloth_cloak";
        /// <summary>Far more ticks than any step needs: only a class that can't finish one reaches it. The slowest is the mage, which
        /// waits for mana at the rats (Yura, 2026-12-29: it stays so).</summary>
        private const int StepLimit = 10_000;

        private static readonly string[] Potions = { "heal_potion", "mana_potion" };

        private readonly ContentDefinitions _content = new ShippedContent().Create();
        private readonly NpcContent _npcs = new NpcContent();
        private readonly PassageContent _passages = new PassageContent();
        private SimulationSubscene _subscene = null!;

        [OneTimeSetUp]
        public void OpenConfig()
        {
            _subscene = new SimulationSubscene();
        }

        [OneTimeTearDown]
        public void CloseConfig()
        {
            _subscene.Dispose();
        }

        /// <summary>
        /// On autobattle, set beside what it is to hunt, a skill learned at each level the gold is for, and the quests' potions on the bar.
        /// How long it takes, how much it is hurt and how many potions it drinks is printed, not pinned.
        /// </summary>
        [Test]
        public void EveryStarterClass_FinishesTheTraining([Values("warrior", "archer", "elemental_mage")] string classKey)
        {
            using var sim = NewSim();
            var run = new Run(this, sim, sim.StartGame("Bran", classKey), true);
            sim.Tick(2);

            for (int step = 0; step < KingStep; step++)
            {
                run.Play(step);
                TestContext.Out.WriteLine($"{classKey} step {step + 1}: {run.Describe()}");
            }

            Assert.That(sim.EntityManager.GetComponentData<Character>(run.Hero).Level, Is.GreaterThanOrEqualTo(5));
            Assert.That(run.GoldGiven, Is.EqualTo(1400));
            Assert.That(sim.OpenOf("hub"), Is.Empty, "only the king opens it");

            run.Play(KingStep);
            TestContext.Out.WriteLine($"{classKey} step {KingStep + 1}: {run.Describe()}");
            Assert.That(sim.OpenOf("hub", "field", "fields", Cellar), Is.EqualTo(new[] { "hub", Cellar }));
            Assert.That(sim.CountOf(run.Hero, "kings_fang") + sim.CountOf(sim.Stash, "kings_fang"), Is.Positive);
        }

        /// <summary>
        /// Odo's two steps by requests alone, for each starter class: the fang to the stash, the weapon made and worn, a companion hired for
        /// nothing, both to the fields, and the claim from the village.
        /// </summary>
        [TestCase("warrior", "fang_sword", "healer")]
        [TestCase("archer", "fang_bow", "archer")]
        [TestCase("elemental_mage", "fang_staff", "warrior")]
        public void FromTheKingsClaim_ToTheLastOne(string classKey, string weapon, string companionClass)
        {
            using var sim = NewSim();
            var hero = sim.StartGame("Bran", classKey);
            sim.Tick(2);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            Begin(sim, KingStep, true);
            SetProgress(sim, new int4(1, 0, 0, 0));
            StandByBruna(sim, hero);
            sim.TurnInQuest(Quest(KingStep).Key, hero);
            Assert.That(Taken(sim), Is.EqualTo(new[] { Quest(KingStep + 1).Key }));

            sim.Recall(group);
            Accepted(sim);
            var bag = sim.InventoryOf(hero);
            var stash = sim.InventoryOf(sim.Stash);
            for (int i = 0; i < Quest(KingStep).RewardItems.Count; i++)
            {
                sim.MoveItem(bag, SlotOf(sim, bag, Quest(KingStep).RewardItems[i].Item), stash, i);
                Accepted(sim);
            }

            sim.Craft(weapon);
            Accepted(sim);
            sim.TurnInQuest(Quest(KingStep + 1).Key);
            Accepted(sim);
            Assert.That((sim.FreeHires, sim.OpenOf("fields").Length), Is.EqualTo((1, 1)));
            Assert.That(Taken(sim), Is.EqualTo(new[] { Quest(KingStep + 2).Key }));
            int free = Enumerable.Range(0, 1000).First(slot => sim.SeenItem(bag, slot).IsNone);
            sim.MoveItem(stash, SlotOf(sim, stash, weapon), bag, free);
            Accepted(sim);
            sim.MoveItem(bag, free, sim.EquipmentOf(hero), default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Accepted(sim);

            long gold = sim.Gold;
            // As the game hires it, under manual control: sim.Hire would switch it to autobattle.
            sim.Queue(new HireCharacterRequest { Name = "Mira", ClassId = new ContentId(companionClass) });
            sim.Tick();
            Accepted(sim);
            var companion = sim.FindCharacter("Mira");
            Assert.That(sim.EntityManager.GetComponentData<Control>(companion).Mode, Is.EqualTo(ControlMode.Manual));
            Assert.That((sim.Gold, sim.FreeHires), Is.EqualTo((gold, 0)));
            sim.MoveMember(companion, group);
            Accepted(sim);
            sim.SendGroup(group, "fields");
            Accepted(sim);
            sim.Tick();
            Assert.That((IsIn(sim, hero, "fields"), IsIn(sim, companion, "fields")), Is.EqualTo((true, true)));
            sim.Recall(group);
            Accepted(sim);
            sim.TurnInQuest(Quest(KingStep + 2).Key);
            Accepted(sim);

            Assert.That((sim.Gold, sim.CountOf(sim.Stash, "heal_potion")), Is.EqualTo((gold + 300, 5)));
            Assert.That(sim.ActiveQuests, Is.Empty);
            Assert.That(sim.CompletedQuests, Is.EqualTo(Chain(_content.Quests.Count(quest => quest.IsTraining))), "the training is over");
        }

        /// <summary>Dead in the cellar while the village is closed: Rejoin brings the group back at the foot of the stairs, and they lead up.</summary>
        [Test]
        public void WipedOutInTheCellar_RejoinsThere()
        {
            using var sim = NewSim();
            var hero = sim.StartGame("Bran", "warrior");
            sim.Tick(2);
            Begin(sim, KingStep, true);
            var run = new Run(this, sim, hero, false);
            run.GoThroughTo(Cellar);
            sim.RequestDamage(hero, 100_000);
            sim.Tick(2);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition");
            Assert.That(sim.OpenOf("hub"), Is.Empty, "precondition");

            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.Tick(100);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
            Assert.That(IsIn(sim, hero, Cellar), Is.True);
            run.GoThroughTo(Outpost);
        }

        /// <summary>Loaded in the cellar with the king dead: the kill is counted, the door is still found, and the claim opens the village.</summary>
        [Test]
        public void LoadedAfterTheKingsDeath_ClaimsUpstairs()
        {
            string json;
            using (var original = NewSim())
            {
                var before = original.StartGame("Bran", "warrior");
                original.Tick(2);
                Begin(original, KingStep, true);
                new Run(this, original, before, false).GoThroughTo(Cellar);
                original.Tick(20);
                original.RequestDamage(Enemy(original, King), 100_000, source: before);
                original.Tick(2);
                Assert.That(original.ActiveQuests.Single().Progress.x, Is.EqualTo(1), "precondition");
                json = Saved(original);
            }

            using var sim = Loaded(json);
            var hero = sim.FindCharacter("Bran");
            Assert.That(IsIn(sim, hero, Cellar), Is.True);
            Assert.That(sim.ActiveQuests.Single().Progress.x, Is.EqualTo(1));
            Assert.That(sim.OpenOf(Cellar, "hub"), Is.EqualTo(new[] { Cellar }), "found stays found");

            new Run(this, sim, hero, false).GoThroughTo(Outpost);
            StandByBruna(sim, hero);
            sim.TurnInQuest(Quest(KingStep).Key, hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.OpenOf("hub", "field"), Is.EqualTo(new[] { "hub" }));
        }

        /// <summary>Dead with no gold and no potion, and buying none: Rejoin brings the group back, and nothing of the training needs either.</summary>
        [Test]
        public void WipedOutWithNothing_RejoinsAndFinishes()
        {
            using var sim = NewSim();
            var hero = sim.StartGame("Bran", "warrior");
            sim.Tick(2);
            Begin(sim, 5, true);
            sim.SetLevel(hero, 2);
            Assert.That((sim.Gold, Potions.Sum(potion => sim.CountOf(hero, potion))), Is.EqualTo((0L, 0)), "precondition");
            sim.RequestDamage(hero, 100_000);
            sim.Tick(2);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition");

            var run = new Run(this, sim, hero, false);
            for (int step = 5; step < 8; step++)
            {
                run.Play(step);
                TestContext.Out.WriteLine($"nothing left, step {step + 1}: {run.Describe()}");
            }

            Assert.That(run.Deaths, Is.Positive, "it was brought back");
        }

        /// <summary>A load in the middle of a step keeps what was counted, and the step is finished and claimed after it.</summary>
        [Test]
        public void LoadedInsideAStep_GoesOn([Range(0, 8)] int step)
        {
            var quest = Quest(step);
            var half = new int4(0);
            string json;
            using (var original = NewSim())
            {
                original.StartGame("Bran", "warrior");
                original.Tick(2);
                Begin(original, step, true);
                for (int i = 0; i < quest.Objectives.Count; i++)
                {
                    half[i] = quest.Objectives[i].Kind switch
                    {
                        QuestObjectiveKind.Kill or QuestObjectiveKind.HitEnemy => quest.Objectives[i].Count / 2,
                        // Read from the world, and it is of level 1; or its only blow landed, which leaves another objective to do.
                        QuestObjectiveKind.ReachLevel or QuestObjectiveKind.Autobattle => 1,
                        _ => 0,
                    };
                }

                SetProgress(original, half);
                json = Saved(original);
            }

            using var sim = Loaded(json);
            Assert.That(sim.ActiveQuests.Select(active => active.QuestId), Is.EqualTo(new[] { new ContentId(quest.Key) }));
            Assert.That(sim.ActiveQuests[0].Progress, Is.EqualTo(half));
            Assert.That(sim.CompletedQuests, Is.EqualTo(Chain(step)));

            var hero = sim.FindCharacter("Bran");
            StandByBruna(sim, hero);
            sim.TurnInQuest(quest.Key, hero);
            Assert.That(sim.ActiveQuests, Has.Length.EqualTo(1), "not met yet");

            Meet(sim, hero, quest);
            sim.TurnInQuest(quest.Key, hero);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Has.Member(new ContentId(quest.Key)));
            Assert.That(sim.OpenOf("hub", "field"), Is.EqualTo(step == KingStep ? new[] { "hub" } : new string[0]));
        }

        /// <summary>With one quest claimed and the next not taken, the load takes nothing by itself, and the sergeant has the next one.</summary>
        [Test]
        public void LoadedBetweenTwoSteps_TheNextIsStillThere([Range(1, 8)] int step)
        {
            string json;
            using (var original = NewSim())
            {
                original.StartGame("Bran", "warrior");
                original.Tick(2);
                Begin(original, step, false);
                json = Saved(original);
            }

            using var sim = Loaded(json);
            Assert.That(sim.ActiveQuests, Is.Empty);

            var hero = sim.FindCharacter("Bran");
            StandByBruna(sim, hero);
            sim.TakeQuest(Quest(step).Key, hero);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.ActiveQuests.Select(active => active.QuestId), Is.EqualTo(new[] { new ContentId(Quest(step).Key) }));
        }

        private void Accepted(SimTestWorld sim)
        {
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        private string[] Taken(SimTestWorld sim)
        {
            return sim.ActiveQuests.Select(active => _content.Quests.Single(quest => new ContentId(quest.Key) == active.QuestId).Key).ToArray();
        }

        private int SlotOf(SimTestWorld sim, ItemContainerRef container, string item)
        {
            return Enumerable.Range(0, 1000).First(slot => sim.SeenItem(container, slot) == new ContentId(item));
        }

        private SimTestWorld NewSim()
        {
            return new SimTestWorld(_content, settings: _subscene.Find<SimConfigAuthoring>(), ticks: 1, startLocation: Outpost);
        }

        private string Saved(SimTestWorld sim)
        {
            return new SaveSerializer().Serialize(new SaveWriter().Write(sim.World));
        }

        private SimTestWorld Loaded(string json)
        {
            var sim = NewSim();
            try
            {
                var report = new SaveLoader().Load(sim.World, new SaveSerializer().Deserialize(json));
                sim.Tick(2);
                Assert.That(report.Warnings, Is.Empty);
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        private ContentId[] Chain(int count)
        {
            return Enumerable.Range(0, count).Select(step => new ContentId(Quest(step).Key)).ToArray();
        }

        private QuestDefinition Quest(int step)
        {
            var quest = _content.Quests.Single(candidate => candidate.IsTraining && string.IsNullOrEmpty(candidate.Requires));
            for (int i = 0; i < step; i++)
            {
                string before = quest.Key;
                quest = _content.Quests.Single(candidate => candidate.IsTraining && candidate.Requires == before);
            }

            return quest;
        }

        /// <summary>The quest log when the steps before this one are done.</summary>
        private void Begin(SimTestWorld sim, int step, bool isTaken)
        {
            var completed = sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity);
            completed.Clear();
            foreach (var id in Chain(step))
            {
                completed.Add(new CompletedQuest { QuestId = id });
            }

            var active = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
            active.Clear();
            if (isTaken)
            {
                active.Add(new ActiveQuest { QuestId = new ContentId(Quest(step).Key) });
            }
        }

        private void SetProgress(SimTestWorld sim, int4 progress)
        {
            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).ElementAt(0).Progress = progress;
        }

        /// <summary>Everything the quest asks for, done at once.</summary>
        private void Meet(SimTestWorld sim, Entity hero, QuestDefinition quest)
        {
            var progress = new int4(0);
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                progress[i] = quest.Objectives[i].Count;
            }

            sim.SetLevel(hero, 5);
            sim.SetKnownLevel(hero, "battle_cry", 1);
            sim.Equip(hero, Cloak, default(EquipmentLayout).SlotOf(EquipmentSlotKind.Cloak));
            SetProgress(sim, progress);
        }

        private void StandByBruna(SimTestWorld sim, Entity hero)
        {
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.OrderManualStop(hero);
            sim.Teleport(hero, sim.LocalPosition(_npcs.Find(sim, Bruna)) - new float2(1f, 0f));
        }

        private bool IsIn(SimTestWorld sim, Entity unit, string location)
        {
            return sim.EntityManager.GetSharedComponent<LocationId>(unit).Index == sim.EntityManager.GetComponentData<Location>(sim.GetLocation(location)).Index;
        }

        private Entity Enemy(SimTestWorld sim, string key)
        {
            using var query = sim.EntityManager.CreateEntityQuery(typeof(EnemyUnit));
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray().Single(enemy => sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == new ContentId(key));
        }

        /// <summary>One character playing the training as its texts say.</summary>
        private sealed class Run
        {
            /// <summary>Without a hit for this long it is set beside its prey again: 20 seconds.</summary>
            private const int IdleTicks = 200;
            /// <summary>For the walk to a passage it is set near instead: ten seconds, which the shipped outpost's takes at least.</summary>
            private const int WalkTicks = 100;
            /// <summary>In cells: from the king to where it is set, out of his reach.</summary>
            private const float KingDistance = 3f;

            private readonly TrainingTests _tests;
            private readonly SimTestWorld _sim;
            private readonly bool _usesRewards;
            private readonly int[] _potionsUsed = new int[Potions.Length];
            private float _healthLost;
            private int _ticks;

            /// <param name="usesRewards">Learns skills for the gold and drinks the potions.</param>
            public Run(TrainingTests tests, SimTestWorld sim, Entity hero, bool usesRewards)
            {
                _tests = tests;
                _sim = sim;
                Hero = hero;
                _usesRewards = usesRewards;
            }

            public Entity Hero { get; }

            public int Deaths { get; private set; }

            public long GoldGiven { get; private set; }

            private bool IsDead => _sim.EntityManager.IsComponentEnabled<Fallen>(Hero);

            /// <summary>Finds the passage on foot if nobody has yet, and goes through it, both by hand.</summary>
            public void GoThroughTo(string target)
            {
                _sim.SetControlMode(Hero, ControlMode.Manual);
                var passage = _tests._passages.Find(_sim, target);
                _sim.Teleport(Hero, Before(_sim.LocalPosition(passage)));
                _sim.OrderManualStop(Hero);
                for (int i = 0; i < WalkTicks; i++)
                {
                    Tick();
                }

                _sim.OrderManualMove(Hero, _sim.LocalPosition(passage));
                TickUntil(() => _sim.OpenOf(target).Length == 1, $"{target} is found");
                _sim.OrderManualApproach(Hero, passage);
                TickUntil(() => _tests.IsIn(_sim, Hero, target), $"through to {target}");
                Assert.That(_sim.RejectionReasons(), Is.Empty);
            }

            /// <summary>Takes the step's quest unless it is taken, does what it asks and claims it.</summary>
            public void Play(int step)
            {
                var quest = _tests.Quest(step);
                (_healthLost, _ticks) = (0f, 0);
                System.Array.Clear(_potionsUsed, 0, _potionsUsed.Length);
                RejoinIfDead();
                if (_sim.ActiveQuests.Length == 0)
                {
                    GoToBruna();
                    _sim.TakeQuest(quest.Key, Hero);
                    Assert.That(_sim.ActiveQuests, Has.Length.EqualTo(1), $"{quest.Key} is taken");
                }

                foreach (var objective in quest.Objectives)
                {
                    Do(quest, objective);
                }

                RejoinIfDead();
                GoToBruna();
                _sim.TurnInQuest(quest.Key, Hero);
                Assert.That(_sim.CompletedQuests, Has.Member(new ContentId(quest.Key)), $"{quest.Key} is claimed: {string.Join(", ", _sim.RejectionReasons())}");
                GoldGiven += quest.RewardGold;
                if (_usesRewards)
                {
                    LearnCheapest();
                    PutPotionsOnBar();
                }
            }

            public string Describe()
            {
                int level = _sim.EntityManager.GetComponentData<Character>(Hero).Level;
                return $"level {level}, gold {_sim.Gold}, health lost {_healthLost:0}, heal potions used {_potionsUsed[0]}, mana potions used {_potionsUsed[1]}, deaths so far {Deaths}, seconds {_ticks / 10}";
            }

            private void Do(QuestDefinition quest, QuestObjectiveDefinition objective)
            {
                switch (objective.Kind)
                {
                    case QuestObjectiveKind.TalkTo:
                        _sim.SetControlMode(Hero, ControlMode.Manual);
                        _sim.OrderManualApproach(Hero, _tests._npcs.Find(_sim, objective.Npc!));
                        TickUntil(quest, objective, null);
                        break;
                    case QuestObjectiveKind.HitEnemy:
                        _sim.SetControlMode(Hero, ControlMode.Manual);
                        _sim.OrderManualAttack(Hero, Dummy());
                        TickUntil(quest, objective, null);
                        break;
                    case QuestObjectiveKind.WearItem:
                        int slot = Enumerable.Range(0, 1000).First(i => _sim.SeenItem(_sim.InventoryOf(Hero), i) == new ContentId(objective.Item!));
                        _sim.MoveItem(_sim.InventoryOf(Hero), slot, _sim.EquipmentOf(Hero), default(EquipmentLayout).SlotOf(EquipmentSlotKind.Cloak));
                        Assert.That(IsMet(quest, objective), Is.True, "worn");
                        break;
                    case QuestObjectiveKind.LearnSkill:
                        LearnCheapest();
                        Assert.That(IsMet(quest, objective), Is.True, "learned");
                        break;
                    default:
                        Hunt(quest, objective);
                        break;
                }
            }

            private void Hunt(QuestDefinition quest, QuestObjectiveDefinition objective)
            {
                if (objective.Location != null && !_tests.IsIn(_sim, Hero, objective.Location))
                {
                    GoThroughTo(objective.Location);
                }

                _sim.SetControlMode(Hero, ControlMode.Auto);
                TickUntil(quest, objective, objective.Enemy ?? "rat");
            }

            private void TickUntil(QuestDefinition quest, QuestObjectiveDefinition objective, string? prey)
            {
                int idle = IdleTicks;
                for (int i = 0; !IsMet(quest, objective); i++)
                {
                    Assert.That(i, Is.LessThan(StepLimit), $"{quest.Key}, {objective.Kind}: {Describe()}");
                    if (RejoinIfDead() || idle >= IdleTicks)
                    {
                        idle = 0;
                        if (prey != null)
                        {
                            _sim.Teleport(Hero, EdgeOf(prey));
                        }
                    }

                    idle = Tick() ? 0 : idle + 1;
                }
            }

            private void TickUntil(System.Func<bool> isDone, string what)
            {
                for (int i = 0; !isDone(); i++)
                {
                    Assert.That(i, Is.LessThan(IdleTicks), what);
                    Tick();
                }
            }

            /// <summary>One tick, counted up; whether the character hit anything.</summary>
            private bool Tick()
            {
                var before = Potions.Select(potion => _sim.CountOf(Hero, potion)).ToArray();
                _sim.Tick();
                _ticks++;
                bool hasHit = false;
                foreach (var hit in _sim.Events<HitEvent>())
                {
                    _healthLost += hit.Target == Hero ? hit.Amount / 100f : 0f;
                    hasHit |= hit.Source == Hero;
                }

                for (int i = 0; i < Potions.Length; i++)
                {
                    _potionsUsed[i] += math.max(0, before[i] - _sim.CountOf(Hero, Potions[i]));
                }

                return hasHit;
            }

            private bool RejoinIfDead()
            {
                if (!IsDead)
                {
                    return false;
                }

                Deaths++;
                _sim.Rejoin(_sim.EntityManager.GetComponentData<GroupMember>(Hero).Group);
                for (int i = 0; i < 100 && IsDead; i++)
                {
                    _sim.Tick();
                }

                Assert.That(IsDead, Is.False, "back with Rejoin");
                return true;
            }

            private void GoToBruna()
            {
                if (!_tests.IsIn(_sim, Hero, Outpost))
                {
                    GoThroughTo(Outpost);
                }

                _tests.StandByBruna(_sim, Hero);
            }

            private bool IsMet(QuestDefinition quest, QuestObjectiveDefinition objective)
            {
                int index = quest.Objectives.IndexOf(objective);
                return _sim.ActiveQuests.Any(active => active.QuestId == new ContentId(quest.Key) && active.Progress[index] >= objective.Count);
            }

            private Entity Dummy()
            {
                using var query = _sim.EntityManager.CreateEntityQuery(typeof(Dummy));
                using var dummies = query.ToEntityArray(Allocator.Temp);
                return dummies[0];
            }

            /// <summary>
            /// The cell of its zone nearest to the entry: where whoever comes from the camp meets the first of them. The king's zone is his
            /// one cell, so it is set some way before it.
            /// </summary>
            private float2 EdgeOf(string enemy)
            {
                ref var location = ref Here();
                var nearest = new float2(float.MaxValue);
                for (int z = 0; z < location.SpawnZones.Length; z++)
                {
                    if (location.SpawnZones[z].EnemyId != new ContentId(enemy))
                    {
                        continue;
                    }

                    for (int c = 0; c < location.SpawnZones[z].Cells.Length; c++)
                    {
                        var place = (float2)location.SpawnZones[z].Cells[c] + 0.5f;
                        nearest = math.distancesq(place, location.EntryPosition) < math.distancesq(nearest, location.EntryPosition) ? place : nearest;
                    }
                }

                return enemy == King ? nearest + math.normalize(location.EntryPosition - nearest) * KingDistance : nearest;
            }

            /// <summary>A place on the way to a passage from which it is not found yet.</summary>
            private float2 Before(float2 passage)
            {
                ref var location = ref Here();
                int region = location.Regions[CellAt(ref location, location.EntryPosition)];
                for (int i = 0; i < location.Regions.Length; i++)
                {
                    var place = new float2(i % location.Size.x, i / location.Size.x) + 0.5f;
                    if (location.Regions[i] == region && math.distance(place, passage) is > 2f and < 3f)
                    {
                        return place;
                    }
                }

                throw new AssertionException($"No way leads to the passage at {passage}.");
            }

            private int CellAt(ref LocationBlob location, float2 place)
            {
                var cell = (int2)math.floor(place);
                return cell.y * location.Size.x + cell.x;
            }

            private ref LocationBlob Here()
            {
                ref var content = ref _sim.GetSingleton<ContentDatabase>().Blob.Value;
                return ref content.Locations[content.FindLocation(new ContentId(_tests.IsIn(_sim, Hero, Outpost) ? Outpost : Cellar))];
            }

            /// <summary>The cheapest skill it can learn now, if there is one it can pay for; looped in the first free slot unless it is passive.</summary>
            private void LearnCheapest()
            {
                int level = _sim.EntityManager.GetComponentData<Character>(Hero).Level;
                var classId = _sim.EntityManager.GetComponentData<Character>(Hero).ClassId;
                var skill = _tests._content.Classes.Single(candidate => new ContentId(candidate.Key) == classId).Learnable
                    .Where(candidate => candidate.Level <= level && string.IsNullOrEmpty(candidate.Book) && candidate.GoldCost <= _sim.Gold && _sim.KnownLevel(Hero, candidate.Skill) == 0)
                    .OrderBy(candidate => candidate.GoldCost).FirstOrDefault();
                if (skill == null)
                {
                    return;
                }

                _sim.Learn(Hero, skill.Skill);
                Assert.That(_sim.KnownLevel(Hero, skill.Skill), Is.EqualTo(1), skill.Skill);
                if (!_tests._content.Skills.Single(candidate => candidate.Key == skill.Skill).IsPassive)
                {
                    PutInFreeSlot(skill.Skill, null);
                }
            }

            private void PutPotionsOnBar()
            {
                foreach (string potion in Potions)
                {
                    var id = new ContentId(potion);
                    if (_sim.CountOf(Hero, potion) > 0 && !_sim.EntityManager.GetBuffer<SkillBarSlot>(Hero).AsNativeArray().ToArray().Any(slot => slot.ItemId == id))
                    {
                        PutInFreeSlot(null, potion);
                    }
                }
            }

            /// <summary>Looped, and as the player does it: the game refuses what a bar can't hold.</summary>
            private void PutInFreeSlot(string? skill, string? item)
            {
                int free = System.Array.FindIndex(_sim.EntityManager.GetBuffer<SkillBarSlot>(Hero).AsNativeArray().ToArray(), slot => slot.SkillId.IsNone && slot.ItemId.IsNone);
                _sim.SetSkillBarSlot(Hero, free, skill, item, true);
                Assert.That(_sim.RejectionReasons(), Is.Empty, skill ?? item);
            }
        }
    }
}
