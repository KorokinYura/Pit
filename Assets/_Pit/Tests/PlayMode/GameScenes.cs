using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Discovery;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.UI.BottomBar;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;
using PhysicsVelocity = Unity.Physics.PhysicsVelocity;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The real game in play mode: loads Main.unity additively (the test runner's own scene stays; the DevTools bootstrap
    /// loads its scene beside it), waits (real time, bounded) for the simulation and the DevTools scope, and gives their
    /// world and container. Also reads the world as the tests need it, switches the AI, and renders the main camera into a
    /// picture.
    /// </summary>
    public sealed class GameScenes
    {
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string PrewarmMarker = "Pit.HitPrewarm.Start";
        private const float LoadSeconds = 10f;
        private const float RecallSeconds = 30f;
        private const float EntrySeconds = 30f;
        private const float EntryTimeScale = 4f;
        private const float MeadowSeconds = 20f;
        private const float TickSeconds = 5f;
        private const float FadeSeconds = 5f;

        private DevToolsLifetimeScope? _scope;

        public World World => World.DefaultGameObjectInjectionWorld;

        /// <summary>The DevTools scope's container, which resolves the game's presentation and tools; after <see cref="Load"/>.</summary>
        public IObjectResolver Container => _scope != null ? _scope.Container : throw new InvalidOperationException("Load the scenes first.");

        /// <summary>
        /// Whether the game was started with a scratch save directory (tools/run-editmode-tests.ps1 passes -pitSaveDir).
        /// Without it the game would load and then overwrite the user's own play save (in the editor the project's
        /// EditorSave/ folder, in a build persistentDataPath): check before anything is loaded.
        /// </summary>
        public bool UsesScratchSave()
        {
            return new SaveLocation().ChooseDirectory(Environment.GetCommandLineArgs(), string.Empty).Length > 0;
        }

        /// <summary>
        /// Whether this is a built player (tools/run-player-speed.ps1), whose camera draws to the window in every frame, and
        /// not play mode in a batchmode editor, where only a test draws.
        /// </summary>
        public bool DrawsToWindow => !Application.isEditor;

        /// <summary>
        /// For a set of frames measured in a player, whose window has one size: ignores the test unless the player was
        /// started for this size (-screen-width and -screen-height), and fails it when the window came out another.
        /// </summary>
        public void RequireWindow(int width, int height)
        {
            var commandLine = new CommandLine(Environment.GetCommandLineArgs());
            if (commandLine.ValueAfter("-screen-width") != Argument(width) || commandLine.ValueAfter("-screen-height") != Argument(height))
            {
                Assert.Ignore($"This player was not started for {width}x{height}: run it with tools/run-player-speed.ps1 -Width {width} -Height {height}.");
            }

            Assert.That((Screen.width, Screen.height), Is.EqualTo((width, height)), "the window has the size it was started for (a window larger than the screen is cut)");
        }

        /// <summary>
        /// Loads the scenes on slot 1, without the menu, or keeps them when an earlier test of the run loaded them: play mode,
        /// and so the world, lasts the whole run.
        /// </summary>
        public IEnumerator Load()
        {
            using var prewarm = new FirstMarkerRun(PrewarmMarker);
            if (!SceneManager.GetSceneByPath(MainScenePath).isLoaded)
            {
                yield return SceneManager.LoadSceneAsync(MainScenePath, LoadSceneMode.Additive);
            }

            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(MainScenePath));
            // Owned by the world and disposed with it.
            var simConfig = World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            float deadline = Time.realtimeSinceStartup + LoadSeconds;
            _scope = FindScope();
            while ((simConfig.IsEmpty || _scope == null) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                _scope = FindScope();
            }

            Assert.That(simConfig.IsEmpty, Is.False, $"the simulation subscene was not loaded within {LoadSeconds} s");
            Assert.That(_scope, Is.Not.Null, $"the DevTools scope was not built within {LoadSeconds} s");
            if (prewarm.Ms is { } ms)
            {
                TestContext.WriteLine($"[Perf] {PrewarmMarker} {ms:F2} ms, once, while the scenes loaded");
                ExpectWarmUpWarning();
            }
        }

        /// <summary>
        /// The hits' pipelines are recorded in the player, and the editor warms them up too, so that its frames have what the player's
        /// have; Unity warns of it once, in the test that loaded the scenes. Expected there, whichever test it is, so that a test
        /// that wants no unexpected message (<see cref="LogAssert.NoUnexpectedReceived"/>) may run first. Any other platform
        /// warning, and this one in a player, is still unexpected. If a Unity update rewords or drops the warning, this goes with it.
        /// </summary>
        private void ExpectWarmUpWarning()
        {
            var pipelines = Container.Resolve<PresentationConfig>().HitPipelines;
            if (pipelines != null && pipelines.graphicsDeviceType == SystemInfo.graphicsDeviceType && pipelines.runtimePlatform != Application.platform)
            {
                // The message is there already: the expected ones are looked for among all of the test's.
                LogAssert.Expect(LogType.Warning, new Regex("^WarmUp may be inaccurate due to RuntimePlatform mismatch"));
            }
        }

        /// <summary>
        /// Puts the game in the state every fixture starts from: a group in the field, watched, with a living member and every
        /// member switched to Auto, every location open. Play mode lasts the whole run, so an earlier fixture may have left its
        /// group wiped out in the field (a dead group lies there until Recall) or where a new game begins, its character waiting
        /// for the player's orders: then it is recalled first, as a player's click would send it (the command sender from the
        /// container), and Quick start sends it again, whole. An earlier fixture's Esc with nothing else to take it opened the
        /// settings window, which stays over the screen's middle: it is closed. Every wait is bounded in real time; the time
        /// scale is put back after. After <see cref="Load"/>.
        /// </summary>
        public IEnumerator StartFresh()
        {
            var container = Container;
            var watched = container.Resolve<WatchedLocation>();
            var windows = container.Resolve<WindowStack>();
            windows.Close(WindowId.Settings);

            float previousScale = Time.timeScale;
            Time.timeScale = EntryTimeScale;
            try
            {
                var locations = container.Resolve<SendableLocations>();
                if (watched.IsLocation && !locations.AreAllOpen)
                {
                    // Before a recall: the hub of a new game is closed.
                    container.Resolve<IDevCommandSender>().CompleteTraining();
                    float openDeadline = Time.realtimeSinceStartup + TickSeconds;
                    while (!locations.AreAllOpen && Time.realtimeSinceStartup < openDeadline)
                    {
                        yield return null;
                    }

                    Assert.That(locations.AreAllOpen, Is.True, $"every location was opened within {TickSeconds} s");
                }

                if (watched.IsLocation && (watched.Id != locations.All[0].Id || !HasLivingMember(watched.Group)))
                {
                    container.Resolve<ISimCommandSender>().RecallGroup(watched.Group);
                    float recallDeadline = Time.realtimeSinceStartup + RecallSeconds;
                    while (watched.IsLocation && Time.realtimeSinceStartup < recallDeadline)
                    {
                        yield return null;
                    }

                    Assert.That(watched.IsLocation, Is.False, $"the group was recalled to the hub within {RecallSeconds} s");
                }

                var quickStart = container.Resolve<QuickStart>();
                quickStart.Start();
                float deadline = Time.realtimeSinceStartup + EntrySeconds;
                // Until Quick start is done too: a watch it has yet to send would move a test's later watch away.
                while ((!watched.IsLocation || quickStart.IsRunning) && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = previousScale;
            }

            Assert.That(watched.IsLocation, Is.True, $"Quick start got the hero into the field within {EntrySeconds} s");
            Assert.That(HasLivingMember(watched.Group), Is.True, "the hero in the field is alive");
            foreach (var member in World.EntityManager.GetBuffer<GroupMemberEntry>(watched.Group, true).ToNativeArray(Allocator.Temp))
            {
                if (!IsAuto(member.Character))
                {
                    container.Resolve<ISimCommandSender>().SetControlMode(member.Character, ControlMode.Auto);
                }
            }

            yield return NextTick();
            Assert.That(AreAllAuto(watched.Group), Is.True, "every member was switched to Auto within a tick");
            yield return FadeEnd();
        }

        /// <summary>
        /// Until the fade into the place watched now is over: its map is drawn, and nothing lies over the field. A frame first: a
        /// switch of the last tick starts its fade only when that frame is drawn.
        /// </summary>
        public IEnumerator FadeEnd()
        {
            var fade = Container.Resolve<SwitchFade>();
            yield return null;
            float deadline = Time.realtimeSinceStartup + FadeSeconds;
            while (fade.IsRunning && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(fade.IsRunning, Is.False, $"the fade ended within {FadeSeconds} s");
        }

        /// <summary>
        /// Lets frames pass until the grass near the camera, which must stand still, is built (<see cref="MeadowStrips"/>): it is
        /// built a little a frame, for some seconds after a map is entered, and would be in the frames measured next.
        /// </summary>
        public IEnumerator SettleMeadows()
        {
            var meadows = Container.Resolve<MeadowStrips>();
            float deadline = Time.realtimeSinceStartup + MeadowSeconds;
            do
            {
                yield return null;
            }
            while (!meadows.IsSettled && Time.realtimeSinceStartup < deadline);
            Assert.That(meadows.IsSettled, Is.True, $"the grass near the camera was built within {MeadowSeconds} s");
        }

        /// <summary>
        /// Lets the simulation tick, a paused game too, and draws it: the screen shows what a test wrote straight into the
        /// world only from the next tick on (RosterReader skips the frames without one).
        /// </summary>
        public IEnumerator NextTick()
        {
            float previousScale = Time.timeScale;
            // Owned by the world and disposed with it.
            var clock = World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            uint tick = clock.GetSingleton<SimClock>().Tick;
            float deadline = Time.realtimeSinceStartup + TickSeconds;
            Time.timeScale = 1f;
            try
            {
                while (clock.GetSingleton<SimClock>().Tick == tick && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = previousScale;
            }

            Assert.That(clock.GetSingleton<SimClock>().Tick, Is.Not.EqualTo(tick), $"the simulation ticked within {TickSeconds} s");
        }

        /// <summary>
        /// The bottom bar is on the canvas and shows the selected character's first page, each slot with the icon of what
        /// is in it, the lights of its looped slots and of autobattle running.
        /// </summary>
        public void AssertBarShown()
        {
            var bar = Object.FindAnyObjectByType<BottomBarView>();
            Assert.That(bar, Is.Not.Null, "the bottom bar is on the canvas");
            var selected = Container.Resolve<Selection>().Selected;
            Assert.That(World.EntityManager.Exists(selected), Is.True, "a character is selected");
            var assets = Container.Resolve<ContentAssetIndex>();
            var skillBar = World.EntityManager.GetBuffer<SkillBarSlot>(selected, true);
            Assert.That(skillBar.Length, Is.GreaterThanOrEqualTo(bar.Slots.Count));
            Assert.That(bar.Slots, Is.Not.Empty);
            bool isAnyFilled = false;
            for (int i = 0; i < bar.Slots.Count; i++)
            {
                var icon = skillBar[i].ItemId.IsNone ? assets.SkillIcon(skillBar[i].SkillId) : assets.ItemIcon(skillBar[i].ItemId);
                isAnyFilled |= icon != null;
                Assert.That(bar.Slots[i].Icon.enabled, Is.EqualTo(icon != null), $"slot {i}");
                if (icon != null)
                {
                    Assert.That(bar.Slots[i].Icon.sprite, Is.SameAs(icon), $"slot {i}");
                }
            }

            Assert.That(isAnyFilled, Is.True, "the hero's starting skills are on the bar");
            Assert.That(bar.Slots.Any(slot => slot.HasLight), Is.True, "a looped slot's light");
            Assert.That(bar.Switch.HasLight, Is.True, "the autobattle switch's light");
        }

        /// <summary>
        /// Gives a group's living members their full health, as a setup step between measurements: a lone hero that fights on
        /// for a whole fixture, and on into the next one, may die in it.
        /// </summary>
        /// <param name="belowPercent">Only those with less than this share of it.</param>
        public void RestoreHealth(Entity group, int belowPercent = 100)
        {
            var entityManager = World.EntityManager;
            var members = entityManager.GetBuffer<GroupMemberEntry>(group, true);
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (entityManager.IsComponentEnabled<Fallen>(member))
                {
                    continue;
                }

                int full = entityManager.GetComponentData<FinalStats>(member).Value.MaxHp;
                if ((long)entityManager.GetComponentData<Health>(member).Current * 100 < (long)full * belowPercent)
                {
                    entityManager.SetComponentData(member, new Health { Current = full });
                }
            }
        }

        /// <summary>Whether every member of a group, fallen ones too, is under the AI's control.</summary>
        private bool AreAllAuto(Entity group)
        {
            var members = World.EntityManager.GetBuffer<GroupMemberEntry>(group, true);
            for (int i = 0; i < members.Length; i++)
            {
                if (!IsAuto(members[i].Character))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsAuto(Entity character)
        {
            return World.EntityManager.GetComponentData<Control>(character).Mode == ControlMode.Auto;
        }

        /// <summary>Whether a group has a member that is not fallen.</summary>
        public bool HasLivingMember(Entity group)
        {
            var entityManager = World.EntityManager;
            if (!entityManager.Exists(group) || !entityManager.HasBuffer<GroupMemberEntry>(group))
            {
                return false;
            }

            var members = entityManager.GetBuffer<GroupMemberEntry>(group, true);
            for (int i = 0; i < members.Length; i++)
            {
                if (!entityManager.IsComponentEnabled<Fallen>(members[i].Character))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The living units of a location, by the one definition of a living unit (LivingUnits: Team and Dead present,
        /// Dead disabled, in the location).
        /// </summary>
        public Entity[] Living(int locationIndex)
        {
            using var query = World.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Team>(), ComponentType.ReadOnly<LocationId>() },
                Disabled = new[] { ComponentType.ReadOnly<Dead>() },
            });
            query.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            using var units = query.ToEntityArray(Allocator.Temp);
            return units.ToArray();
        }

        /// <summary>Turns the characters' and enemies' decisions on or off; play mode keeps the world for the whole run, so turn them back on.</summary>
        public void SetDecisions(bool isOn)
        {
            World.Unmanaged.ResolveSystemStateRef(World.GetExistingSystem<CharacterDecisionSystem>()).Enabled = isOn;
            SetEnemyDecisions(isOn);
        }

        /// <summary>Turns only the enemies' decisions on or off, as <see cref="SetDecisions"/>.</summary>
        public void SetEnemyDecisions(bool isOn)
        {
            World.Unmanaged.ResolveSystemStateRef(World.GetExistingSystem<EnemyDecisionSystem>()).Enabled = isOn;
        }

        /// <summary>
        /// Has every enemy attack first, in the content of the running game, for a test whose fight nobody has to start: by
        /// themselves the shipped animals are calm. The caller invokes what it returns, which puts their temperaments back: play
        /// mode keeps the world for the whole run.
        /// </summary>
        public Action MakeEnemiesAggressive()
        {
            // Owned by the world and disposed with it.
            var query = World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var enemies = ref query.GetSingleton<ContentDatabase>().Blob.Value.Enemies;
            var before = new Temperament[enemies.Length];
            for (int i = 0; i < before.Length; i++)
            {
                before[i] = enemies[i].Temperament;
                enemies[i].Temperament = Temperament.Aggressive;
            }

            return () =>
            {
                ref var changed = ref query.GetSingleton<ContentDatabase>().Blob.Value.Enemies;
                for (int i = 0; i < before.Length; i++)
                {
                    changed[i].Temperament = before[i];
                }
            };
        }

        /// <summary>
        /// Writes what the player has met and found straight into the world, as a setup step. The caller invokes what it returns,
        /// which puts back what was there.
        /// </summary>
        public Action WriteDiscoveries(MetEnemy[] met, FoundDrop[] drops, FoundItem[] items)
        {
            var entityManager = World.EntityManager;
            entityManager.CompleteAllTrackedJobs();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Discoveries>());
            var lists = query.GetSingletonEntity();
            var metBefore = entityManager.GetBuffer<MetEnemy>(lists, true).AsNativeArray().ToArray();
            var dropsBefore = entityManager.GetBuffer<FoundDrop>(lists, true).AsNativeArray().ToArray();
            var itemsBefore = entityManager.GetBuffer<FoundItem>(lists, true).AsNativeArray().ToArray();
            entityManager.GetBuffer<MetEnemy>(lists).CopyFrom(met);
            entityManager.GetBuffer<FoundDrop>(lists).CopyFrom(drops);
            entityManager.GetBuffer<FoundItem>(lists).CopyFrom(items);
            return () => WriteDiscoveries(metBefore, dropsBefore, itemsBefore);
        }

        /// <summary>Whether a living enemy of the location goes for somebody in the newest tick (EnemyTarget): without one nobody fights there.</summary>
        public bool HasEnemyWithATarget(int locationIndex)
        {
            using var enemies = new EntityQueryBuilder(Allocator.Temp).WithAll<EnemyTarget, LocationId>().WithDisabled<Dead>().Build(World.EntityManager);
            enemies.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            using var targets = enemies.ToComponentDataArray<EnemyTarget>(Allocator.Temp);
            foreach (var target in targets)
            {
                if (target.Value != Entity.Null)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A setup shortcut, as the simulation's own spawns are made: one enemy of the kind at that index of the content, at a
        /// world position of the location, tied to no spawn slot. The caller destroys it.
        /// </summary>
        public Entity SpawnEnemy(int kind, int locationIndex, float2 position)
        {
            var entityManager = World.EntityManager;
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            using var allocatorQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            using var libraryQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<ColliderLibraryEntry>());
            using var rules = entityManager.CreateEntityQuery(ComponentType.ReadOnly<StatRules>());
            ref var enemy = ref contentQuery.GetSingleton<ContentDatabase>().Blob.Value.Enemies[kind];
            var colliders = new ColliderLibraryEditor(entityManager.GetBuffer<ColliderLibraryEntry>(libraryQuery.GetSingletonEntity()));
            ulong persistentId = allocatorQuery.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            new UnitFactory(commands).CreateEnemy(ref enemy, rules.GetSingleton<StatRules>(), locationIndex, -1, position, persistentId, colliders.GetUnitSphere(enemy.BodyRadius, TeamKind.Enemies, passesUnits: enemy.IsDummy));
            commands.Playback(entityManager);
            return Living(locationIndex).Single(unit => entityManager.GetComponentData<PersistentId>(unit).Value == persistentId);
        }

        /// <summary>As <see cref="SpawnEnemy"/>, with so much health that no blow kills it.</summary>
        public Entity SpawnSturdyEnemy(int kind, int locationIndex, float2 position)
        {
            var enemy = SpawnEnemy(kind, locationIndex, position);
            MakeSturdy(enemy);
            return enemy;
        }

        /// <summary>A setup shortcut: so much health that no blow kills this enemy.</summary>
        public void MakeSturdy(Entity enemy)
        {
            const int MaxHp = 1_000_000;
            // The maximum too: the first calculation of its stats cuts the health to it.
            var stats = World.EntityManager.GetComponentData<BaseStats>(enemy);
            stats.Value.MaxHp = MaxHp;
            World.EntityManager.SetComponentData(enemy, stats);
            World.EntityManager.SetComponentData(enemy, new Health { Current = MaxHp * StatRules.Point });
        }

        /// <summary>
        /// Gives a group's members so much health that no fight kills them, from the next tick on; a level gained meanwhile keeps
        /// it. The caller invokes what it returns, which takes it away again: play mode keeps the world for the whole run.
        /// </summary>
        public Action MakeGroupSturdy(Entity group)
        {
            const int BonusHp = 1_000_000;
            var source = new ContentId("sturdy_in_a_test");
            var entityManager = World.EntityManager;
            var members = new List<Entity>();
            foreach (var entry in entityManager.GetBuffer<GroupMemberEntry>(group, true))
            {
                members.Add(entry.Character);
            }

            foreach (var member in members)
            {
                entityManager.GetBuffer<StatModifier>(member).Add(new StatModifier { Stat = StatType.MaxHp, Flat = BonusHp, SourceEffectId = source });
                entityManager.SetComponentEnabled<StatsDirty>(member, true);
            }

            return () =>
            {
                foreach (var member in members)
                {
                    new StatModifierEditor(entityManager.GetBuffer<StatModifier>(member)).RemoveModifiersOf(source);
                    entityManager.SetComponentEnabled<StatsDirty>(member, true);
                }
            };
        }

        /// <summary>
        /// A setup shortcut, as SkillImpactSystem launches one: an arrow of the content's first skill that shoots, in the air at
        /// <paramref name="from"/> on its way to the target. It carries no shooter's stats,
        /// nor its id if it is a figure that is only drawn and has none. The caller destroys it.
        /// </summary>
        public Entity LaunchArrow(Entity shooter, Entity target, float3 from)
        {
            var entityManager = World.EntityManager;
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            using var clockQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            ref var content = ref contentQuery.GetSingleton<ContentDatabase>().Blob.Value;
            int shot = 0;
            while (shot < content.Skills.Length && !content.Skills[shot].IsShot)
            {
                shot++;
            }

            Assert.That(shot, Is.LessThan(content.Skills.Length), "a skill that shoots");
            var way = entityManager.GetComponentData<LocalTransform>(target).Position - from;
            var flying = new Projectile
            {
                Target = target,
                TargetId = entityManager.GetComponentData<PersistentId>(target).Value,
                TargetPlace = entityManager.GetComponentData<LocalTransform>(target).Position.xy,
                Source = shooter,
                SourceTeam = entityManager.GetComponentData<Team>(shooter).Value,
                SkillId = content.Skills[shot].Id,
                Level = 1,
                AttackShare = StatRules.WholeAttack,
                LaunchTick = clockQuery.GetSingleton<SimClock>().Tick,
                SourceId = entityManager.HasComponent<PersistentId>(shooter) ? entityManager.GetComponentData<PersistentId>(shooter).Value : 0,
            };
            using var shots = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Projectile>());
            var before = shots.ToEntityArray(Allocator.Temp).ToArray();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            new ProjectileLauncher(entityManager).Launch(flying, from, entityManager.GetSharedComponent<LocationId>(shooter), ref commands);
            commands.Playback(entityManager);
            commands.Dispose();
            var arrow = shots.ToEntityArray(Allocator.Temp).ToArray().Except(before).Single();
            entityManager.SetComponentData(arrow, new PhysicsVelocity { Linear = math.normalizesafe(way) * content.Skills[shot].ProjectileSpeed });
            return arrow;
        }

        /// <summary>
        /// Writes items straight into a character's equipment slots, the layout's first slot of each kind, as fresh copies (a setup
        /// shortcut that skips the item systems' move rules), and flags its permanent stats as changed. The views see the
        /// write on their next walk only if it is newer than their last walk (the guidelines' change-version blind spot,
        /// section 5, equipment layers): write after a frame's world update, before the presentation's walk.
        /// </summary>
        public EquipmentSlot[] Dress(EntityManager entityManager, Entity character, (EquipmentSlotKind Slot, string Item)[] gear)
        {
            var equipment = entityManager.GetBuffer<EquipmentSlot>(character);
            var previous = new EquipmentSlot[gear.Length];
            for (int i = 0; i < gear.Length; i++)
            {
                var (slot, item) = gear[i];
                int index = default(EquipmentLayout).SlotOf(slot);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"the character has a {slot} slot");
                previous[i] = equipment[index];
                equipment[index] = new EquipmentSlot { Kind = slot, ItemId = new ContentId(item), Instance = Entity.Null };
            }

            entityManager.SetComponentEnabled<PermanentStatsChanged>(character, true);
            return previous;
        }

        /// <summary>Puts back what <see cref="Dress"/> returned (the slots' earlier contents, by slot kind), the same way.</summary>
        public void Undress(EntityManager entityManager, Entity character, EquipmentSlot[] previous)
        {
            var equipment = entityManager.GetBuffer<EquipmentSlot>(character);
            foreach (var slot in previous)
            {
                equipment[default(EquipmentLayout).SlotOf(slot.Kind)] = slot;
            }

            entityManager.SetComponentEnabled<PermanentStatsChanged>(character, true);
        }

        public Location FindLocation(int index)
        {
            using var query = World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var locations = query.ToComponentDataArray<Location>(Allocator.Temp);
            foreach (var location in locations)
            {
                if (location.Index == index)
                {
                    return location;
                }
            }

            Assert.Fail($"no location with index {index}");
            return default;
        }

        /// <summary>The navigation grid of a location, in world positions.</summary>
        public NavGridView NavGrid(Location location)
        {
            using var query = World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            return new NavGridView(query.GetSingleton<ContentDatabase>().Blob, location.ContentIndex, location.Origin);
        }

        /// <summary>
        /// A setup shortcut: a unit stands at a world position at once, without the walk or the swing it was at. Its AI, if on,
        /// decides again in the next tick.
        /// </summary>
        public void Stand(Entity unit, float2 worldPosition)
        {
            var entityManager = World.EntityManager;
            var transform = entityManager.GetComponentData<LocalTransform>(unit);
            transform.Position.xy = worldPosition;
            entityManager.SetComponentData(unit, transform);
            entityManager.SetComponentEnabled<MoveIntent>(unit, false);
            entityManager.SetComponentEnabled<Swing>(unit, false);
        }

        /// <summary>The line the drawn map of the watched location, or of the hub, ends at; its edge starts there.</summary>
        public MapOutline Outline()
        {
            var watched = Container.Resolve<WatchedLocation>();
            return Edges().OutlineOf(watched.Size);
        }

        /// <summary>How the watched location, or the hub, ends past its map.</summary>
        public LocationEdges Edges()
        {
            return DrawnLocation().Edges;
        }

        /// <summary>The short tufts of the watched location's map, or the hub's.</summary>
        public PaintedTufts Tufts()
        {
            return new PaintedTufts(PaintedMap());
        }

        /// <summary>The map of the watched location, or the hub's, as it is painted: the drawn one has lost its tufts and meadows.</summary>
        public LocationMap PaintedMap()
        {
            return DrawnLocation().Map!;
        }

        private LocationAsset DrawnLocation()
        {
            var watched = Container.Resolve<WatchedLocation>();
            Assert.That(Container.Resolve<ContentAssetIndex>().TryGetLocation(watched.Id, out var asset), Is.True, "the drawn location has an asset");
            return asset!;
        }

        /// <summary>
        /// Zooms the camera, as a player's wheel does, and returns the zoom there was: play mode keeps it for the whole run, so
        /// the tear-down sets it back.
        /// </summary>
        public float SetZoom(float zoom)
        {
            var rig = Container.Resolve<CameraRig>();
            float previous = rig.CurrentZoom;
            rig.Zoom((zoom - previous) / Container.Resolve<PresentationConfig>().ZoomStep);
            return previous;
        }

        /// <summary>
        /// Chooses the wind and returns the choice there was, for the tear-down. What is compared from run to run, pictures or
        /// frame times, is taken in the light wind: by itself the wind changes.
        /// </summary>
        public WindChoice SetWind(WindChoice choice)
        {
            var settings = Container.Resolve<GameSettings>();
            var previous = settings.Wind;
            settings.Wind = choice;
            return previous;
        }

        /// <summary>
        /// Renders the camera into a texture of its pixel size and returns the picture (the caller destroys it): a
        /// batchmode editor has no Game view for ScreenCapture to read. The picture is for reading and saving, not for drawing: its
        /// pixels are never uploaded to the graphics card.
        /// </summary>
        public Texture2D Capture(Camera camera)
        {
            int width = camera.pixelWidth > 0 ? camera.pixelWidth : 1280;
            int height = camera.pixelHeight > 0 ? camera.pixelHeight : 720;
            var target = new RenderTexture(width, height, 24);
            var previous = RenderTexture.active;
            Texture2D? image = null;
            try
            {
                Render(camera, target);
                image = new Texture2D(width, height, TextureFormat.RGB24, false);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                var picture = image;
                image = null;
                return picture;
            }
            finally
            {
                // Destroyed here only when the picture could not be taken.
                if (image != null)
                {
                    Object.Destroy(image);
                }

                RenderTexture.active = previous;
                target.Release();
                Object.Destroy(target);
            }
        }

        /// <summary>Renders the camera into a target through the render pipeline, as the game view would.</summary>
        public void Render(Camera camera, RenderTexture target)
        {
            var request = new RenderPipeline.StandardRequest { destination = target };
            Assert.That(RenderPipeline.SupportsRenderRequest(camera, request), Is.True, "the render pipeline renders a camera on request");
            RenderPipeline.SubmitRenderRequest(camera, request);
        }

        /// <summary>Writes a picture as a PNG into the project's TestResults folder, or a folder in it the name starts with, and returns its path.</summary>
        public string Save(Texture2D image, string name)
        {
            string path = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "TestResults", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, image.EncodeToPNG());
            return path;
        }

        private string Argument(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private DevToolsLifetimeScope? FindScope()
        {
            var scope = Object.FindAnyObjectByType<DevToolsLifetimeScope>();
            return scope != null && scope.Container != null ? scope : null;
        }
    }
}
