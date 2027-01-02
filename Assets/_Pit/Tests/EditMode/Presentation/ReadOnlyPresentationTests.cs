using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.Enhancing;
using Pit.UI.Forge;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Inventory;
using Pit.UI.NewGame;
using Pit.UI.Npc;
using Pit.UI.Quests;
using Pit.UI.Settings;
using Pit.UI.Shop;
using Pit.UI.Skills;
using Pit.UI.Stash;
using Pit.UI.Stats;
using Pit.UI.Tavern;
using Pit.UI.Training;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Selection = Pit.Presentation.Follow.Selection;

namespace Pit.Tests.Presentation
{
    public sealed class ReadOnlyPresentationTests
    {
        private const int Ticks = 600;
        private const int KillTick = 100;
        private const int RaiseTick = 200;
        // Before the last one runs out.
        private const int EffectTicks = 50;
        // Between two stuns of the hero, and as long between two pushes of the enemies, half of it later.
        private const int ControlTicks = 100;
        private const string Mend = "mend";
        private const string LearnedPage = "recipe_greywatch_sword";

        /// <summary>What a run reads the hero and the enemies in.</summary>
        private struct ControlSeen
        {
            public bool IsHeroStunned;
            public bool IsEnemyPushed;
            public bool IsHeroCharging;
        }

        [Test]
        public void PresentationAndDebugReads_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true), Is.EqualTo(RunWatchedField(withReads: false)));
        }

        /// <summary>A member dies while the loop runs and its body is drawn: the presentation still changes nothing.</summary>
        [Test]
        public void PresentationAndDebugReads_AMemberDiesAndItsBodyIsDrawn_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true)));
        }

        /// <summary>
        /// The hero, on manual control with its staff in hand, aims its resurrection: the dead member's body lies under the cursor,
        /// asked for every frame, by its entry on the group panel every other one, with the ring of the reach, outlined and named, then gets up and its unit fights on.
        /// </summary>
        [Test]
        public void PresentationAndDebugReads_ABodyIsPickedAndGetsUp_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true, isManual: true, raisesMember: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true, isManual: true, raisesMember: true)));
        }

        /// <summary>A guard, green from the start: the same with the scroll, right-clicked in the hero's bag, so the bar reads it there.</summary>
        [Test]
        public void PresentationAndDebugReads_AScrollIsAimedFromTheBag_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true, isManual: true, raisesMember: true, aimsFromBag: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true, isManual: true, raisesMember: true, aimsFromBag: true)));
        }

        /// <summary>
        /// A guard, green from the start: the hero is stunned, enemies are pushed and the hero charges while the bar and the skills
        /// window are drawn, so the reads of Stunned, Push and Charge change nothing either.
        /// </summary>
        [Test]
        public void PresentationAndDebugReads_StunPushAndCharge_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true, readsSkillsAndStats: true, hasControl: true), Is.EqualTo(RunWatchedField(withReads: false, hasControl: true)));
        }

        /// <summary>The bottom bar reads a character under manual control, whose slots are usable, every frame.</summary>
        [Test]
        public void BottomBarRead_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, isManual: true), Is.EqualTo(RunWatchedField(withReads: false, isManual: true)));
        }

        [Test]
        public void BottomBarRead_BumpsNoChangeVersion()
        {
            using var stage = new BottomBarStage();
            stage.Sim.SetControlMode(stage.Hero, ControlMode.Manual);
            stage.Sim.Give(stage.Hero, "rage_potion", 3);
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");
            var entityManager = stage.Sim.EntityManager;
            // A tick moves the global change version on, so a write after it would show.
            stage.Sim.Tick();
            var before = BarVersions(entityManager, stage.Hero);

            stage.Refresh();
            stage.Refresh();

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Hero), "the bar read the hero");
            Assert.That(BarVersions(entityManager, stage.Hero), Is.EqualTo(before));
            entityManager.GetBuffer<SkillBarSlot>(stage.Hero);
            Assert.That(BarVersions(entityManager, stage.Hero), Is.Not.EqualTo(before), "a write would have shown");
        }

        /// <summary>The loop reads the roster every frame, here of a fighting group, and a window the sendable locations.</summary>
        [Test]
        public void RosterRead_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, readsLocations: true), Is.EqualTo(RunWatchedField(withReads: false)));
        }

        /// <summary>The panel draws every frame a group that fights and loses a member, with an effect on the other.</summary>
        [Test]
        public void GroupPanelFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true, readsPanel: true, hasEffect: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true, hasEffect: true)));
        }

        /// <summary>The groups window open too, its pool view and then its create view.</summary>
        [Test]
        public void GroupsWindowFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true, readsWindow: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true)));
        }

        /// <summary>The inventory of a hero that fights and picks up what falls.</summary>
        [Test]
        public void InventoryFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, readsInventory: true), Is.EqualTo(RunWatchedField(withReads: false)));
        }

        /// <summary>
        /// The inventory of a hero that fights wearing two pieces of a set (its first step reached), so the worn sets' read
        /// (WornSets, the simulation's SetPieces) and the selected character's run under the hash check too.
        /// </summary>
        [Test]
        public void InventoryFrame_WornSetPieces_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, readsInventory: true, wearsSet: true), Is.EqualTo(RunWatchedField(withReads: false, wearsSet: true)));
        }

        /// <summary>The skills and the stats of a hero that fights, with the books and the gold that fall.</summary>
        [Test]
        public void SkillsAndStatsFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, readsSkillsAndStats: true), Is.EqualTo(RunWatchedField(withReads: false)));
        }

        /// <summary>The enhancement window of a hero that fights, with a sword in it and a scroll chosen, beside its inventory.</summary>
        [Test]
        public void EnhancementFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, readsEnhancement: true), Is.EqualTo(RunWatchedField(withReads: false, readsEnhancement: true)));
        }

        /// <summary>Whether a member that fights and dies could hand the hero an item, asked every frame (HandOverReach).</summary>
        [Test]
        public void HandOverReach_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true, readsHandOver: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true)));
        }

        /// <summary>The settings of a group that fights and loses a member.</summary>
        [Test]
        public void GroupSettingsFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true, readsSettings: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true)));
        }

        /// <summary>
        /// The game settings window, every category shown in turn with each of its lines changed and Reset to defaults and
        /// Save and quit clicked, while a group fights in the field: the settings change, the world doesn't.
        /// </summary>
        [Test]
        public void SettingsFrame_LeavesStateHash()
        {
            Assert.That(RunSettings(withReads: true), Is.EqualTo(RunSettings(withReads: false)));
        }

        /// <summary>The statistics in the corner, all of them, while a group fights in the field: the units are counted, the world stays.</summary>
        [Test]
        public void StatisticsFrame_LeavesStateHash()
        {
            Assert.That(RunStatistics(withReads: true), Is.EqualTo(RunStatistics(withReads: false)));
        }

        /// <summary>Every character's path drawn (All) while a group of two fights in the field and loses a member.</summary>
        [Test]
        public void PathLinesFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true, readsPaths: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true)));
        }

        /// <summary>
        /// A plain shot aimed at a rat, whose line is asked for, or a heal aimed at the hero itself: the cursor stays on that one,
        /// which is read, outlined and ringed; the hero every other frame by its entry on the group panel. A gift of mana finds the
        /// hero too, who knows it, and is refused.
        /// </summary>
        [Test]
        public void AimedAtAUnitFrame_LeavesStateHash([Values(ShootContent.Shoot, Mend, ManaTransferContent.Transfer)] string skill)
        {
            Assert.That(RunWatchedField(withReads: true, isManual: true, unitSkill: skill), Is.EqualTo(RunWatchedField(withReads: false, isManual: true, unitSkill: skill)));
        }

        /// <summary>A shot with an area aimed all the time: its place, its upgrades, its line and its shape read every frame.</summary>
        [Test]
        public void AimFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, isManual: true, aims: true), Is.EqualTo(RunWatchedField(withReads: false, isManual: true, aims: true)));
        }

        /// <summary>Alt held all the time: every unit's health bar and the names of the loot, some of it a stack nobody takes.</summary>
        [Test]
        public void FieldDetailsFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, showsDetails: true), Is.EqualTo(RunWatchedField(withReads: false, showsDetails: true)));
        }

        /// <summary>The locations that a group in the hub can be sent to, a boss location with its keys counted.</summary>
        [Test]
        public void LocationsFrame_LeavesStateHash()
        {
            Assert.That(RunWatchedField(withReads: true, readsSettings: true, hasHubGroup: true), Is.EqualTo(RunWatchedField(withReads: false, hasHubGroup: true)));
        }

        /// <summary>
        /// The hub view draws the village, the pointer rests on the tavern every frame (it lights up and is named) and clicks
        /// it once (the tavern window opens and reads), while a group fights in the field: nothing changes.
        /// </summary>
        [Test]
        public void HubViewFrame_LeavesStateHash()
        {
            Assert.That(RunHubView(withReads: true), Is.EqualTo(RunHubView(withReads: false)));
        }

        /// <summary>The village's walkers drawn every frame, one of them clicked, while a group fights in the field.</summary>
        [Test]
        public void VillageFrame_LeavesStateHash()
        {
            Assert.That(RunVillage(withReads: true), Is.EqualTo(RunVillage(withReads: false)));
        }

        /// <summary>
        /// The stash window in the hub view with many items, searched, sorted and scrolled every frame, and the stash's
        /// enhancement window with a stash sword in it, while a group fights in the field: nothing changes.
        /// </summary>
        [Test]
        public void StashFrame_LeavesStateHash()
        {
            Assert.That(RunStash(withReads: true), Is.EqualTo(RunStash(withReads: false)));
        }

        /// <summary>
        /// The shop window in the hub view, its three tabs shown in turn, a line listed on each, scrolled every frame, the
        /// Sell tab searched, with many stash items and a sale to buy back, while a group fights in the field: nothing
        /// changes (the lists are only the window's until a confirm).
        /// </summary>
        [Test]
        public void ShopFrame_WithListsOnEveryTab_LeavesStateHash()
        {
            Assert.That(RunShop(withReads: true), Is.EqualTo(RunShop(withReads: false)));
        }

        /// <summary>The wiki opened, closed, searched and read, "Show all" on and off, while a group fights in the field: nothing changes.</summary>
        [Test]
        public void WikiFrame_ListSearchAndPage_LeavesStateHash()
        {
            Assert.That(RunWiki(withReads: true), Is.EqualTo(RunWiki(withReads: false)));
        }

        /// <summary>
        /// The quests window, its three tabs shown in turn with a quest chosen and both lists scrolled, then closed while a
        /// quest is ready (the read goes on for the panel's mark), while a group fights in the field: nothing changes.
        /// </summary>
        [Test]
        public void QuestsFrame_EveryTab_AndWindowClosedWithAQuestReady_LeavesStateHash()
        {
            Assert.That(RunQuests(withReads: true), Is.EqualTo(RunQuests(withReads: false)));
        }

        /// <summary>
        /// The hero stands by an NPC with its window open: the talk, whether it can go on, the lines and the reward read every
        /// frame, Take never pressed.
        /// </summary>
        [Test]
        public void NpcFrame_LeavesStateHash()
        {
            Assert.That(RunNpc(withReads: true), Is.EqualTo(RunNpc(withReads: false)));
        }

        /// <summary>The quest plate through every step of the training and past it, on autobattle and by hand, its lone hero dead for a while.</summary>
        [Test]
        public void QuestPlateFrame_LeavesStateHash()
        {
            Assert.That(RunPlate(withReads: true), Is.EqualTo(RunPlate(withReads: false)));
        }

        /// <summary>
        /// The forge's frames on Craft (the stash's counts, the crafted events, every row chosen, the count's buttons, the
        /// filters, the list scrolled), Make never pressed: the reads write nothing.
        /// </summary>
        [Test]
        public void ForgeFrame_Craft_LeavesStateHash()
        {
            Assert.That(RunForge(withReads: true), Is.EqualTo(RunForge(withReads: false)));
        }

        /// <summary>
        /// The forge's frames on Dismantle with a Bring quest taken (the stash's read and order with the item filter, the deal
        /// answers, items listed and taken back, Reset, the search, both grids scrolled, the question asked and answered No):
        /// the reads write nothing.
        /// </summary>
        [Test]
        public void ForgeFrame_Dismantle_LeavesStateHash()
        {
            Assert.That(RunDismantle(withReads: true), Is.EqualTo(RunDismantle(withReads: false)));
        }

        /// <summary>
        /// The tavern's frames on Hire (the roster's count and gold, the classes and the economy, every class chosen, the die,
        /// the bodies, both pickers, the swatches, Random look, a typed name, the tabs, the list scrolled), Hire never pressed
        /// (the game's sender would hire): the reads write nothing.
        /// </summary>
        [Test]
        public void TavernFrame_Hire_LeavesStateHash()
        {
            Assert.That(RunTavern(withReads: true), Is.EqualTo(RunTavern(withReads: false)));
        }

        /// <summary>
        /// The tavern's frames on Looks (the hub's characters, their looks and equipment, the chosen one's items, every row
        /// chosen, both pickers, the swatches, Random look, Reset, the tabs, the list scrolled), Apply never pressed (the
        /// game's sender would change a look): the reads write nothing.
        /// </summary>
        [Test]
        public void TavernFrame_Looks_LeavesStateHash()
        {
            Assert.That(RunTavernLooks(withReads: true), Is.EqualTo(RunTavernLooks(withReads: false)));
        }

        /// <summary>
        /// A new game's creation screen over the game's frames: the cards, the look's rows, the die and the name, Begin never
        /// pressed (the game's sender would begin the game): the reads write nothing.
        /// </summary>
        [Test]
        public void NewGameFrame_LeavesStateHash()
        {
            Assert.That(RunNewGame(withReads: true), Is.EqualTo(RunNewGame(withReads: false)));
        }

        [Test]
        public void RosterRead_BumpsNoChangeVersion()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            var entityManager = sim.EntityManager;
            var hero = sim.Hire("hero", "warrior");
            var pooled = sim.Hire("pooled", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            var rat = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            entityManager.SetComponentData(rat, new EnemyTarget { Value = hero });
            var clock = new TickClock(sim.World);
            var reader = rig.CreateRoster(sim, clock);
            // A tick moves the global change version on, so a write after it would show.
            sim.Tick();
            var before = RosterVersions(entityManager, hero, pooled, group, rat);

            clock.Observe(0f);
            reader.Read();
            reader.Read();

            Assert.That(reader.Snapshot.Value.Groups[0].InCombat, Is.True, "the reader read the enemy's target");
            Assert.That(RosterVersions(entityManager, hero, pooled, group, rat), Is.EqualTo(before));
            entityManager.GetBuffer<GroupMemberEntry>(group);
            Assert.That(RosterVersions(entityManager, hero, pooled, group, rat), Is.Not.EqualTo(before), "a write would have shown");
        }

        /// <summary>The change versions of what the roster reads of the characters, the group, its location and the enemies.</summary>
        private List<uint> RosterVersions(EntityManager entityManager, Entity hero, Entity pooled, Entity group, Entity enemy)
        {
            var health = entityManager.GetComponentTypeHandle<Health>(true);
            var mana = entityManager.GetComponentTypeHandle<Mana>(true);
            var dead = entityManager.GetComponentTypeHandle<Dead>(true);
            var groups = entityManager.GetComponentTypeHandle<Group>(true);
            var members = entityManager.GetBufferTypeHandle<GroupMemberEntry>(true);
            var groupName = entityManager.GetComponentTypeHandle<GroupName>(true);
            var tactics = entityManager.GetComponentTypeHandle<GroupTactics>(true);
            var target = entityManager.GetComponentTypeHandle<EnemyTarget>(true);
            var ids = entityManager.GetComponentTypeHandle<PersistentId>(true);
            var location = entityManager.GetComponentTypeHandle<Location>(true);
            var effects = entityManager.GetBufferTypeHandle<ActiveEffect>(true);
            var unit = entityManager.GetChunk(hero);
            var locationChunk = entityManager.GetChunk(entityManager.GetComponentData<Group>(group).Location);
            var groupChunk = entityManager.GetChunk(group);
            var versions = new List<uint>
            {
                unit.GetChangeVersion(ref health), unit.GetChangeVersion(ref mana), unit.GetChangeVersion(ref effects), unit.GetChangeVersion(ref dead),
                groupChunk.GetChangeVersion(ref groups), groupChunk.GetChangeVersion(ref members), groupChunk.GetChangeVersion(ref groupName), groupChunk.GetChangeVersion(ref tactics), groupChunk.GetChangeVersion(ref ids),
                locationChunk.GetChangeVersion(ref location),
                entityManager.GetChunk(enemy).GetChangeVersion(ref target),
            };
            var characters = entityManager.GetComponentTypeHandle<Character>(true);
            var name = entityManager.GetComponentTypeHandle<CharacterName>(true);
            var member = entityManager.GetComponentTypeHandle<GroupMember>(true);
            var stats = entityManager.GetComponentTypeHandle<FinalStats>(true);
            var fallen = entityManager.GetComponentTypeHandle<Fallen>(true);
            var rejoining = entityManager.GetComponentTypeHandle<Rejoining>(true);
            foreach (var character in new[] { hero, pooled })
            {
                var chunk = entityManager.GetChunk(character);
                versions.AddRange(new[]
                {
                    chunk.GetChangeVersion(ref characters), chunk.GetChangeVersion(ref name), chunk.GetChangeVersion(ref member),
                    chunk.GetChangeVersion(ref stats), chunk.GetChangeVersion(ref fallen), chunk.GetChangeVersion(ref rejoining), chunk.GetChangeVersion(ref ids),
                });
            }

            return versions;
        }

        private uint[] BarVersions(EntityManager entityManager, Entity hero)
        {
            var chunk = entityManager.GetChunk(hero);
            var skillBar = entityManager.GetBufferTypeHandle<SkillBarSlot>(true);
            var inventory = entityManager.GetBufferTypeHandle<InventorySlot>(true);
            var cooldowns = entityManager.GetBufferTypeHandle<SkillCooldown>(true);
            var health = entityManager.GetComponentTypeHandle<Health>(true);
            var mana = entityManager.GetComponentTypeHandle<Mana>(true);
            var control = entityManager.GetComponentTypeHandle<Control>(true);
            var toggles = entityManager.GetBufferTypeHandle<ActiveToggle>(true);
            // Read for the requirements' dimming and tooltip lines.
            var equipment = entityManager.GetBufferTypeHandle<EquipmentSlot>(true);
            return new[]
            {
                chunk.GetChangeVersion(ref skillBar), chunk.GetChangeVersion(ref inventory), chunk.GetChangeVersion(ref cooldowns),
                chunk.GetChangeVersion(ref health), chunk.GetChangeVersion(ref mana), chunk.GetChangeVersion(ref control), chunk.GetChangeVersion(ref equipment),
                chunk.GetChangeVersion(ref toggles),
            };
        }

        /// <summary>The hub view while a group fights in the field; the tavern is hovered, lit, named and clicked. The state hash at the end.</summary>
        private ulong RunHubView(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var orders = container.Resolve<PlayerOrders>();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.CreateGroup(sim.Hire("resting", "warrior"));
            sim.Observe(Entity.Null);
            var tavern = Vector2.zero;
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                if (tick > 0)
                {
                    // Sampled in Update, before the frame's loops.
                    orders.Hover(tavern);
                }

                if (tick == 2)
                {
                    orders.Click(tavern);
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    tavern = TavernOnScreen(container.Resolve<MapView>().Instance!, rig);
                }
            }

            if (withReads)
            {
                Assert.That(container.Resolve<WatchedLocation>().IsHub, Is.True, "the hub view was watched");
                Assert.That(container.Resolve<HoveredBuilding>().Kind, Is.EqualTo(BuildingKind.Tavern), "the tavern was hovered");
                Assert.That(container.Resolve<BuildingHover>().Writes, Is.GreaterThan(0), "and lit");
                Assert.That(container.Resolve<Tooltip>().gameObject.activeSelf, Is.True, "and named");
                Assert.That(container.Resolve<WindowStack>().IsOpen(WindowId.Tavern), Is.True, "and opened its window");
            }

            return new SimStateHasher().Hash(sim);
        }

        /// <summary>
        /// The shipped village (its baked hub) with three of the player's characters and the villagers walking for many
        /// frames, while a group fights in the field; one walker is clicked (selected): nothing changes.
        /// </summary>
        private ulong RunVillage(bool withReads)
        {
            using var sim = new SimTestWorld(new ShippedHub().CreateContent(), seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var orders = container.Resolve<PlayerOrders>();
            var walkers = container.Resolve<HubWalkers>();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            var resting = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior"), sim.Hire("c", "warrior") };
            sim.CreateGroup(resting[1], resting[2]);
            sim.Observe(Entity.Null);
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                if (tick == 5)
                {
                    var walker = walkers.Walkers.First(drawn => drawn.Character == resting[0]);
                    var look = rig.Looks.PickBoundsOf(walker.View.Look!);
                    orders.Click(rig.ToScreen(walker.View.Position + (Vector3)look.center));
                }

                loop.LateTick();
                uiLoop.LateTick();
            }

            if (withReads)
            {
                Assert.That(container.Resolve<WatchedLocation>().IsHub, Is.True, "the hub view was watched");
                Assert.That(walkers.Walkers.Count(walker => !walker.IsVillager), Is.EqualTo(resting.Length), "the resting characters walked");
                Assert.That(walkers.PositionWrites, Is.GreaterThan(0), "and moved");
                Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(resting[0]), "the clicked walker was selected");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunStash(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            sim.CreateGroup(sim.Hire("resting", "warrior"));
            sim.Observe(Entity.Null);
            var stash = sim.InventoryOf(sim.Stash);
            for (int i = 0; i < 500; i++)
            {
                sim.Put(stash, i, i % 3 == 0 ? "iron_sword" : i % 3 == 1 ? "rat_tail" : "weapon_scroll", 1 + i % 4);
            }

            StashView? view = null;
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    container.Resolve<WindowStack>().Open(WindowId.Stash);
                }
                else if (tick == 1)
                {
                    view = stage.Canvas.GetComponentInChildren<StashView>();
                    view.Search.Field.text = "scroll";
                    view.SortButtons[(int)StashSort.Rarity].onClick.Invoke();
                }
                else if (tick == 2)
                {
                    var scroll = view!.Slots.First(slot => slot.gameObject.activeSelf && slot.Item.Id == new ContentId("weapon_scroll")).Slot.gameObject;
                    ExecuteEvents.Execute(scroll, new PointerEventData(null) { button = PointerEventData.InputButton.Right }, ExecuteEvents.pointerClickHandler);
                    view.Search.Field.text = "SWORD";
                }
                else if (tick == 3)
                {
                    var from = view!.Slots.First(slot => slot.gameObject.activeSelf && slot.Item.Id == new ContentId("iron_sword")).Slot.gameObject;
                    var to = stage.Canvas.GetComponentInChildren<EnhancementView>().ItemSlot.Slot.gameObject;
                    ExecuteEvents.Execute(from, new PointerEventData(null), ExecuteEvents.beginDragHandler);
                    ExecuteEvents.Execute(to, new PointerEventData(null), ExecuteEvents.dropHandler);
                    ExecuteEvents.Execute(from, new PointerEventData(null) { pointerCurrentRaycast = new RaycastResult { gameObject = to } }, ExecuteEvents.endDragHandler);
                    view.Search.Field.text = "";
                }
                else if (view != null)
                {
                    var content = view.Scroll.content;
                    content.anchoredPosition = new Vector2(0f, tick % 40 * view.Pitch);
                }
            }

            if (withReads)
            {
                Assert.That(container.Resolve<WatchedLocation>().IsHub, Is.True, "the hub view was watched");
                Assert.That(container.Resolve<WindowStack>().IsOpen(WindowId.Stash), Is.True, "the stash window stayed open");
                Assert.That(view!.Count.text, Is.EqualTo("500/1000"), "and drew the stash");
                var enhancement = stage.Canvas.GetComponentInChildren<EnhancementView>();
                Assert.That(enhancement.Frame.Title.text, Is.EqualTo("Enhance: Stash"));
                Assert.That(enhancement.ItemSlot.Item.Id, Is.EqualTo(new ContentId("iron_sword")), "a stash sword in its place");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunShop(bool withReads)
        {
            using var sim = new SimTestWorld(ShippedOnTestMaps(), seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            sim.CreateGroup(sim.Hire("resting", "warrior"));
            sim.Observe(Entity.Null);
            var stash = sim.InventoryOf(sim.Stash);
            for (int i = 0; i < 500; i++)
            {
                sim.Put(stash, i, i % 3 == 0 ? "iron_sword" : i % 3 == 1 ? "rat_tail" : "weapon_scroll", 1 + i % 4);
            }

            // More sales than the Buyback tab's right clicks list over the run (its list stays between its visits).
            sim.Sell(1, "rat_tail");
            sim.Sell(2, "weapon_scroll");
            sim.Sell(4, "rat_tail");
            sim.Sell(5, "weapon_scroll");
            sim.Sell(7, "rat_tail");
            ShopView? view = null;
            bool isListScrolled = false;
            for (int tick = 0; tick < Ticks; tick++)
            {
                LearnOnce(sim, tick);
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    container.Resolve<WindowStack>().Open(WindowId.Shop);
                }
                else if (tick == 1)
                {
                    view = stage.Canvas.GetComponentInChildren<ShopView>();
                }
                else if (view != null)
                {
                    var tab = (ShopTab)(tick / 50 % 3);
                    if (view.Tab != tab)
                    {
                        view.Tabs[(int)tab].onClick.Invoke();
                        if (tab != ShopTab.Buyback)
                        {
                            // A filter chosen and a search typed on Buy and on Sell (M4d): the weapons' tab, second in the row.
                            view.Filters[1].onClick.Invoke();
                            view.Search.Field.text = tab == ShopTab.Sell ? "SWORD" : "sword";
                        }
                    }
                    else if (tick % 50 == 10 || (tab != ShopTab.Buyback && tick % 50 > 10 && tick % 50 < 45))
                    {
                        // A list past the shown slots on Buy and Sell (M4e): a line a tick, the list scrolled to show it;
                        // one sale on Buyback, so its grid keeps the rest.
                        view.Goods.ViewAt(0).Slot.OnPointerClick(new PointerEventData(null) { button = PointerEventData.InputButton.Right });
                    }

                    var content = view.Scroll.content;
                    content.anchoredPosition = new Vector2(0f, tick % 7 * view.Pitch);
                    if (tick % 50 >= 45)
                    {
                        view.ListContent.anchoredPosition = new Vector2(0f, tick % 5 * view.Pitch);
                    }

                    isListScrolled |= view.List.FirstRow > 0;
                }
            }

            if (withReads)
            {
                Assert.That(container.Resolve<WatchedLocation>().IsHub, Is.True, "the hub view was watched");
                Assert.That(container.Resolve<WindowStack>().IsOpen(WindowId.Shop), Is.True, "the shop window stayed open");
                Assert.That(view!.Goods.Views.Count(slot => slot.gameObject.activeSelf), Is.GreaterThan(0), "and drew its grid");
                Assert.That(view.List.Views.Count(slot => !slot.Item.IsNone), Is.GreaterThan(0), "and its list");
                AssertKnowsLearned(container);
                Assert.That(isListScrolled, Is.True, "a list longer than its shown slots, scrolled");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunStatistics(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            var game = new GameContainer(sim, rig, stage);
            using var container = game.Builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var statistics = container.Resolve<Pit.UI.Statistics.StatisticsController>();
            game.Settings.Statistics = StatisticsDisplay.Details;
            var view = container.Resolve<Pit.UI.Statistics.StatisticsView>();
            bool hasCounted = false;
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (withReads)
                {
                    loop.LateTick();
                    // Longer than a refresh takes, so every frame reads.
                    statistics.Refresh(1f);
                    hasCounted |= view.Units.text.StartsWith("Characters 1, enemies ");
                }
            }

            Assert.That(hasCounted, Is.EqualTo(withReads), "the units were counted");
            return new SimStateHasher().Hash(sim);
        }

        private ulong RunSettings(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var game = new GameContainer(sim, rig, stage);
            using var container = game.Builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            sim.Observe(Entity.Null);
            var windows = container.Resolve<WindowStack>();
            SettingsView? view = null;
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    windows.Open(WindowId.Settings);
                    view = stage.Canvas.GetComponentInChildren<SettingsView>();
                    continue;
                }

                int category = tick / 20 % view!.Categories.Count;
                if (view.Shown != category)
                {
                    view.Categories[category].onClick.Invoke();
                }

                var lines = view.LinesOf(category);
                var line = lines[tick % lines.Count];
                var toggle = line.Switch;
                if (toggle != null)
                {
                    toggle.onClick.Invoke();
                }

                var right = line.Right;
                if (right != null)
                {
                    right.onClick.Invoke();
                }

                if (line.Choices.Count > 0)
                {
                    line.Choices[tick % 2].onClick.Invoke();
                }

                if (tick % 7 == 0)
                {
                    view.Reset.onClick.Invoke();
                }

                if (tick % 30 == 0)
                {
                    view.Quit.onClick.Invoke();
                }

                if (tick % 30 == 15)
                {
                    view.Leave.onClick.Invoke();
                }
            }

            if (withReads)
            {
                Assert.That(view, Is.Not.Null, "the settings window opened");
                Assert.That(game.Store.Saved, Is.Not.Empty, "the settings changed");
                Assert.That(game.Exit.SaveAndQuits, Is.GreaterThan(0));
                Assert.That(game.Exit.SaveAndLeaves, Is.GreaterThan(0));
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunNpc(bool withReads)
        {
            var npcs = new NpcContent();
            var catalog = Object.Instantiate(new ShippedContent().LoadCatalog());
            var guard = ScriptableObject.CreateInstance<NpcAsset>();
            var arena = npcs.CreateArenaAsset(guard);
            var quest = ScriptableObject.CreateInstance<QuestAsset>();
            try
            {
                guard.name = NpcContent.Guard;
                quest.name = NpcContent.Quest;
                quest.Giver = guard;
                quest.OfferLines.AddRange(new[] { "First.", "Last." });
                catalog.Assets.AddRange(new ScriptableObject[] { arena, quest });
                using var sim = new SimTestWorld(npcs.Create(), seed: 3);
                using var rig = new PresentationRig(catalog: catalog);
                using var stage = new UiStage();
                stage.UseShippedWindows();
                var builder = new GameContainer(sim, rig, stage).Builder;
                using var container = builder.Build();
                var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
                var loop = loops.OfType<PresentationLoop>().Single();
                var uiLoop = loops.OfType<UiLoop>().Single();
                var windows = container.Resolve<WindowStack>();
                var hero = npcs.Crew(sim).Single();
                sim.Teleport(hero, NpcContent.Place - new float2(1f, 0f));
                for (int tick = 0; tick < Ticks; tick++)
                {
                    // Every talk but the first finds the window open and begins anew, on the first line.
                    if (tick % 100 == 10)
                    {
                        sim.OrderManualApproach(hero, npcs.Find(sim));
                    }
                    else
                    {
                        sim.Tick();
                    }

                    if (!withReads)
                    {
                        continue;
                    }

                    loop.LateTick();
                    uiLoop.LateTick();
                    if (tick % 100 == 50)
                    {
                        Assert.That(windows.IsOpen(WindowId.Npc), Is.True, "the talk opened the window");
                        stage.Canvas.GetComponentInChildren<NpcView>().Next.onClick.Invoke();
                    }
                }

                return new SimStateHasher().Hash(sim);
            }
            finally
            {
                Object.DestroyImmediate(quest);
                Object.DestroyImmediate(arena);
                Object.DestroyImmediate(guard);
                Object.DestroyImmediate(catalog);
            }
        }

        private ulong RunPlate(bool withReads)
        {
            const int stepTicks = 60;
            using var sim = new SimTestWorld(new ShippedContent().Create(), seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            using var container = new GameContainer(sim, rig, stage).Builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "outpost");
            sim.Observe(group);
            var steps = stage.Config.TrainingSteps;
            var said = new HashSet<string>();
            if (withReads)
            {
                // The generated Dispose, which the container calls, destroys its asset as in play mode.
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("^PitControls: Destroy may not be called from edit mode"));
                container.Resolve<Controls>().Start();
            }

            for (int tick = 0; tick < (steps.Length + 1) * stepTicks; tick++)
            {
                int step = tick / stepTicks;
                if (tick % stepTicks == 0)
                {
                    var active = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
                    active.Clear();
                    if (step < steps.Length)
                    {
                        active.Add(new ActiveQuest { QuestId = new ContentId(steps[step].Quest.name) });
                    }

                    if (step > 0)
                    {
                        sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(steps[step - 1].Quest.name) });
                    }

                    sim.SetControlMode(hero, step % 2 == 0 ? ControlMode.Manual : ControlMode.Auto);
                }

                if (tick % stepTicks == stepTicks / 2 && step < steps.Length && steps[step].Quest.Giver == null)
                {
                    var active = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
                    active[0] = new ActiveQuest { QuestId = active[0].QuestId, Progress = new int4(1) };
                }

                if (tick == KillTick)
                {
                    sim.RequestDamage(hero, 100_000);
                }
                else if (tick == RaiseTick)
                {
                    sim.Rejoin(group);
                }

                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                var plate = container.Resolve<QuestPlateView>();
                Assert.That(plate.gameObject.activeSelf, Is.EqualTo(step < steps.Length), $"tick {tick}");
                said.UnionWith(plate.Controls.Where(row => row.gameObject.activeSelf).Select(row => row.Words.text));
            }

            if (withReads)
            {
                Assert.That(said, Is.SupersetOf(new[] { stage.Config.RejoinControl.Text, stage.Config.AutobattleOffControl.Text, stage.Config.ClaimControl.Text, steps[0].Controls[0].Text }), "the plate drew them all");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunQuests(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var hero = sim.Hire("hero", "warrior");
            sim.SetLevel(hero, 3);
            sim.TakeQuest("veteran");
            sim.TakeQuest("rat_hunt");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            sim.Observe(Entity.Null);
            var windows = container.Resolve<WindowStack>();
            QuestsView? view = null;
            bool wasMarked = false;
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                int phase = tick / 50 % 4;
                if (tick == 0)
                {
                    windows.Open(WindowId.Quests);
                    view = stage.Canvas.GetComponentInChildren<QuestsView>();
                }
                else if (phase == 3)
                {
                    if (windows.IsOpen(WindowId.Quests))
                    {
                        windows.TryCloseFocused();
                    }

                    wasMarked |= container.Resolve<GroupPanelView>().QuestsMark.gameObject.activeSelf;
                }
                else
                {
                    if (!windows.IsOpen(WindowId.Quests))
                    {
                        windows.Open(WindowId.Quests);
                    }

                    var tab = (QuestsTab)phase;
                    if (view!.Tab != tab)
                    {
                        view.Tabs[(int)tab].onClick.Invoke();
                    }

                    var rows = view.Rows.Where(row => row.gameObject.activeSelf).ToArray();
                    if (rows.Length > 0)
                    {
                        rows[tick % rows.Length].Button.onClick.Invoke();
                    }

                    view.ListScroll.content.anchoredPosition = new Vector2(0f, tick % 3 * view.Pitch);
                    view.DetailsScroll.content.anchoredPosition = new Vector2(0f, tick % 5 * view.LineHeight);
                }
            }

            if (withReads)
            {
                Assert.That(view, Is.Not.Null, "the quests window opened");
                Assert.That(wasMarked, Is.True, "the mark showed with the window closed");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunWiki(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            sim.SendGroup(sim.CreateGroup(sim.Hire("hero", "warrior")), "field");
            sim.Observe(Entity.Null);
            var windows = container.Resolve<WindowStack>();
            var knowledge = container.Resolve<WikiKnowledge>();
            WikiView? view = null;
            bool hadEnemy = false;
            bool hadItem = false;
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick % 50 == 0)
                {
                    windows.Toggle(WindowId.Wiki);
                    if (view == null)
                    {
                        view = stage.Canvas.GetComponentInChildren<WikiView>();
                    }

                    knowledge.CanShowAll = tick >= Ticks / 2;
                }
                else if (windows.IsOpen(WindowId.Wiki))
                {
                    if (tick % 7 == 0)
                    {
                        view!.ShowAll.onClick.Invoke();
                    }

                    var tab = view!.Tabs[tick / 10 % view.Tabs.Length];
                    tab.onClick.Invoke();
                    var list = view.Items.gameObject.activeSelf ? view.Items : view.Enemies;
                    list.Search.Field.text = tick % 20 < 5 ? "rat" : "";
                    view.Filters[tick / 20 % view.Filters.Length].onClick.Invoke();
                    var rows = list.Rows.Where(row => row.gameObject.activeSelf && row.Button.interactable).ToArray();
                    if (rows.Length > 0)
                    {
                        rows[tick % rows.Length].Button.onClick.Invoke();
                    }

                    hadEnemy |= view.EnemyPage.gameObject.activeInHierarchy;
                    hadItem |= view.ItemPage.gameObject.activeInHierarchy;
                }
            }

            if (withReads)
            {
                Assert.That((hadEnemy, hadItem), Is.EqualTo((true, true)), "an enemy's page and an item's were shown");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunForge(bool withReads)
        {
            using var sim = new SimTestWorld(ShippedOnTestMaps(), seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            sim.Observe(Entity.Null);
            sim.Tick();
            var stash = sim.InventoryOf(sim.Stash);
            sim.Put(stash, 0, "long_sword_blade", 2);
            sim.Put(stash, 1, "iron_ore", 5, isLocked: true);
            sim.Put(stash, 2, "coal", 4);
            sim.Put(stash, 3, "crystal", 30);
            sim.Put(stash, 4, "leather", 12);
            var windows = container.Resolve<WindowStack>();
            ForgeView? view = null;
            for (int tick = 0; tick < Ticks; tick++)
            {
                LearnOnce(sim, tick);
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    windows.Open(WindowId.Forge);
                    view = stage.Canvas.GetComponentInChildren<ForgeView>();
                    continue;
                }

                var rows = view!.Rows.Where(row => row.gameObject.activeSelf).ToArray();
                if (rows.Length > 0)
                {
                    rows[tick % rows.Length].Button.onClick.Invoke();
                }

                switch (tick % 5)
                {
                    case 0:
                        view.Up.onClick.Invoke();
                        break;
                    case 1:
                        view.Max.onClick.Invoke();
                        break;
                    case 2:
                        view.Down.onClick.Invoke();
                        break;
                    case 3:
                        view.Reset.onClick.Invoke();
                        break;
                    default:
                        view.Filters[tick / 5 % view.Filters.Length].onClick.Invoke();
                        break;
                }

                view.ListScroll.content.anchoredPosition = new Vector2(0f, tick % 3 * view.Pitch);
            }

            if (withReads)
            {
                Assert.That(view, Is.Not.Null, "the forge opened");
                Assert.That(windows.IsOpen(WindowId.Forge), Is.True, "and stayed open in the village");
                AssertKnowsLearned(container);
            }

            return new SimStateHasher().Hash(sim);
        }

        private ContentDefinitions ShippedOnTestMaps()
        {
            var content = new ShippedContent().Create();
            new ShippedContent().UseTestMaps(content);
            return content;
        }

        /// <summary>Some ticks into the run, with the window open, the player learns a recipe.</summary>
        private void LearnOnce(SimTestWorld sim, int tick)
        {
            if (tick == 20)
            {
                var stash = sim.InventoryOf(sim.Stash);
                int slot = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash, true).Length;
                sim.Put(stash, slot, LearnedPage, 1);
                sim.Queue(new LearnRecipeRequest { Container = stash, Slot = slot, ItemId = new ContentId(LearnedPage) });
            }
        }

        private void AssertKnowsLearned(IObjectResolver container)
        {
            Assert.That(container.Resolve<KnownRecipes>().TeachesKnown(new ContentId(LearnedPage)), Is.True, "the frames read the learned recipe");
        }

        private ulong RunTavern(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            sim.Observe(Entity.Null);
            sim.Tick();
            sim.Hire("Mira", "warrior");
            sim.Gold = 700;
            var windows = container.Resolve<WindowStack>();
            TavernView? view = null;
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    windows.Open(WindowId.Tavern);
                    view = stage.Canvas.GetComponentInChildren<TavernView>();
                    continue;
                }

                var rows = view!.ClassRows.Where(row => row.gameObject.activeSelf).ToArray();
                rows[tick % rows.Length].Button.onClick.Invoke();
                var swatches = view.LookRows.Swatches.Where(swatch => swatch.gameObject.activeSelf).ToArray();
                switch (tick % 8)
                {
                    case 0:
                        view.Die.onClick.Invoke();
                        break;
                    case 1:
                        view.LookRows.Bodies[tick / 8 % 2].onClick.Invoke();
                        break;
                    case 2:
                        view.LookRows.HairRight.onClick.Invoke();
                        view.LookRows.HairLeft.onClick.Invoke();
                        view.LookRows.HairLeft.onClick.Invoke();
                        break;
                    case 3:
                        view.LookRows.BeardRight.onClick.Invoke();
                        view.LookRows.BeardLeft.onClick.Invoke();
                        view.LookRows.BeardLeft.onClick.Invoke();
                        break;
                    case 4:
                        swatches[tick % swatches.Length].Button.onClick.Invoke();
                        break;
                    case 5:
                        view.LookRows.RandomLook.onClick.Invoke();
                        break;
                    case 6:
                        view.Name.Field.text = "  Zed  ";
                        break;
                    default:
                        view.Tabs[tick / 8 % 2].onClick.Invoke();
                        break;
                }

                view.ClassScroll.content.anchoredPosition = new Vector2(0f, tick % 3 * view.ClassPitch);
            }

            if (withReads)
            {
                Assert.That(view, Is.Not.Null, "the tavern opened");
                Assert.That(windows.IsOpen(WindowId.Tavern), Is.True, "and stayed open in the village");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunNewGame(bool withReads)
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var screen = container.Resolve<NewGameScreen>();
            // As the save's session does after a load that brought no character.
            container.Resolve<LoadStatus>().Finish(true);
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                foreach (var loop in loops)
                {
                    loop.LateTick();
                }

                Assert.That(screen.IsOpen, Is.True, "the creation screen is there");
                var view = screen.View!;
                switch (tick % 6)
                {
                    case 0:
                        view.Cards[tick / 6 % view.Cards.Count].Button.onClick.Invoke();
                        break;
                    case 1:
                        view.LookRows.Bodies[tick / 6 % 2].onClick.Invoke();
                        break;
                    case 2:
                        view.LookRows.HairRight.onClick.Invoke();
                        view.LookRows.BeardRight.onClick.Invoke();
                        break;
                    case 3:
                        view.Die.onClick.Invoke();
                        break;
                    case 4:
                        view.LookRows.RandomLook.onClick.Invoke();
                        break;
                    default:
                        view.Name.Field.text = "  Zed  ";
                        break;
                }
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunTavernLooks(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            sim.Observe(Entity.Null);
            sim.Tick();
            for (int i = 0; i < stage.Config.TavernRows + 2; i++)
            {
                sim.Hire($"Hero{i}", "warrior");
            }

            sim.CreateGroup(sim.FindCharacter("Hero0"), sim.FindCharacter("Hero1"));
            var windows = container.Resolve<WindowStack>();
            TavernView? view = null;
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    windows.Open(WindowId.Tavern);
                    view = stage.Canvas.GetComponentInChildren<TavernView>();
                    view.Tabs[(int)TavernTab.Looks].onClick.Invoke();
                    continue;
                }

                var rows = view!.HubRows.Where(row => row.gameObject.activeSelf).ToArray();
                rows[tick % rows.Length].Button.onClick.Invoke();
                var swatches = view.LookRows.Swatches.Where(swatch => swatch.gameObject.activeSelf).ToArray();
                switch (tick % 7)
                {
                    case 0:
                        view.LookRows.Bodies[tick / 7 % 2].onClick.Invoke();
                        break;
                    case 1:
                        view.LookRows.HairRight.onClick.Invoke();
                        view.LookRows.HairLeft.onClick.Invoke();
                        view.LookRows.HairLeft.onClick.Invoke();
                        break;
                    case 2:
                        view.LookRows.BeardRight.onClick.Invoke();
                        view.LookRows.BeardLeft.onClick.Invoke();
                        break;
                    case 3:
                        swatches[tick % swatches.Length].Button.onClick.Invoke();
                        break;
                    case 4:
                        view.LookRows.RandomLook.onClick.Invoke();
                        break;
                    case 5:
                        view.Reset.onClick.Invoke();
                        break;
                    default:
                        view.Tabs[(int)TavernTab.Hire].onClick.Invoke();
                        view.Tabs[(int)TavernTab.Looks].onClick.Invoke();
                        break;
                }

                view.HubScroll.content.anchoredPosition = new Vector2(0f, tick % 3 * view.HubPitch);
            }

            if (withReads)
            {
                Assert.That(view, Is.Not.Null, "the tavern opened");
                Assert.That(view!.Tab, Is.EqualTo(TavernTab.Looks));
                Assert.That(windows.IsOpen(WindowId.Tavern), Is.True, "and stayed open in the village");
            }

            return new SimStateHasher().Hash(sim);
        }

        private ulong RunDismantle(bool withReads)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var loop = loops.OfType<PresentationLoop>().Single();
            var uiLoop = loops.OfType<UiLoop>().Single();
            var confirm = container.Resolve<ConfirmDialog>();
            sim.Observe(Entity.Null);
            sim.Tick();
            sim.TakeQuest("tail_collector");
            var stash = sim.InventoryOf(sim.Stash);
            string[] keys = { "iron_sword", "great_axe", "rat_tail", "long_sword", "iron_helmet", "rusty_sword" };
            for (int slot = 0; slot < 60; slot++)
            {
                sim.Put(stash, slot, keys[slot % keys.Length], 1, isLocked: slot % 7 == 0);
            }

            var windows = container.Resolve<WindowStack>();
            ForgeView? view = null;
            var right = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                if (!withReads)
                {
                    continue;
                }

                loop.LateTick();
                uiLoop.LateTick();
                if (tick == 0)
                {
                    windows.Open(WindowId.Forge);
                    view = stage.Canvas.GetComponentInChildren<ForgeView>();
                    view.Tabs[(int)ForgeTab.Dismantle].onClick.Invoke();
                    continue;
                }

                var grid = view!.DismantleGrid.Views.Where(slot => slot.gameObject.activeSelf).ToArray();
                var lines = view.DismantleList.Views.Where(slot => slot.gameObject.activeSelf && !slot.Item.IsNone).ToArray();
                switch (tick % 6)
                {
                    case 0 when grid.Length > 0:
                        grid[tick % grid.Length].Slot.OnPointerClick(right);
                        break;
                    case 1 when lines.Length > 0:
                        lines[0].Slot.OnPointerClick(right);
                        break;
                    case 2:
                        view.Dismantle.onClick.Invoke();
                        if (confirm.IsOpen)
                        {
                            confirm.NoButton.onClick.Invoke();
                        }

                        break;
                    case 3:
                        view.DismantleSearch.Field.text = tick % 4 == 3 ? "sword" : "";
                        break;
                    case 4 when tick % 50 == 4:
                        view.DismantleReset.onClick.Invoke();
                        break;
                }

                view.DismantleScroll.content.anchoredPosition = new Vector2(0f, tick % 3 * view.SlotPitch);
                view.DismantleListScroll.content.anchoredPosition = new Vector2(0f, tick % 2 * view.SlotPitch);
            }

            if (withReads)
            {
                Assert.That(view, Is.Not.Null, "the forge opened");
                Assert.That(windows.IsOpen(WindowId.Forge), Is.True, "and stayed open in the village");
                Assert.That(view!.Tab, Is.EqualTo(ForgeTab.Dismantle));
            }

            return new SimStateHasher().Hash(sim);
        }

        /// <summary>The screen point of the middle of a tavern strip on the drawn village.</summary>
        private Vector2 TavernOnScreen(LocationMap map, PresentationRig rig)
        {
            foreach (var cell in map.Walls.cellBounds.allPositionsWithin)
            {
                // Unity's null check: a block's missing sprite is no strip.
                if (map.Walls.GetTile(cell) is MapTile { Building: BuildingKind.Tavern } tile && tile.sprite != null)
                {
                    return rig.Scene.Camera.WorldToScreenPoint(map.Walls.GetCellCenterWorld(cell) + tile.sprite.bounds.center);
                }
            }

            Assert.Fail("no tavern drawn");
            return default;
        }

        /// <summary>The test content with a shot that bursts, so it is aimed.</summary>
        private ContentDefinitions BurstingShot()
        {
            var content = new ShootContent().Add(new TestContent().Create());
            content.Skills.Find(skill => skill.Key == ShootContent.Shoot).AreaRadius = 1f;
            return content;
        }

        /// <summary>The test content with a plain shot at one enemy, and a heal and a gift of mana for one ally.</summary>
        private ContentDefinitions UnitSkills()
        {
            var content = new ShootContent().Add(new TestContent().Create(), range: 100f);
            content.Skills.Add(new SkillDefinition { Key = Mend, Target = SkillTarget.Ally, Range = 3f, CooldownTicks = 30, HealPercent = 10 });
            return new ManaTransferContent().Add(content);
        }

        /// <summary>The test content with a shipped NPC on the field, beside the entry, who speaks to everyone near, and an open passage.</summary>
        private ContentDefinitions WithSoldier()
        {
            var content = new TestContent().Create();
            var field = content.Locations.Find(location => location.Key == "field");
            field.Npcs.Add(new NpcDefinition { Key = "soldier_road", Cell = new int2(4, 1), Faces = new float2(-1f, 0f) });
            field.Passages.Add(new PassageDefinition { Position = new float2(6.5f, 1.5f), Area = new PassageArea { Min = new float2(6f, 1f), Size = new float2(1f, 1f) }, Target = "arena" });
            return content;
        }

        /// <summary>The test content with a stun and the charge.</summary>
        private ContentDefinitions ControlSkills()
        {
            return new ChargeContent().Add(new StunContent().Add(new TestContent().Create()));
        }

        /// <summary>Before a tick: every <see cref="ControlTicks"/> the hero is stunned, and half of that later every living enemy is pushed.</summary>
        private void QueueControl(SimTestWorld sim, Entity hero, int tick)
        {
            if (tick % ControlTicks == 0)
            {
                sim.Queue(new ApplyEffectRequest { Target = hero, EffectId = new ContentId(StunContent.Stunned), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            }
            else if (tick % ControlTicks == ControlTicks / 2)
            {
                using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<EnemyUnit>().WithDisabled<Dead>().Build(sim.EntityManager);
                using var enemies = query.ToEntityArray(Allocator.Temp);
                foreach (var enemy in enemies)
                {
                    sim.Queue(new PushRequest { Target = enemy, Source = hero, Direction = new float2(0f, 1f), Distance = 1f });
                }
            }
        }

        /// <summary>After a tick, as the reads of its frame find them.</summary>
        private void NoteControl(SimTestWorld sim, Entity hero, ref ControlSeen seen)
        {
            using var pushed = new EntityQueryBuilder(Allocator.Temp).WithAll<EnemyUnit, Push>().Build(sim.EntityManager);
            seen.IsHeroStunned |= sim.EntityManager.IsComponentEnabled<Stunned>(hero);
            seen.IsEnemyPushed |= !pushed.IsEmpty;
            seen.IsHeroCharging |= sim.EntityManager.IsComponentEnabled<Charge>(hero);
        }

        /// <summary>
        /// A warrior on autobattle in the watched field; with reads, the whole presentation loop, the UI loop and the dev tools with
        /// the open Debug window run around every tick. The state hash at the end.
        /// </summary>
        private ulong RunWatchedField(bool withReads, bool killsMember = false, bool isManual = false, bool readsLocations = false, bool readsPanel = false, bool readsWindow = false, bool readsSettings = false, bool hasHubGroup = false, bool hasEffect = false, bool readsInventory = false, bool readsSkillsAndStats = false, bool readsEnhancement = false, bool readsHandOver = false, bool readsPaths = false, bool wearsSet = false, bool showsDetails = false, bool aims = false, bool raisesMember = false, string? unitSkill = null, bool hasControl = false, bool aimsFromBag = false)
        {
            using var sim = new SimTestWorld(wearsSet ? new ClothSetContent().Create() : aims ? BurstingShot() : raisesMember ? new ReviveContent().Add(new TestContent().Create()) : unitSkill != null ? UnitSkills() : hasControl ? ControlSkills() : hasHubGroup ? new TestContent().AddDen(WithSoldier()) : WithSoldier(), seed: 3);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            if (readsWindow || readsSettings || readsInventory || readsSkillsAndStats || readsEnhancement)
            {
                stage.UseShippedWindows();
            }

            var config = ScriptableObject.CreateInstance<DevToolsConfig>();
            EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath), config);
            var builder = new GameContainer(sim, rig, stage).Builder;
            new DevToolsInstaller(config).Install(builder);
            builder.RegisterInstance<ITimeScale>(new RecordingTimeScale());
            using var container = builder.Build();
            try
            {
                var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
                var loop = loops.OfType<PresentationLoop>().Single();
                var uiLoop = loops.OfType<UiLoop>().Single();
                var tools = container.Resolve<IReadOnlyList<ITickable>>().OfType<DebugTools>().Single();
                if (withReads)
                {
                    tools.Start();
                    container.Resolve<WindowStack>().Open(WindowId.Debug);
                }

                var hero = sim.Hire("hero", "warrior");
                if (wearsSet)
                {
                    sim.Equip(hero, "cloth_gloves", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Gloves));
                    sim.Equip(hero, "cloth_boots", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Boots));
                }

                var member = killsMember ? sim.Hire("member", "warrior") : Entity.Null;
                var group = killsMember ? sim.CreateGroup(hero, member) : sim.CreateGroup(hero);
                sim.SendGroup(group, "field");
                if (hasHubGroup)
                {
                    sim.CreateGroup(sim.Hire("reserve", "warrior"));
                    sim.Give(sim.Stash, TestContent.DenKey, 2);
                }

                var bag = sim.InventoryOf(hero);
                // No enemy drops it, so it isn't taken for loot.
                var carried = new ContentId("armor_scroll");
                sim.Put(bag, 2, "armor_scroll", 1);
                if (readsEnhancement)
                {
                    sim.Put(bag, 0, "iron_sword", 1);
                    sim.Put(bag, 1, "weapon_scroll", 1);
                }

                sim.Observe(group);
                if (isManual)
                {
                    sim.SetControlMode(hero, ControlMode.Manual);
                }

                if (aims)
                {
                    sim.SetKnownLevel(hero, ShootContent.Shoot, 1);
                    sim.PutOnBar(hero, 0, ShootContent.Shoot);
                }

                if (unitSkill != null)
                {
                    sim.SetKnownLevel(hero, unitSkill, 1);
                    sim.PutOnBar(hero, 0, unitSkill);
                }

                if (hasControl)
                {
                    sim.SetKnownLevel(hero, ChargeContent.Charge, 1);
                    sim.PutOnBar(hero, 0, ChargeContent.Charge, isLooped: true);
                }

                if (raisesMember)
                {
                    sim.SetKnownLevel(hero, ReviveContent.Resurrection, 1);
                    sim.PutOnBar(hero, 0, ReviveContent.Resurrection);
                    // Without it the aiming ends.
                    sim.Equip(hero, ReviveContent.Staff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
                    // It dies where both came in, in the hero's reach.
                    sim.SetControlMode(member, ControlMode.Manual);
                }

                var scroll = new ContentId(ReviveContent.Scroll);
                if (aimsFromBag)
                {
                    sim.Put(bag, 3, ReviveContent.Scroll, 1);
                }

                if (readsPaths)
                {
                    container.Resolve<GameSettings>().Paths = PathDisplay.All;
                }

                using var input = new EditModeInput();
                if (showsDetails)
                {
                    var place = new float2(12.5f, 12.5f);
                    sim.DropItem("rat_tail", 3, "field", place);
                    if (withReads)
                    {
                        // The generated Dispose, which the container calls, destroys its asset as in play mode.
                        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("^PitControls: Destroy may not be called from edit mode"));
                        container.Resolve<Controls>().Start();
                        container.Resolve<GameSettings>().HealthBars = HealthBarDisplay.KeyOnly;
                        rig.Scene.Camera.transform.position = rig.Scene.ViewRoot.TransformPoint(new IsoProjection(rig.Scene).ToView(place)) + new Vector3(0f, 0f, -10f);
                        input.Press(Key.LeftAlt);
                    }
                }

                int mostPaths = 0;
                int mostNames = 0;
                int mostRising = 0;
                int picks = 0;
                int bagAims = 0;
                int outlines = 0;
                int names = 0;
                int rings = 0;
                int entries = 0;
                int refusals = 0;
                int entryRefusals = 0;
                var control = default(ControlSeen);
                var handOvers = new List<HandOver>();
                for (int tick = 0; tick < Ticks; tick++)
                {
                    if (killsMember && tick == KillTick)
                    {
                        sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = member, Amount = PointReads.Hundredths(100000) });
                    }

                    if (raisesMember && tick == RaiseTick)
                    {
                        sim.Queue(new ReviveRequest { Character = member, Percent = 30 });
                        // So that it fights on once it stands.
                        sim.Queue(new SetControlModeRequest { Character = member, Mode = ControlMode.Auto });
                    }

                    if (hasEffect && tick % EffectTicks == 0)
                    {
                        sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new ApplyEffectRequest { Target = hero, EffectId = new ContentId("battle_cry_fx"), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
                    }

                    if (hasControl)
                    {
                        QueueControl(sim, hero, tick);
                    }

                    if (withReads)
                    {
                        tools.Tick();
                    }

                    sim.Tick();
                    if (hasControl)
                    {
                        NoteControl(sim, hero, ref control);
                    }

                    if (withReads)
                    {
                        loop.LateTick();
                        uiLoop.LateTick();
                        if ((readsWindow || readsSettings) && tick == 0)
                        {
                            container.Resolve<WindowStack>().Open(WindowId.Groups);
                        }
                        else if (aims && tick == 0)
                        {
                            container.Resolve<Aiming>().Begin(hero, 0, new SkillBarSlot { SkillId = new ContentId(ShootContent.Shoot) });
                        }
                        else if (readsInventory && tick == 0)
                        {
                            container.Resolve<WindowStack>().Open(WindowId.Inventory, hero);
                        }
                        else if (readsSkillsAndStats && tick == 0)
                        {
                            container.Resolve<WindowStack>().Open(WindowId.Skills, hero);
                            container.Resolve<WindowStack>().Open(WindowId.Stats, hero);
                        }
                        else if (readsEnhancement && tick == 0)
                        {
                            container.Resolve<WindowStack>().Open(WindowId.Inventory, hero);
                            container.Resolve<EnhancementChoice>().SetScroll(new DragPayload(hero, bag, 1, new ContentId("weapon_scroll"), Entity.Null));
                            container.Resolve<WindowStack>().Open(WindowId.Enhancement, hero);
                        }
                        else if (readsEnhancement && tick == 1)
                        {
                            var from = stage.Canvas.GetComponentInChildren<InventoryView>().Bag[0].Slot.gameObject;
                            var to = stage.Canvas.GetComponentInChildren<EnhancementView>().ItemSlot.Slot.gameObject;
                            ExecuteEvents.Execute(from, new PointerEventData(null), ExecuteEvents.beginDragHandler);
                            ExecuteEvents.Execute(to, new PointerEventData(null), ExecuteEvents.dropHandler);
                            ExecuteEvents.Execute(from, new PointerEventData(null) { pointerCurrentRaycast = new RaycastResult { gameObject = to } }, ExecuteEvents.endDragHandler);
                        }
                        else if (readsSettings && tick == 2)
                        {
                            stage.Canvas.GetComponentInChildren<GroupsWindowView>().Tiles[hasHubGroup ? 1 : 0].Control.onClick.Invoke();
                        }
                        else if (readsSettings && hasHubGroup && tick == 4)
                        {
                            stage.Canvas.GetComponentInChildren<GroupsWindowView>().Settings.SendButton.onClick.Invoke();
                        }
                        else if (readsWindow && tick == 2 * KillTick)
                        {
                            stage.Canvas.GetComponentInChildren<GroupsWindowView>().AddTile.Control.onClick.Invoke();
                        }

                        if (readsLocations)
                        {
                            Assert.That(container.Resolve<SendableLocations>().All, Is.Not.Empty);
                        }

                        if (readsHandOver)
                        {
                            handOvers.Add(container.Resolve<HandOverReach>().Check(member, ContainerKind.Inventory, hero));
                        }

                        var bodies = container.Resolve<Bodies>();
                        mostRising = Mathf.Max(mostRising, bodies.RisingCount);
                        if (raisesMember && bodies.TryGetView(sim.EntityManager.GetComponentData<Fallen>(member).Body, out var lying))
                        {
                            var cursor = rig.ToScreen(rig.FigureMiddle(lying));
                            var aiming = container.Resolve<Aiming>();
                            if (aimsFromBag && container.Resolve<WorldPointer>().HasBodyToRaise())
                            {
                                container.Resolve<BagUse>().Use(hero, scroll);
                                bagAims += aiming.IsFromBag(hero, scroll) ? 1 : 0;
                            }
                            else if (!aimsFromBag && !aiming.IsOn)
                            {
                                // For the next frame, as the cursor.
                                aiming.Begin(hero, 0, new SkillBarSlot { SkillId = new ContentId(ReviveContent.Resurrection) });
                            }

                            picks += container.Resolve<WorldPointer>().TryPickBody(cursor, out _) ? 1 : 0;
                            names += container.Resolve<AimedUnitReader>().TryRead(cursor, out _, out _) ? 1 : 0;
                            aiming.Point(cursor, isOverUi: false);
                            rings += container.Resolve<AimShape>().IsShown ? 1 : 0;
                            outlines += container.Resolve<AimedUnitHighlight>().Shown == member ? 1 : 0;
                            entries += aiming.HoveredMember == member && container.Resolve<AimedUnitHighlight>().Shown == member ? 1 : 0;
                            // Every other frame by its entry on the group panel instead of the cursor.
                            aiming.PointAtMember(tick % 2 == 0 ? member : Entity.Null);
                        }

                        if (unitSkill != null)
                        {
                            var aiming = container.Resolve<Aiming>();
                            var wanted = unitSkill == ShootContent.Shoot ? TeamKind.Enemies : TeamKind.Players;
                            foreach (var unit in container.Resolve<UnitViews>().Visible)
                            {
                                if (unit.Team == wanted)
                                {
                                    // For the next frame.
                                    aiming.Point(rig.ToScreen(unit.PickBounds.center), isOverUi: false);
                                    break;
                                }
                            }

                            if (!aiming.IsOn)
                            {
                                aiming.Begin(hero, 0, new SkillBarSlot { SkillId = new ContentId(unitSkill) });
                            }

                            rings += container.Resolve<AimShape>().IsShown ? 1 : 0;
                            outlines += container.Resolve<AimedUnitHighlight>().Shown != Entity.Null ? 1 : 0;
                            if (wanted == TeamKind.Players)
                            {
                                var reader = container.Resolve<AimedUnitReader>();
                                reader.TryRead(aiming.Cursor, out _, out string? refusal);
                                refusals += refusal == HandUseRefusal.KnowsSkill ? 1 : 0;
                                reader.TryRead(aiming.HoveredMember, out _, out string? entryRefusal);
                                entryRefusals += entryRefusal == HandUseRefusal.KnowsSkill ? 1 : 0;
                                entries += aiming.HoveredMember == hero && container.Resolve<AimedUnitHighlight>().Shown == hero ? 1 : 0;
                                aiming.PointAtMember(tick % 2 == 0 ? hero : Entity.Null);
                            }
                        }

                        mostPaths = Mathf.Max(mostPaths, container.Resolve<PathLines>().Count);
                        mostNames = Mathf.Max(mostNames, container.Resolve<LootLabels>().Count);
                    }
                }

                if (hasControl)
                {
                    Assert.That((control.IsHeroStunned, control.IsEnemyPushed, control.IsHeroCharging), Is.EqualTo((true, true, true)), "the hero stunned, an enemy pushed, the hero charging");
                }

                if (withReads)
                {
                    Assert.That(container.Resolve<UnitViews>().Visible.Count, Is.GreaterThan(0), "the views drew something");
                    Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(hero), "the hero was selected");
                    Assert.That(container.Resolve<BottomBarReader>().Snapshot.Value.Character, Is.EqualTo(hero), "the bar shows the hero");
                    Assert.That(container.Resolve<RosterReader>().Snapshot.Value.Members[0].Character, Is.EqualTo(hero), "the roster lists the hero");
                    Assert.That(container.Resolve<ContentFacts>().Skill(new ContentId("battle_cry")), Is.Not.Empty, "the UI read what the skills give");
                    if (aims)
                    {
                        Assert.That(container.Resolve<AimShape>().Rebuilds, Is.GreaterThan(0), "the shape was drawn");
                    }

                    if (showsDetails)
                    {
                        Assert.That(container.Resolve<FieldDetails>().IsShown, Is.True, "the details were shown");
                        Assert.That(container.Resolve<UnitViews>().TryGetView(hero, out var heroView) && heroView.IsHealthBarShown, Is.True, "and the bars");
                        Assert.That(mostNames, Is.GreaterThan(0), "and the loot named");
                    }

                    if (readsPanel)
                    {
                        var panel = container.Resolve<GroupPanelView>();
                        Assert.That(panel.Groups, Is.Not.Empty, "the panel drew");
                        var entry = panel.Groups[0];
                        Assert.That(entry.Group, Is.EqualTo(group), "the panel shows the group");
                        Assert.That(entry.Frame.sprite, Is.SameAs(entry.Watched), "as the watched one");
                        Assert.That(entry.Members[1].Dead.enabled, Is.True, "its dead member marked");
                        Assert.That(entry.EffectRows[0].Icons.Any(icon => icon.gameObject.activeInHierarchy), Is.True, "its living one's effect shown");
                    }

                    if (readsWindow)
                    {
                        var window = stage.Canvas.GetComponentInChildren<GroupsWindowView>();
                        Assert.That(window.Tiles[0].Group, Is.EqualTo(group), "the window shows the group");
                        Assert.That(window.Tiles[0].Dead.enabled, Is.True, "with its dead member");
                        Assert.That(window.Create.isActiveAndEnabled, Is.True, "and its create view");
                    }

                    if (readsEnhancement)
                    {
                        var enhancement = stage.Canvas.GetComponentInChildren<EnhancementView>();
                        Assert.That(enhancement.ItemName.text, Is.EqualTo("Iron sword"), "the window shows the sword");
                        Assert.That(enhancement.ScrollSlot.Item.Id, Is.EqualTo(new ContentId("weapon_scroll")), "and the scroll");
                        Assert.That(enhancement.EnhanceButton.interactable, Is.True, "to enhance it with");
                    }

                    if (readsInventory)
                    {
                        var inventory = stage.Canvas.GetComponentInChildren<InventoryView>();
                        Assert.That(inventory.Bag.Any(slot => !slot.Item.IsNone && slot.Item.Id != carried), Is.True, "the window shows the loot");
                        Assert.That(inventory.Portrait.Layers[0].enabled, Is.True, "and the hero");
                    }

                    if (readsSkillsAndStats)
                    {
                        var skills = stage.Canvas.GetComponentInChildren<SkillsView>();
                        Assert.That(skills.Rows, Is.Not.Empty, "the skills are listed");
                        var stats = stage.Canvas.GetComponentInChildren<StatsView>();
                        Assert.That(container.Resolve<RosterReader>().Snapshot.Value.TryFindCharacter(hero, out var listed), Is.True);
                        Assert.That(stats.Level.text, Is.EqualTo($"Level {listed.Level}"), "the stats follow the fight");
                        Assert.That(stats.Xp.text, Is.EqualTo($"{listed.Xp}/{listed.XpToNext}"));
                    }

                    if (readsSettings && hasHubGroup)
                    {
                        var locations = stage.Canvas.GetComponentInChildren<GroupsWindowView>().Locations;
                        Assert.That(locations.isActiveAndEnabled, Is.True, "the locations are open");
                        Assert.That(locations.Rows.Single(row => row.Location.NeedsKey).Key.text, Does.EndWith(": 2"), "and listed, the den's keys counted");
                    }
                    else if (readsSettings)
                    {
                        var settings = stage.Canvas.GetComponentInChildren<GroupsWindowView>().Settings;
                        Assert.That(settings.isActiveAndEnabled, Is.True, "the settings are open");
                        Assert.That(settings.Members.Rows[0].Drawn.Character, Is.EqualTo(hero), "and list the hero");
                        Assert.That(settings.Members.Rows[1].Drawn.IsDead, Is.True, "and its dead member");
                    }

                    if (readsPaths)
                    {
                        Assert.That(mostPaths, Is.EqualTo(2), "both members' paths were drawn at once");
                    }

                    if (readsHandOver)
                    {
                        Assert.That(handOvers, Has.Count.EqualTo(Ticks), "the reach was asked every frame");
                        Assert.That(handOvers[handOvers.Count - 1], Is.EqualTo(HandOver.NotHere), "and saw the member die");
                    }

                    var debug = stage.Canvas.GetComponentInChildren<DebugView>();
                    Assert.That(debug.Status.text, Is.EqualTo($"Tick {sim.CurrentTick}"), "the Debug window was open and drawn");
                    Assert.That(debug.CharacterName.text, Is.EqualTo("hero"), "with the hero");
                    string carriedLine = $"{container.Resolve<ContentAssetIndex>().ItemName(carried)} \u00d71";
                    Assert.That(debug.Bag.Rows.Where(row => row.gameObject.activeSelf).Select(row => row.Text.text), Has.Member(carriedLine), "and its bag");
                    Assert.That(container.Resolve<RosterReader>().Snapshot.Value.TryFindCharacter(hero, out var heroRow), Is.True);
                    Assert.That(isManual || heroRow.Xp > 0 || heroRow.Level > 1, Is.True, "the hero fought while read");
                    if (unitSkill != null)
                    {
                        Assert.That(rings, Is.GreaterThan(0), "the reach was drawn");
                        bool isRefused = unitSkill == ManaTransferContent.Transfer;
                        Assert.That(outlines > 0, Is.Not.EqualTo(isRefused), "somebody was outlined, but nobody who may not get it");
                        Assert.That(entries > 0, Is.EqualTo(unitSkill == Mend), "a healed one by its entry too");
                        Assert.That((refusals > 0, entryRefusals > 0), Is.EqualTo((isRefused, isRefused)), "one who knows the skill was refused, by its entry too");
                    }

                    if (raisesMember)
                    {
                        Assert.That(picks, Is.GreaterThan(0), "the body was under the cursor");
                        Assert.That(bagAims > 0, Is.EqualTo(aimsFromBag), "the scroll was aimed from the bag");
                        Assert.That(names, Is.GreaterThan(0), "and named by the aimed slot");
                        Assert.That(rings, Is.GreaterThan(0), "whose reach was drawn");
                        Assert.That(outlines, Is.GreaterThan(0), "and outlined");
                        Assert.That(entries, Is.GreaterThan(0), "by its entry too");
                        Assert.That(mostRising, Is.EqualTo(1), "and got up");
                    }
                    else if (killsMember)
                    {
                        Assert.That(container.Resolve<Bodies>().Count, Is.EqualTo(1), "the dead member's body is drawn");
                    }
                }

                return new SimStateHasher().Hash(sim);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
