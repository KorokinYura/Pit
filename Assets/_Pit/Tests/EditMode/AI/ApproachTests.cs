using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// The order to walk up to an NPC (ManualOrderKind.Approach). A warrior under manual control stands at the arena's entry
    /// (1.5, 1.5), the guard on (6.5, 1.5); one talks from 1.5 of its body's edge, 1.8 of its middle.
    /// </summary>
    public sealed class ApproachTests
    {
        private const float Near = 1.8f;
        /// <summary>Longer than any walk in the arena.</summary>
        private const int Ticks = 120;
        private const string NoOneToTalkTo = "Only an NPC that gives quests or a passage, in the character's location, can be walked up to.";

        private readonly NpcContent _npcs = new NpcContent();
        private readonly PassageContent _passages = new PassageContent();

        [Test]
        public void Approach_WalksUpAndTalksOnce()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            var guard = _npcs.Find(sim);

            sim.OrderManualApproach(hero, guard);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Approach));
            var talks = Talks(sim, Ticks);

            Assert.That(talks, Is.EqualTo(new[] { (hero, guard) }), "one event for one arrival");
            var last = sim.GetSingleton<LastTalk>();
            Assert.That((last.Number, last.Character, last.Npc), Is.EqualTo((1u, hero, guard)));
            Assert.That(math.distance(sim.LocalPosition(hero), NpcContent.Place), Is.LessThanOrEqualTo(Near + 0.01f));
            AssertDone(sim, hero);
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).IsHoldingPlace, Is.True, "it stays by the NPC");
        }

        [Test]
        public void AlreadyInRange_TalksInTheSameTick()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            var place = new float2(5.5f, 1.5f);
            sim.Teleport(hero, place);

            sim.OrderManualApproach(hero, _npcs.Find(sim));

            Assert.That(sim.Events<TalkedEvent>().Length, Is.EqualTo(1));
            AssertDone(sim, hero);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f), "without a step");
        }

        [Test]
        public void SecondTalk_HasTheNextNumber()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.Teleport(hero, new float2(5.5f, 1.5f));

            sim.OrderManualApproach(hero, _npcs.Find(sim));
            sim.OrderManualApproach(hero, _npcs.Find(sim));

            Assert.That(sim.GetSingleton<LastTalk>().Number, Is.EqualTo(2u));
        }

        /// <summary>The later order is the character's only one, and nobody talks on the way.</summary>
        [Test]
        public void OtherOrder_ReplacesIt([Values(ManualOrderKind.Move, ManualOrderKind.Attack, ManualOrderKind.Follow, ManualOrderKind.None)] ManualOrderKind kind)
        {
            using var sim = new SimTestWorld(_npcs.Create(), enemyDecisions: false);
            var crew = _npcs.Crew(sim, 2);
            var rat = sim.SpawnEnemy("rat", NpcContent.Arena, new float2(1.5f, 8.5f));
            sim.OrderManualApproach(crew[0], _npcs.Find(sim));
            sim.Tick(3);

            switch (kind)
            {
                case ManualOrderKind.Move:
                    sim.OrderManualMove(crew[0], new float2(1.5f, 6.5f));
                    break;
                case ManualOrderKind.Attack:
                    sim.OrderManualAttack(crew[0], rat);
                    break;
                case ManualOrderKind.Follow:
                    sim.OrderManualFollow(crew[0], crew[1]);
                    break;
                default:
                    sim.OrderManualStop(crew[0]);
                    break;
            }

            Assert.That(OrderOf(sim, crew[0]).Kind, Is.EqualTo(kind));
            Assert.That(Talks(sim, Ticks), Is.Empty);
        }

        [Test]
        public void Approach_ReplacesAMove()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.OrderManualMove(hero, new float2(1.5f, 8.5f));

            sim.OrderManualApproach(hero, _npcs.Find(sim));

            Assert.That(Talks(sim, Ticks).Length, Is.EqualTo(1));
        }

        /// <summary>The guard behind a wall two cells away on every side: the character walks to the wall, and the order ends.</summary>
        [Test]
        public void Unreachable_EndsWithoutATalk()
        {
            var content = _npcs.Create();
            var arena = content.Locations.Find(location => location.Key == NpcContent.Arena);
            arena.Npcs.Clear();
            _npcs.Stand(content, NpcContent.Guard, new int2(6, 6));
            arena.BlockedCells.AddRange(
                from x in Enumerable.Range(4, 5)
                from y in Enumerable.Range(4, 5)
                where math.max(math.abs(x - 6), math.abs(y - 6)) == 2
                select new int2(x, y));
            using var sim = new SimTestWorld(content);
            var hero = _npcs.Crew(sim).Single();

            sim.OrderManualApproach(hero, _npcs.Find(sim));

            Assert.That(Talks(sim, Ticks), Is.Empty);
            AssertDone(sim, hero);
            Assert.That(sim.GetSingleton<LastTalk>().Number, Is.Zero);
        }

        /// <summary>Of two approaches of one character in one tick the one to the NPC farther along the map's x stays.</summary>
        [Test]
        public void TwoRequests_ThePlaceDecides([Values(false, true)] bool isReversed)
        {
            var content = _npcs.Create();
            _npcs.Stand(content, NpcContent.Guard, new int2(2, 8));
            using var sim = new SimTestWorld(content);
            var hero = _npcs.Crew(sim).Single();
            var npcs = Npcs(sim);

            foreach (var npc in isReversed ? npcs.Reverse() : npcs)
            {
                sim.Queue(new ManualApproachRequest { Character = hero, Target = npc });
            }

            sim.Tick();

            Assert.That(sim.LocalPosition(OrderOf(sim, hero).Target), Is.EqualTo(NpcContent.Place));
        }

        /// <summary>Whoever was hired first is the one the kept answer names; the quests hear of both.</summary>
        [Test]
        public void TwoArrivalsInOneTick_TwoEvents_TheFirstHiredIsKept([Values(false, true)] bool isReversed)
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var crew = _npcs.Crew(sim, 2);
            var guard = _npcs.Find(sim);
            sim.Teleport(crew[0], new float2(5.5f, 1.5f));
            sim.Teleport(crew[1], new float2(7.5f, 1.5f));

            foreach (var character in isReversed ? crew.Reverse() : crew)
            {
                sim.Queue(new ManualApproachRequest { Character = character, Target = guard });
            }

            sim.Tick();

            Assert.That(sim.Events<TalkedEvent>().Select(talk => talk.Character), Is.EquivalentTo(crew));
            Assert.That(sim.GetSingleton<LastTalk>().Character, Is.EqualTo(crew[0]));
        }

        /// <summary>The unwatched one was hired first and arrives in the same tick: the window's answer is still the watched one's.</summary>
        [Test]
        public void TwoGroupsArriveInOneTick_TheWatchedOneIsKept()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var unwatched = _npcs.Crew(sim).Single();
            var guard = _npcs.Find(sim);
            sim.OrderManualApproach(unwatched, guard);
            Assert.That(OrderOf(sim, unwatched).Kind, Is.EqualTo(ManualOrderKind.Approach), "precondition: on its way");
            sim.Teleport(unwatched, new float2(1.5f, 8.5f));
            var watched = _npcs.Crew(sim, name: "watched").Single();
            sim.Teleport(unwatched, new float2(7.5f, 1.5f));
            sim.Teleport(watched, new float2(5.5f, 1.5f));

            sim.OrderManualApproach(watched, guard);

            Assert.That(sim.Events<TalkedEvent>().Select(talk => talk.Character), Is.EquivalentTo(new[] { unwatched, watched }));
            var last = sim.GetSingleton<LastTalk>();
            Assert.That((last.Number, last.Character), Is.EqualTo((1u, watched)));
        }

        [Test]
        public void NobodyToTalkTo_IsRefused([Values(WrongTarget.GivesNoQuest, WrongTarget.Elsewhere, WrongTarget.Unit, WrongTarget.Nothing)] WrongTarget wrong)
        {
            var content = _npcs.Create();
            _npcs.Stand(content, "soldier", new int2(2, 8));
            content.Locations.Find(location => location.Key == "field").Npcs.Add(new NpcDefinition { Key = "far_guard", Cell = new int2(1, 0), Faces = new float2(1f, 0f) });
            _npcs.AddQuest(content, "far_report", "far_guard");
            using var sim = new SimTestWorld(content);
            var crew = _npcs.Crew(sim, 2);
            var target = wrong switch
            {
                WrongTarget.GivesNoQuest => _npcs.Find(sim, "soldier"),
                WrongTarget.Elsewhere => _npcs.Find(sim, "far_guard"),
                WrongTarget.Unit => crew[1],
                _ => Entity.Null,
            };

            sim.OrderManualApproach(crew[0], target);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { NoOneToTalkTo }));
            Assert.That(OrderOf(sim, crew[0]).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [TestCase(PassageContent.Cellar, LocationRefusals.LocationClosed)]
        [TestCase(PassageContent.Hub, LocationRefusals.HubClosed)]
        public void ClosedPassage_IsRefused(string target, string words)
        {
            using var sim = new SimTestWorld(_passages.Create(), startLocation: NpcContent.Arena);
            var hero = _npcs.Crew(sim).Single();

            sim.OrderManualApproach(hero, _passages.Find(sim, target));

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { words }));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        /// <summary>A key in the stash is one to go in with.</summary>
        [Test]
        public void PassageToADen_WithoutAKey_IsRefused([Values] bool hasKey)
        {
            using var sim = new SimTestWorld(_passages.CreateWithDen());
            var hero = _npcs.Crew(sim).Single();
            if (hasKey)
            {
                sim.Give(sim.Stash, TestContent.DenKey, 1);
            }

            sim.OrderManualApproach(hero, _passages.Find(sim, TestContent.Den));

            Assert.That(sim.RejectionReasons(), Is.EqualTo(hasKey ? new string[0] : new[] { LocationRefusals.NoKey }));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(hasKey ? ManualOrderKind.Approach : ManualOrderKind.None));
            Assert.That(sim.CountOf(sim.Stash, TestContent.DenKey), Is.EqualTo(hasKey ? 1 : 0), "an order takes nothing");
        }

        [Test]
        public void PassageElsewhere_IsRefused()
        {
            using var sim = new SimTestWorld(_passages.Create());
            var hero = _npcs.Crew(sim).Single();

            sim.OrderManualApproach(hero, _passages.Find(sim, PassageContent.Arena));

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { NoOneToTalkTo }));
        }

        /// <summary>Of an NPC and a passage ordered in one tick the passage stays, whichever was sent first.</summary>
        [Test]
        public void NpcAndPassageInOneTick_ThePassageStays([Values(false, true)] bool isReversed)
        {
            // Nearer the map's corner than the guard, so that the place alone would keep the guard.
            var content = _passages.Add(_npcs.Create());
            content.Locations.Find(location => location.Key == NpcContent.Arena).Passages[1].Position = new float2(3.5f, 1.5f);
            using var sim = new SimTestWorld(content);
            var hero = _npcs.Crew(sim).Single();
            var door = _passages.Find(sim, PassageContent.Cellar);
            var targets = new[] { _npcs.Find(sim), door };

            foreach (var target in isReversed ? targets.Reverse() : targets)
            {
                sim.Queue(new ManualApproachRequest { Character = hero, Target = target });
            }

            sim.Tick();

            Assert.That(OrderOf(sim, hero).Target, Is.EqualTo(door));
        }

        [Test]
        public void Autobattle_IsRefused()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.SetControlMode(hero, ControlMode.Auto);

            sim.OrderManualApproach(hero, _npcs.Find(sim));

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Character is not under manual control." }));
        }

        [Test]
        public void SwitchToAutobattle_EndsIt()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.OrderManualApproach(hero, _npcs.Find(sim));
            sim.Tick(3);

            sim.SetControlMode(hero, ControlMode.Auto);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));

            Assert.That(Talks(sim, Ticks), Is.Empty);
        }

        [Test]
        public void Death_EndsIt()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var crew = _npcs.Crew(sim, 2);
            sim.OrderManualApproach(crew[0], _npcs.Find(sim));
            sim.Tick(3);

            sim.RequestDamage(crew[0], 100_000);

            Assert.That(Talks(sim, Ticks), Is.Empty);
        }

        [Test]
        public void Recall_EndsIt()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.OrderManualApproach(hero, _npcs.Find(sim));
            sim.Tick(3);

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            Assert.That(sim.EntityManager.HasComponent<ManualOrder>(hero), Is.False, "it left the arena");
            Assert.That(Talks(sim, Ticks), Is.Empty);
        }

        /// <summary>The player looks at another place meanwhile: the walk goes on and the quests hear of the talk, but the kept answer is the watched group's.</summary>
        [Test]
        public void GroupNoLongerWatched_StillArrives()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.OrderManualApproach(hero, _npcs.Find(sim));
            sim.Observe(Entity.Null);

            Assert.That(Talks(sim, Ticks).Length, Is.EqualTo(1));
            Assert.That(sim.GetSingleton<LastTalk>().Number, Is.Zero);
        }

        private (Entity, Entity)[] Talks(SimTestWorld sim, int ticks)
        {
            return Enumerable.Range(0, ticks).SelectMany(_ =>
            {
                sim.Tick();
                return sim.Events<TalkedEvent>().Select(talk => (talk.Character, talk.Npc));
            }).ToArray();
        }

        private Entity[] Npcs(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(typeof(Npc));
            using var npcs = query.ToEntityArray(Unity.Collections.Allocator.Temp);
            return npcs.ToArray();
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(character);
        }

        private void AssertDone(SimTestWorld sim, Entity character)
        {
            var order = OrderOf(sim, character);
            Assert.That((order.Kind, order.Target, order.Position), Is.EqualTo((ManualOrderKind.None, Entity.Null, float2.zero)));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(character), Is.False);
        }

        public enum WrongTarget
        {
            GivesNoQuest,
            Elsewhere,
            Unit,
            Nothing,
        }
    }
}
