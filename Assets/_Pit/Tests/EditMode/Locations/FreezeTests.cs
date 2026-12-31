using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;

namespace Pit.Tests.Locations
{
    /// <summary>
    /// A location without a group stands still: its enemies, loot and shots wait, its respawn timers run on, and whoever comes
    /// finds it running in the same tick. The field holds a rat, the cellar the rat king, the arena nobody.
    /// </summary>
    public sealed class FreezeTests
    {
        private const string Field = "field";
        private const string Cellar = PassageContent.Cellar;
        private const string Arena = PassageContent.Arena;
        private const int Delay = 20;
        /// <summary>The shipped king's.</summary>
        private const int KingRespawnTicks = 6000;

        private readonly PassageContent _passages = new PassageContent();

        [Test]
        public void NewWorld_StartsFrozen_WithoutEnemies()
        {
            using var sim = NewSim();

            sim.Tick(5);

            Assert.That(new[] { Field, Cellar, Arena }.Select(location => IsFrozen(sim, location)), Has.All.True);
            Assert.That(AllEnemies(sim), Is.Empty, "nobody is made before somebody comes");
        }

        [Test]
        public void FirstEntry_FillsTheZonesInItsTick_AndNoOthers()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");

            sim.SendGroup(group, Field);

            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((false, 1)));
            Assert.That((IsFrozen(sim, Cellar), AllEnemies(sim).Length), Is.EqualTo((true, 1)), "the cellar waits on");
        }

        [Test]
        public void LastGroupGone_FreezesAfterTheDelay_NotBefore()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Field);
            var rat = Enemies(sim, Field).Single();

            sim.Recall(group);
            sim.Tick(Delay - 1);

            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((false, 1)), "a tick before the delay is over");

            sim.Tick();

            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((true, 0)));
            Assert.That(AllEnemies(sim), Is.EqualTo(new[] { rat }), "it waits, it isn't gone");
        }

        [Test]
        public void GroupBackBeforeTheDelay_CountsAnewWhenItLeaves()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Field);
            sim.Recall(group);
            sim.Tick(Delay - 5);
            sim.SendGroup(group, Field);
            sim.Tick(Delay);
            Assert.That(IsFrozen(sim, Field), Is.False, "a group is there");

            sim.Recall(group);
            sim.Tick(Delay - 1);

            Assert.That(IsFrozen(sim, Field), Is.False);
            sim.Tick();
            Assert.That(IsFrozen(sim, Field), Is.True);
        }

        [Test]
        public void OneOfTwoGroupsGone_StaysAwake()
        {
            using var sim = NewSim();
            var first = NewGroup(sim, "a");
            var second = NewGroup(sim, "b");
            sim.SendGroup(first, Field);
            sim.SendGroup(second, Field);

            sim.Recall(first);
            sim.Tick(2 * Delay);

            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((false, 1)));
        }

        [Test]
        public void TwoFreezeInOneTick_AThirdStaysAwake()
        {
            using var sim = NewSim();
            var groups = new[] { NewGroup(sim, "a"), NewGroup(sim, "b"), NewGroup(sim, "c") };
            sim.SendGroup(groups[0], Field);
            sim.SendGroup(groups[1], Cellar);
            sim.SendGroup(groups[2], Arena);
            var guard = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 8.5f));

            sim.Queue(new RecallGroupRequest { Group = groups[0] });
            sim.Queue(new RecallGroupRequest { Group = groups[1] });
            sim.Tick(Delay);
            Assert.That((IsFrozen(sim, Field), IsFrozen(sim, Cellar)), Is.EqualTo((false, false)), "precondition");
            sim.Tick();

            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((true, 0)));
            Assert.That((IsFrozen(sim, Cellar), Enemies(sim, Cellar).Length), Is.EqualTo((true, 0)));
            Assert.That(IsFrozen(sim, Arena), Is.False);
            Assert.That(Enemies(sim, Arena), Is.EqualTo(new[] { guard }));

            // And one thaws while the other waits on.
            sim.SendGroup(groups[1], Cellar);

            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((true, 0)));
            Assert.That((IsFrozen(sim, Cellar), Enemies(sim, Cellar).Length), Is.EqualTo((false, 1)));
        }

        [Test]
        public void GroupSentBack_FindsTheSameEnemiesInItsFirstTick()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Field);
            var rat = Enemies(sim, Field).Single();
            LetFreeze(sim, group, Field);

            sim.SendGroup(group, Field);

            Assert.That(IsFrozen(sim, Field), Is.False);
            Assert.That(Enemies(sim, Field), Is.EqualTo(new[] { rat }));
            Assert.That(IsInPhysicsWorld(sim, rat), Is.True, "in the physics step of that tick too");
        }

        [Test]
        public void GroupThroughAPassage_FindsItRunningInItsFirstTick()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Arena);
            Assert.That(IsFrozen(sim, Cellar), Is.True, "precondition");

            sim.Queue(new UsePassageRequest { Group = group, Passage = _passages.Find(sim, Cellar) });
            sim.Tick();

            Assert.That(LocationOf(sim, group), Is.EqualTo(sim.GetLocation(Cellar)), "precondition: it went");
            Assert.That((IsFrozen(sim, Cellar), Enemies(sim, Cellar).Length), Is.EqualTo((false, 1)));
        }

        /// <summary>A save restores the clock too, far past the tick the new world froze its locations in.</summary>
        [Test]
        public void GroupLoaded_FindsItRunningInItsFirstTick()
        {
            SaveGame save;
            using (var original = NewSim())
            {
                original.SendGroup(NewGroup(original, "a"), Field);
                original.Tick(500);
                save = new SaveWriter().Write(original.World);
            }

            using var sim = NewSim();
            new SaveLoader().Load(sim.World, save);
            var group = sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter("a")).Group;
            sim.Tick();
            Assert.That((LocationOf(sim, group), IsFrozen(sim, Field)), Is.EqualTo((Entity.Null, true)), "precondition: it is sent in the next tick");
            sim.Tick();

            Assert.That(LocationOf(sim, group), Is.EqualTo(sim.GetLocation(Field)), "precondition");
            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((false, 1)));
            Assert.That(IsFrozen(sim, Cellar), Is.True);
        }

        [Test]
        public void KingKilled_HisTimeRunsOn_HeStandsThereAtTheEntry()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Cellar);
            Kill(sim, Enemies(sim, Cellar).Single());
            LetFreeze(sim, group, Cellar);

            sim.Tick(KingRespawnTicks);
            Assert.That(AllEnemies(sim), Is.Empty, "nobody is made in a frozen location");
            sim.SendGroup(group, Cellar);

            Assert.That(Enemies(sim, Cellar).Length, Is.EqualTo(1));
        }

        [Test]
        public void KingKilled_BackTooEarly_HeComesInHisOwnTime()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Cellar);
            Kill(sim, Enemies(sim, Cellar).Single());
            uint due = sim.CurrentTick + KingRespawnTicks;
            LetFreeze(sim, group, Cellar);
            sim.Tick(KingRespawnTicks / 2);

            sim.SendGroup(group, Cellar);
            sim.Tick((int)(due - sim.CurrentTick) - 1);

            Assert.That(Enemies(sim, Cellar), Is.Empty, "a tick before");
            sim.Tick();
            Assert.That(Enemies(sim, Cellar).Length, Is.EqualTo(1));
        }

        [Test]
        public void WoundedAndPoisoned_StaysSo_AndThePoisonGoesOn()
        {
            using var sim = NewSim();
            var entities = sim.EntityManager;
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Cellar);
            var king = Enemies(sim, Cellar).Single();
            sim.RequestDamage(king, 40);
            entities.GetBuffer<ActiveEffect>(king).Add(new ActiveEffect { EffectId = new ContentId("poison"), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), RemainingTicks = 200 });
            LetFreeze(sim, group, Cellar);
            int health = entities.HealthInHundredths(king);
            int remaining = entities.GetBuffer<ActiveEffect>(king)[0].RemainingTicks;
            Assert.That((health < PointReads.Hundredths(80), remaining), Is.EqualTo((true, 200 - Delay)), "precondition: it bled until the location froze");

            sim.Tick(500);

            Assert.That((entities.HealthInHundredths(king), entities.GetBuffer<ActiveEffect>(king)[0].RemainingTicks), Is.EqualTo((health, remaining)));

            sim.SendGroup(group, Cellar);
            sim.Tick(19);

            Assert.That(entities.GetBuffer<ActiveEffect>(king)[0].RemainingTicks, Is.EqualTo(remaining - 20));
            Assert.That(entities.HealthInHundredths(king), Is.EqualTo(health - 2 * PointReads.Hundredths(3)), "two seconds of it");
        }

        [Test]
        public void Loot_WaitsWithTheLocation_AndLiesAsLongAsItHadLeft()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Arena);
            var tail = sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 8.5f));
            LetFreeze(sim, group, Arena);
            int left = (int)(sim.EntityManager.GetComponentData<GroundItem>(tail).DespawnTick - sim.CurrentTick);

            sim.Tick(5 * left);
            Assert.That(sim.EntityManager.Exists(tail), Is.True, "nothing despawns in a frozen location");
            sim.SendGroup(group, Arena);

            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.EqualTo(1), "it lies there again");
            // The tick of the entry is the first one that counts again.
            sim.Tick(left - 1);
            Assert.That(sim.EntityManager.Exists(tail), Is.True, "a tick before");
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(tail), Is.False);
        }

        [Test]
        public void Projectile_WaitsWithTheLocation()
        {
            using var sim = NewSim();
            var entities = sim.EntityManager;
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Arena);
            sim.Recall(group);
            sim.Tick(Delay - 1);
            // One still in the air when the location freezes; with no system to land it.
            var shot = entities.CreateEntity(typeof(Projectile), typeof(LocationId));
            entities.SetSharedComponent(shot, new LocationId { Index = IndexOf(sim, Arena) });
            sim.DisableSystem<ProjectileFlightSystem>();

            sim.Tick();
            Assert.That((IsFrozen(sim, Arena), entities.HasComponent<Disabled>(shot)), Is.EqualTo((true, true)));

            sim.SendGroup(group, Arena);
            Assert.That(entities.HasComponent<Disabled>(shot), Is.False);
        }

        /// <summary>The dead wait for their Rejoin in a location that runs on.</summary>
        [Test]
        public void WipedOutGroup_Unwatched_KeepsItsLocationAwake_AndRejoins()
        {
            using var sim = NewSim();
            var fallen = NewGroup(sim, "a");
            var other = NewGroup(sim, "b");
            sim.SendGroup(fallen, Cellar);
            sim.SendGroup(other, Field);
            sim.Observe(other);
            var hero = sim.FindCharacter("a");
            Kill(sim, hero);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: wiped out");

            sim.Tick(3 * Delay);

            Assert.That((IsFrozen(sim, Cellar), Enemies(sim, Cellar).Length), Is.EqualTo((false, 1)));
            sim.Rejoin(fallen);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(hero).Index, Is.EqualTo(IndexOf(sim, Cellar)));
        }

        [Test]
        public void FrozenLocation_HasNoEnemyInThePhysicsWorld_AndAllItsWalls()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Field);
            var rat = Enemies(sim, Field).Single();
            Assert.That(IsInPhysicsWorld(sim, rat), Is.True, "precondition");
            int walls = sim.GetSingleton<PhysicsWorldSingleton>().NumStaticBodies;

            LetFreeze(sim, group, Field);

            Assert.That(IsInPhysicsWorld(sim, rat), Is.False);
            var world = sim.GetSingleton<PhysicsWorldSingleton>();
            Assert.That((world.NumDynamicBodies, world.NumStaticBodies), Is.EqualTo((0, walls)));
        }

        /// <summary>Hundreds of walls stand in a shipped location: their tree is built once.</summary>
        [Test]
        public void FreezeAndThaw_LeaveTheTreeOfTheWalls()
        {
            using var sim = NewSim();
            Assert.That(HasRebuiltWalls(sim), Is.True, "precondition: the world's first tick makes them");
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Field);

            LetFreeze(sim, group, Field);
            Assert.That(HasRebuiltWalls(sim), Is.False, "the tick of the freeze");

            sim.SendGroup(group, Field);
            Assert.That((IsFrozen(sim, Field), HasRebuiltWalls(sim)), Is.EqualTo((false, false)), "the tick of the thaw");
        }

        [Test]
        public void SameSeed_SameState_ThroughAFreezeAndAThaw()
        {
            var first = Play(1);

            Assert.That(Play(1), Is.EqualTo(first));
            Assert.That(Play(2), Is.Not.EqualTo(first), "the hash tells runs apart");
        }

        /// <summary>A tick in which nobody comes, leaves or freezes writes nothing, so nothing that asks for changes finds any.</summary>
        [Test]
        public void QuietTick_WritesNothing()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(NewGroup(sim, "b"), Field);
            sim.SendGroup(group, Cellar);
            sim.Recall(group);
            sim.Tick();
            var before = Versions(sim);

            // The cellar on its way to freezing, the field held, the arena frozen.
            sim.Tick(Delay - 2);

            Assert.That(Versions(sim), Is.EqualTo(before));
            sim.Tick(2);
            Assert.That(IsFrozen(sim, Cellar), Is.True, "precondition: it was on its way");
            Assert.That(Versions(sim), Is.Not.EqualTo(before), "a freeze is seen");
        }

        [Test]
        public void DelayOfZero_NothingEverFreezes()
        {
            using var sim = new SimTestWorld(Content(), decisions: false, ticks: 1);
            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length, Enemies(sim, Cellar).Length), Is.EqualTo((false, 1, 1)), "nor starts frozen");
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Field);

            sim.Recall(group);
            sim.Tick(400);

            Assert.That((IsFrozen(sim, Field), Enemies(sim, Field).Length), Is.EqualTo((false, 1)));
        }

        /// <summary>The config is baked anew in a running world, in the editor: nobody may be left waiting for a freeze that is off.</summary>
        [Test]
        public void DelaySetToZero_ThawsWhatIsFrozen()
        {
            using var sim = NewSim();
            var group = NewGroup(sim, "a");
            sim.SendGroup(group, Field);
            var rat = Enemies(sim, Field).Single();
            LetFreeze(sim, group, Field);
            var config = sim.GetSingleton<SimConfig>();
            config.FreezeDelayTicks = 0;
            sim.SetSingleton(config);

            sim.Tick();

            Assert.That((IsFrozen(sim, Field), IsFrozen(sim, Cellar)), Is.EqualTo((false, false)));
            Assert.That(Enemies(sim, Field), Is.EqualTo(new[] { rat }));
            sim.Tick(2 * Delay);
            Assert.That(IsFrozen(sim, Field), Is.False, "nothing freezes any more");
        }

        /// <summary>The enemies fight here: who was led out, wounded or on its way when the location froze goes on from there.</summary>
        private List<ulong> Play(uint seed)
        {
            using var sim = new SimTestWorld(Content(), seed, ticks: 1, freezeDelayTicks: Delay);
            var group = NewGroup(sim, "a", "b");
            var hashes = new List<ulong>();
            foreach (string location in new[] { Field, Cellar, Field })
            {
                sim.SendGroup(group, location);
                sim.Tick(150);
                hashes.Add(new SimStateHasher().Hash(sim));
                LetFreeze(sim, group, location);
                hashes.Add(new SimStateHasher().Hash(sim));
                sim.Tick(30);
                hashes.Add(new SimStateHasher().Hash(sim));
            }

            return hashes;
        }

        private SimTestWorld NewSim()
        {
            return new SimTestWorld(Content(), decisions: false, ticks: 1, freezeDelayTicks: Delay);
        }

        private ContentDefinitions Content()
        {
            var content = _passages.Create();
            content.Locations.Find(location => location.Key == Cellar).SpawnZones.Single().RespawnTicks = KingRespawnTicks;
            return content;
        }

        private Entity NewGroup(SimTestWorld sim, params string[] names)
        {
            return sim.CreateGroup(names.Select(name => sim.Hire(name, "warrior")).ToArray());
        }

        /// <summary>Recalls the group and lets the delay pass; the last tick is the one the location freezes in.</summary>
        private void LetFreeze(SimTestWorld sim, Entity group, string location)
        {
            sim.Recall(group);
            sim.Tick(Delay);
            Assert.That(IsFrozen(sim, location), Is.True, $"{location} froze");
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 100_000);
            sim.Tick();
        }

        private bool IsFrozen(SimTestWorld sim, string location)
        {
            return sim.EntityManager.IsComponentEnabled<Frozen>(sim.GetLocation(location));
        }

        private int IndexOf(SimTestWorld sim, string location)
        {
            return sim.EntityManager.GetComponentData<Location>(sim.GetLocation(location)).Index;
        }

        private Entity LocationOf(SimTestWorld sim, Entity group)
        {
            return sim.EntityManager.GetComponentData<Group>(group).Location;
        }

        /// <summary>The enemies there that the simulation's queries see.</summary>
        private Entity[] Enemies(SimTestWorld sim, string location)
        {
            using var query = sim.EntityManager.CreateEntityQuery(typeof(EnemyUnit), typeof(LocationId));
            query.SetSharedComponentFilter(new LocationId { Index = IndexOf(sim, location) });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray();
        }

        /// <summary>Those of every location, the frozen ones' too.</summary>
        private Entity[] AllEnemies(SimTestWorld sim)
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<EnemyUnit>().WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build(sim.EntityManager);
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray();
        }

        private bool IsInPhysicsWorld(SimTestWorld sim, Entity unit)
        {
            return sim.GetSingleton<PhysicsWorldSingleton>().Bodies.ToArray().Any(body => body.Entity == unit);
        }

        /// <summary>Whether the last tick built the tree of the walls anew.</summary>
        private bool HasRebuiltWalls(SimTestWorld sim)
        {
            return sim.EntityManager.GetComponentData<BuildPhysicsWorldData>(sim.World.GetExistingSystem<BuildPhysicsWorld>()).HaveStaticBodiesChanged.Value != 0;
        }

        /// <summary>What a write to any location's rest or a change of who is enabled would move.</summary>
        private uint[] Versions(SimTestWorld sim)
        {
            var rest = sim.EntityManager.GetComponentTypeHandle<LocationRest>(true);
            var frozen = sim.EntityManager.GetComponentTypeHandle<Frozen>(true);
            var versions = new List<uint> { (uint)sim.EntityManager.GetComponentOrderVersion<EnemyUnit>() };
            foreach (string location in new[] { Field, Cellar, Arena })
            {
                var chunk = sim.EntityManager.GetChunk(sim.GetLocation(location));
                versions.Add(chunk.GetChangeVersion(ref rest));
                versions.Add(chunk.GetChangeVersion(ref frozen));
            }

            return versions.ToArray();
        }
    }
}
