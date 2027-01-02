using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Settings;
using Pit.Presentation.Spells;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    public sealed class PresentationLoopTests
    {
        [Test]
        public void Loop_SendsEverySliderEditOncePerFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var heal = container.Resolve<HealThresholdEdits>();
            var mana = container.Resolve<ManaThresholdEdits>();
            var search = container.Resolve<SearchRadiusEdits>();
            var hero = sim.Hire("hero", "warrior");

            heal.Want(hero, 30);
            mana.Want(hero, 20);
            search.Want(hero, 7f);
            loop.LateTick();
            Assert.That(ThresholdsAsked(sim), Is.EquivalentTo(new[] { (ThresholdKind.Heal, 30), (ThresholdKind.Mana, 20) }));
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));

            heal.Want(hero, 35);
            mana.Want(hero, 25);
            search.Want(hero, 8f);
            loop.LateTick();
            Assert.That(ThresholdsAsked(sim), Has.Length.EqualTo(2), "none more in this tick");
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));

            sim.Tick();
            loop.LateTick();
            Assert.That(ThresholdsAsked(sim), Is.EquivalentTo(new[] { (ThresholdKind.Heal, 35), (ThresholdKind.Mana, 25) }), "the newest");
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));
        }

        /// <summary>
        /// One frame with Alt held: the key is read before the names are drawn, and after the watched location; the icons are
        /// drawn before the names, which keep clear of them.
        /// </summary>
        [Test]
        public void Loop_AltHeld_NamesTheLootInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var input = new EditModeInput();
            // The generated Dispose, which the container calls, destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var labels = container.Resolve<LootLabels>();
            container.Resolve<Controls>().Start();
            var place = new float2(12.5f, 12.5f);
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.Tick();
            sim.DropItem("rat_tail", 1, "field", place);
            // Up the screen, where the first one's name would stand.
            sim.DropItem("rat_tail", 1, "field", place + 0.5f);
            rig.Scene.Camera.transform.position = rig.Scene.ViewRoot.TransformPoint(new IsoProjection(rig.Scene).ToView(place)) + new Vector3(0f, 0f, -10f);

            input.Press(Key.LeftAlt);
            loop.LateTick();

            Assert.That(labels.Count, Is.EqualTo(2));
            var sprites = rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>();
            var icons = sprites.Where(sprite => sprite.name == "Icon").ToList();
            Assert.That(icons, Has.Count.EqualTo(2), "precondition: both icons drawn");
            foreach (var plate in sprites.Where(sprite => sprite.name == "Plate"))
            {
                Assert.That(icons.Any(icon => icon.bounds.Intersects(plate.bounds)), Is.False, "a name covers an icon");
            }
        }

        /// <summary>
        /// Everything but the drawn map is at the new place in the frame of the switch: the units, the selection, the camera's target. The
        /// map waits for the black frame. Dark at once, so the frames' real lengths don't matter.
        /// </summary>
        [Test]
        public void Loop_Switch_OnlyTheMapWaitsForTheDark()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var fade = container.Resolve<SwitchFade>();
            var map = container.Resolve<MapView>();
            sim.Tick();
            loop.LateTick();
            Assert.That(map.Instance != null, Is.True, "precondition: the village is drawn");
            rig.Config.VillageFade = new FadeTimes { OutSeconds = 0f, InSeconds = 100f };
            // Away from both entries, which lie on the same spot of these maps.
            rig.Scene.CameraTarget.position = new Vector3(3f, 3f, 0f);

            var (hero, _) = SendHeroToRat(sim);
            loop.LateTick();

            Assert.That(fade.HoldsMap, Is.True, "precondition: the first black frame");
            Assert.That(map.Instance == null, Is.True);
            Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(hero));
            Assert.That(container.Resolve<UnitViews>().TryGetViewPosition(hero, out var heroView), Is.True);
            Assert.That(rig.Scene.CameraTarget.position, Is.EqualTo(rig.Scene.ViewRoot.TransformPoint(heroView)), "the camera goes to the hero");

            loop.LateTick();

            Assert.That(map.Instance != null, Is.True, "in the next one");
            Assert.That(fade.Darkness, Is.EqualTo(1f), "which is still black");
        }

        /// <summary>Before the first frame, not at the entry into a location: that frame is long enough.</summary>
        [Test]
        public void Start_FillsTheHitPools_NothingShown()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);

            container.Resolve<IReadOnlyList<IStartable>>().OfType<HitPrewarm>().Single().Start();

            var viewRoot = rig.Scene.ViewRoot;
            int count = rig.Config.HitNumberPrewarm + rig.Config.HitEffectPrewarm;
            Assert.That(viewRoot.childCount, Is.EqualTo(count));
            Assert.That(viewRoot.Cast<Transform>().Any(view => view.gameObject.activeSelf), Is.False);
            LoopOf(container).LateTick();
            Assert.That(viewRoot.childCount, Is.EqualTo(count), "and no more in the first frame");
            Assert.That(viewRoot.Cast<Transform>().Any(view => view.gameObject.activeSelf), Is.False);
        }

        /// <summary>An exception here would keep every later entry point from starting, for a warm-up the game can do without.</summary>
        [Test]
        public void Start_WithoutHitPipelines_StillFillsTheHitPools()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            rig.Config.HitPipelines = null!;
            using var container = BuildContainer(sim, rig);
            var prewarm = container.Resolve<IReadOnlyList<IStartable>>().OfType<HitPrewarm>().Single();

            Assert.That(prewarm.Start, Throws.Nothing);

            Assert.That(rig.Scene.ViewRoot.childCount, Is.EqualTo(rig.Config.HitNumberPrewarm + rig.Config.HitEffectPrewarm));
        }

        /// <summary>That it moves, with the game paused too: PlantShaderTests (PlayMode), where frames have a length.</summary>
        [Test]
        public void Loop_SyncsTheWind()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            rig.Config.LightWindStrength = 0.3f;

            LoopOf(container).LateTick();

            Assert.That(container.Resolve<Wind>().PlantMaterial.GetFloat("_WindStrength"), Is.EqualTo(0.3f));
        }

        [Test]
        public void Loop_BuildsTheMeadowInView()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var maps = new TestMaps();
            using var container = BuildContainer(sim, rig);
            var map = maps.Create(new int2(6, 6));
            maps.Paint(map.Decor, new int2(2, 2), maps.CreateMeadowTile("grass_tile", 70, 22));
            var meadows = container.Resolve<MeadowStrips>();
            meadows.Draw(map);

            LoopOf(container).LateTick();

            Assert.That(new MeadowMeshes(map).Count, Is.EqualTo(1));
            meadows.Clear();
        }

        /// <summary>The loop says which frames have a tick: a meadow beside the screen waits for the one after.</summary>
        [Test]
        public void Loop_TickFrame_NoMeadowBuiltAhead()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var maps = new TestMaps();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            // What is watched from the first tick on is drawn before the test's map.
            sim.Tick();
            loop.LateTick();
            // One without a tick: the next one with a tick may wait.
            loop.LateTick();
            var map = maps.Create(new int2(20, 20));
            // A little above the top of the screen, which is over the map's first cell.
            maps.Paint(map.Decor, new int2(14, 14), maps.CreateMeadowTile("grass_tile", 70, 22));
            var meadows = container.Resolve<MeadowStrips>();
            meadows.Draw(map);
            rig.Scene.Camera.transform.position = new Vector3(0f, 0f, -10f);
            rig.Scene.Camera.orthographicSize = 5f;
            rig.Scene.CameraTarget.position = Vector3.zero;

            sim.Tick();
            loop.LateTick();
            Assert.That(new MeadowMeshes(map).Count, Is.Zero, "in the frame with the tick");

            loop.LateTick();
            Assert.That(new MeadowMeshes(map).Count, Is.EqualTo(1), "in the next one");
            meadows.Clear();
        }

        /// <summary>
        /// The camera's target first, then the meadows, then the press: on a map just entered, whose hero is far from where the
        /// camera stood, one frame has the grass there, already pressed.
        /// </summary>
        [Test]
        public void Loop_FieldEntered_GrassStandsPressedAroundTheHeroInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var (hero, _) = SendHeroToRat(sim);
            var cell = FarthestMeadowCell(rig);
            var place = new float2(cell.x + 0.5f, cell.y + 0.5f);
            sim.Teleport(hero, place);
            var feet = ((float3)container.Resolve<IsoProjection>().ToView(place)).xy;
            var screen = rig.Scene.ScreenRect();
            Assert.That(feet.y, Is.GreaterThan(screen.yMax + 2f * screen.height), "precondition: not even built ahead from where the camera stands");

            LoopOf(container).LateTick();

            var drawn = new MeadowMeshes(container.Resolve<MapView>().Instance!);
            Assert.That(drawn.Near.Concat(drawn.Wide).SelectMany(strip => strip.Clumps).Any(clump => clump.Cell == cell), Is.True, "the grass is built there");
            var press = container.Resolve<GrassPress>();
            Assert.That(new PressedGrass(press.Numbers, rig.Config).LossAt(feet, 22f / 64f), Is.EqualTo(rig.Config.GrassPressed).Within(0.01f), "and pressed");
        }

        /// <summary>The map, the unit views, who stands, then the water: a hero that comes to the shipped field's ford wades in the frame that first draws it.</summary>
        [Test]
        public void Loop_HeroInTheFord_WadesInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var (hero, rat) = SendHeroToRat(sim);
            sim.Teleport(hero, MiddleOfFord(rig));

            LoopOf(container).LateTick();

            var units = container.Resolve<UnitViews>();
            Assert.That(units.TryGetView(hero, out var wading) && units.TryGetView(rat, out _), Is.True, "precondition: drawn");
            Assert.That((wading!.Wade?.IsShown, wading.Shadow.enabled), Is.EqualTo(((bool?)true, false)));
            Assert.That(container.Resolve<WaterSteps>().WadingCount, Is.EqualTo(1), "the rat stands ashore");
        }

        /// <summary>Behind the fade the units are in the new place before its map is: they are dry until it is drawn, and wade in the frame that draws it.</summary>
        [Test]
        public void Loop_HeroInTheFordBehindTheFade_WadesOnceTheMapIsDrawn()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var waters = container.Resolve<WaterSurface>();
            var steps = container.Resolve<WaterSteps>();
            sim.Tick();
            loop.LateTick();
            rig.Config.VillageFade = new FadeTimes { OutSeconds = 0f, InSeconds = 100f };
            var (hero, _) = SendHeroToRat(sim);
            sim.Teleport(hero, MiddleOfFord(rig));

            loop.LateTick();

            Assert.That(container.Resolve<MapView>().IsAwaited, Is.True, "precondition: the first black frame");
            var units = container.Resolve<UnitViews>();
            Assert.That(units.TryGetView(hero, out var view), Is.True, "precondition: the hero is drawn already");
            Assert.That((waters.HasShallow, steps.WadingCount, view!.Shadow.enabled), Is.EqualTo((false, 0, true)));

            loop.LateTick();

            Assert.That((waters.HasShallow, steps.WadingCount), Is.EqualTo((true, 1)));
            Assert.That(units.TryGetView(hero, out var wading), Is.True);
            Assert.That((wading!.Wade?.IsShown, wading.Shadow.enabled), Is.EqualTo(((bool?)true, false)));
        }

        /// <summary>Who stands is read after the walkers are drawn: the village's are among them in the first frame that has them.</summary>
        [Test]
        public void Loop_VillageWalkers_StandInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            sim.Hire("hero", "warrior");
            sim.Tick();

            LoopOf(container).LateTick();

            var walkers = container.Resolve<HubWalkers>().Walkers;
            Assert.That(walkers, Is.Not.Empty, "precondition: the hub is drawn");
            Assert.That(container.Resolve<Standers>().All.Select(stander => stander.View), Is.EquivalentTo(walkers.Select(walker => walker.View)));
        }

        [Test]
        public void Loop_PressesTheGrassUnderAUnit()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var maps = new TestMaps();
            using var container = BuildContainer(sim, rig);
            var (hero, _) = SendHeroToRat(sim);
            var loop = LoopOf(container);
            // The first one draws the field and moves the camera's target to the hero.
            loop.LateTick();
            var map = maps.Create(new int2(20, 20));
            var grass = maps.CreateMeadowTile("grass_tile", 70, 22);
            for (int i = 0; i < 400; i++)
            {
                maps.Paint(map.Decor, new int2(i % 20, i / 20), grass);
            }

            var meadows = container.Resolve<MeadowStrips>();
            meadows.Draw(map);
            rig.Scene.Camera.transform.position = rig.Scene.CameraTarget.position;
            loop.LateTick();
            loop.LateTick();

            var press = container.Resolve<GrassPress>();
            var feet = ((float3)container.Resolve<IsoProjection>().ToView(sim.LocalPosition(hero))).xy;
            Assert.That(new PressedGrass(press.Numbers, rig.Config).LossAt(feet, 22f / 64f), Is.GreaterThan(0.5f * rig.Config.GrassPressed));
            meadows.Clear();
        }

        /// <summary>
        /// The aiming is checked before its shape is drawn: one that ends in this loop (autobattle, death, another selected, a
        /// modal popup) isn't drawn once more. The UI runs after it, so one that Esc or the bar ends (gear, mana, cooldown) is
        /// drawn in that frame for the last time.
        /// </summary>
        [Test]
        public void Loop_DrawsTheAimedSkill_UntilTheFrameItEnds()
        {
            using var sim = new SimTestWorld(new AreaContent().Add(new TestContent().Create()), decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var shape = container.Resolve<AimShape>();
            var (hero, _) = SendHeroToRat(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            var slot = PutSweep(sim, hero);
            loop.LateTick();
            Assert.That(shape.IsShown, Is.False);

            container.Resolve<Aiming>().Begin(hero, 0, slot);
            loop.LateTick();
            Assert.That(shape.IsShown, Is.True);

            sim.SetControlMode(hero, ControlMode.Auto);
            loop.LateTick();
            Assert.That(shape.IsShown, Is.False);
        }

        /// <summary>
        /// The game's rules and its presentation together, frame by frame: an enemy and a dead member's body far out of the skill's
        /// reach are outlined, and one click there ends in the use.
        /// </summary>
        [Test]
        public void Loop_ClickOnAFarOne_WalksUpAndUsesTheSkill([Values] bool isBody)
        {
            using var sim = new SimTestWorld(new ReviveContent().Add(new TestContent().Create()));
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            sim.DisableSystem<EnemyDecisionSystem>();
            var loop = LoopOf(container);
            var place = new float2(8.5f, 8.5f);
            var (hero, member) = (sim.Hire("hero", "warrior"), sim.Hire("member", "warrior"));
            var group = sim.CreateGroup(hero, member);
            sim.SendGroup(group, "arena");
            sim.Observe(group);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetControlMode(member, ControlMode.Manual);
            string skill = isBody ? ReviveContent.Resurrection : "spark";
            var slot = new SkillBarSlot { SkillId = new ContentId(skill) };
            sim.SetKnownLevel(hero, skill, 1);
            sim.PutOnBar(hero, 0, skill);
            sim.Equip(hero, ReviveContent.Staff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            var target = isBody ? member : sim.SpawnEnemy("rat", "arena", place);
            if (isBody)
            {
                sim.Teleport(member, place);
                sim.RequestDamage(member, 100000);
            }

            sim.Tick(2);
            rig.Scene.Camera.transform.position = rig.Scene.ViewRoot.TransformPoint(container.Resolve<IsoProjection>().ToView(place)) + new Vector3(0f, 0f, -10f);
            loop.LateTick();
            var from = sim.LocalPosition(hero);
            var orders = container.Resolve<PlayerOrders>();
            container.Resolve<Aiming>().Begin(hero, 0, slot);
            var point = PointOn();
            orders.Hover(point);
            loop.LateTick();
            Assert.That(container.Resolve<AimedUnitHighlight>().Shown, Is.EqualTo(target), "outlined from afar");

            orders.Click(point);
            Assert.That(container.Resolve<Aiming>().IsOn, Is.False, "one click");

            var swing = default(Swing);
            for (int i = 0; i < 200 && swing.SkillId != slot.SkillId; i++)
            {
                sim.Tick();
                Assert.That(sim.RejectionReasons(), Is.Empty);
                loop.LateTick();
                swing = sim.EntityManager.GetComponentData<Swing>(hero);
            }

            Assert.That((swing.SkillId, swing.Target), Is.EqualTo((slot.SkillId, target)), "used on that one");
            Assert.That(math.distance(sim.LocalPosition(hero), from), Is.GreaterThan(1f), "it walked there");
            if (isBody)
            {
                sim.Tick(ReviveContent.ImpactTicks + 12);
                loop.LateTick();
                Assert.That(container.Resolve<UnitViews>().TryGetView(member, out _), Is.True, "it stands again");
            }

            Vector2 PointOn()
            {
                if (isBody)
                {
                    Assert.That(container.Resolve<Bodies>().TryGetViewOf(member, out var lying), Is.True, "precondition: its body is drawn");
                    return rig.ToScreen(rig.FigureMiddle(lying!));
                }

                return rig.ToScreen(container.Resolve<UnitViews>().Visible.Single(unit => unit.Entity == target).PickBounds.center);
            }
        }

        [Test]
        public void WorldInput_RightButton_EndsAimingAndOrders()
        {
            using var sim = new SimTestWorld(new AreaContent().Add(new TestContent().Create()), decisions: false);
            using var rig = new PresentationRig();
            using var input = new EditModeInput();
            // The generated Dispose, which the container calls, destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            using var container = BuildContainer(sim, rig);
            var (hero, _) = SendHeroToRat(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            var slot = PutSweep(sim, hero);
            LoopOf(container).LateTick();
            container.Resolve<Controls>().Start();
            var world = container.Resolve<IReadOnlyList<ITickable>>().OfType<WorldInput>().Single();
            var aiming = container.Resolve<Aiming>();
            aiming.Begin(hero, 0, slot);
            var point = GroundBeside(hero, sim, rig, container);
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                InputSystem.Update();
                world.Tick();
                Assert.That((aiming.IsOn, aiming.Cursor), Is.EqualTo((true, point)), "the mouse only moved");

                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Right));
                InputSystem.Update();
                world.Tick();
                Assert.That(aiming.IsOn, Is.False);
                Assert.That(sim.CountEntitiesWith<ManualMoveRequest>(), Is.EqualTo(1), "and the walk there");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        /// <summary>S stops the selected character; not while the player types or a question is open.</summary>
        [Test]
        public void WorldInput_S_Stops()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var input = new EditModeInput();
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            using var container = BuildContainer(sim, rig);
            var (hero, _) = SendHeroToRat(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            LoopOf(container).LateTick();
            var controls = container.Resolve<Controls>();
            controls.Start();
            var world = container.Resolve<IReadOnlyList<ITickable>>().OfType<WorldInput>().Single();
            var canvas = new GameObject("Canvas", typeof(Canvas));
            try
            {
                controls.OpenModal();
                input.Press(Key.S);
                world.Tick();
                Assert.That(sim.CountEntitiesWith<ManualStopRequest>(), Is.Zero, "a question is open");
                controls.CloseModal();
                input.Release();

                input.Press(Key.S);
                world.Tick();
                Assert.That(sim.GetSingleton<ManualStopRequest>().Character, Is.EqualTo(hero));
                input.Release();

                input.Focus(input.CreateField(canvas.transform));
                input.Press(Key.S);
                world.Tick();
                Assert.That(sim.CountEntitiesWith<ManualStopRequest>(), Is.EqualTo(1), "the field's letter");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void WorldInput_LeftButton_OrdersNothing()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var input = new EditModeInput();
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            using var container = BuildContainer(sim, rig);
            var (hero, _) = SendHeroToRat(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            LoopOf(container).LateTick();
            container.Resolve<Controls>().Start();
            var world = container.Resolve<IReadOnlyList<ITickable>>().OfType<WorldInput>().Single();
            var point = GroundBeside(hero, sim, rig, container);
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                InputSystem.Update();
                world.Tick();
                Assert.That(sim.CountEntitiesWith<ManualMoveRequest>(), Is.Zero);

                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Right));
                InputSystem.Update();
                world.Tick();
                Assert.That(sim.CountEntitiesWith<ManualMoveRequest>(), Is.EqualTo(1), "the right one at the same point does");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        /// <summary>The input tells the aiming the time, or a click it holds back would stay held for good.</summary>
        [Test]
        public void WorldInput_Tick_ClicksNoLongerHeld()
        {
            using var sim = new SimTestWorld(new AreaContent().Add(new TestContent().Create()), decisions: false);
            using var rig = new PresentationRig();
            using var input = new EditModeInput();
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            using var container = BuildContainer(sim, rig);
            var (hero, _) = SendHeroToRat(sim);
            sim.SetControlMode(hero, ControlMode.Manual);
            var slot = PutSweep(sim, hero);
            LoopOf(container).LateTick();
            container.Resolve<Controls>().Start();
            var aiming = container.Resolve<Aiming>();
            aiming.Observe(Time.unscaledTime - 10f);
            aiming.Begin(hero, 0, slot);
            container.Resolve<AimedStrike>().TryStrike(new Vector2(300f, 200f));
            Assert.That(aiming.HoldsClicks, Is.True, "precondition: just struck");

            container.Resolve<IReadOnlyList<ITickable>>().OfType<WorldInput>().Single().Tick();

            Assert.That(aiming.HoldsClicks, Is.False);
        }

        [Test]
        public void Loop_DrawsAnArrowInFlight()
        {
            using var sim = new SimTestWorld(new BowContent().Create(), decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.OrderSkill(hero, BowContent.Shot, sim.SpawnEnemy("rat", "field", sim.LocalPosition(hero) + new float2(5f, 0f)));
            for (int i = 0; i < 10 && sim.CountEntitiesWith<Projectile>() == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.EqualTo(1), "precondition: an arrow in the air");
            loop.LateTick();

            var arrow = rig.Assets.ProjectileClip(new ContentId(BowContent.Shot))!.Frames[0];
            Assert.That(rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().Count(sprite => sprite.sprite == arrow), Is.EqualTo(1));
        }

        /// <summary>
        /// The reactions come after the unit views: an enemy killed this tick flashes as the corpse it has just become, which
        /// starts clean.
        /// </summary>
        [Test]
        public void Loop_EnemyKilled_ItsCorpseFlashesInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var units = container.Resolve<UnitViews>();
            var (hero, rat) = SendHeroToRat(sim);
            loop.LateTick();
            Assert.That(units.TryGetView(rat, out var view), Is.True, "precondition: drawn alive");

            sim.RequestDamage(rat, 100000, source: hero);
            sim.Tick();
            loop.LateTick();

            Assert.That(units.CorpseCount, Is.EqualTo(1), "precondition: it fell");
            Assert.That(view!.Flash, Is.EqualTo(FlashKind.Enemy));
            Assert.That(view.Body.sharedMaterial, Is.Not.SameAs(view.OwnMaterial));
        }

        /// <summary>After the unit views, whose standing clip it takes the place of, and before the sparks, which are where the shield now is.</summary>
        [Test]
        public void Loop_BlockedHit_ShieldAndSparksInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var (hero, rat) = SendHeroToRat(sim);
            sim.Equip(hero, "iron_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            sim.Equip(hero, "wooden_shield", default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
            sim.Tick();
            loop.LateTick();

            sim.RequestDamage(hero, 1, source: rat, isBlocked: true);
            sim.Tick();
            loop.LateTick();

            Assert.That(container.Resolve<UnitViews>().TryGetView(hero, out var view), Is.True, "precondition: drawn");
            Assert.That(view!.Clip, Is.EqualTo(UnitClip.Block));
            var shield = view.Renderers[(int)UnitLayer.OffHand];
            var sparks = rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().Single(renderer => rig.Config.HitEffects.BlockSparks.Frames.Contains(renderer.sprite));
            Assert.That(Vector2.Distance(sparks.transform.position, shield.bounds.center), Is.LessThan(1e-4f), "on the lifted shield");
        }

        /// <summary>
        /// The effects come after the unit views and the tick's events: in the frame that first sees a killing blow its
        /// effects are drawn, at the feet of the corpse drawn in that frame.
        /// </summary>
        [Test]
        public void Loop_EnemyKilled_EffectsInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var (hero, rat) = SendHeroToRat(sim);
            loop.LateTick();
            Assert.That(container.Resolve<UnitViews>().TryGetView(rat, out var view), Is.True, "precondition: drawn alive");

            sim.RequestDamage(rat, 100000, source: hero);
            sim.Tick();
            loop.LateTick();

            Assert.That(container.Resolve<HitEffects>().ActiveCount, Is.GreaterThan(0));
            var dust = rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().Single(renderer => rig.Config.HitEffects.Dust.Frames.Contains(renderer.sprite));
            Assert.That(dust.transform.position, Is.EqualTo(view!.Root.transform.position));
        }

        /// <summary>
        /// A real shot from afar, its shooter still there or fallen while the arrow flew: the frame that shows its hit no longer
        /// shows the arrow, and the enemy flashes, bleeds and starts to recoil the way the arrow came, without a trail.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Loop_ArrowLands_FlashBloodAndRecoilInTheSameFrame(bool isShooterFallen)
        {
            using var sim = new SimTestWorld(new BowContent().Create(), decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero, sim.Hire("other", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.Equip(hero, BowContent.ShortBow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            // Tough enough to stand after it.
            var rat = sim.SpawnEnemy("rat_king", "field", sim.LocalPosition(hero) + new float2(5f, 0f));
            sim.OrderSkill(hero, BowContent.Shot, rat);
            for (int i = 0; i < 10 && sim.CountEntitiesWith<Projectile>() == 0; i++)
            {
                sim.Tick();
            }

            var arrows = container.Resolve<ProjectileViews>();
            loop.LateTick();
            Assert.That(arrows.Count, Is.EqualTo(1), "precondition: an arrow in the air");
            if (isShooterFallen)
            {
                sim.RequestDamage(hero, 100000);
                sim.Tick();
                loop.LateTick();
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: the shooter fell");
                Assert.That(sim.CountEntitiesWith<Projectile>(), Is.EqualTo(1), "precondition: its arrow flies on");
            }

            for (int i = 0; i < 10 && sim.CountEntitiesWith<Projectile>() > 0; i++)
            {
                sim.Tick();
                loop.LateTick();
            }

            Assert.That(container.Resolve<CombatEvents>().Hits.Select(hit => hit.Target), Is.EqualTo(new[] { rat }), "precondition: it landed");
            Assert.That(arrows.Count, Is.Zero, "no arrow beside its hit");
            Assert.That(container.Resolve<UnitViews>().TryGetView(rat, out var view), Is.True);
            Assert.That(view!.Flash, Is.EqualTo(FlashKind.Enemy));
            Assert.That(view.IsRecoiling, Is.True);
            var projection = container.Resolve<IsoProjection>();
            Vector2 flown = projection.ToView(new float2(1f, 0f)) - projection.ToView(float2.zero);
            Assert.That(Vector2.Dot(view.RecoilPeak.normalized, flown.normalized), Is.GreaterThan(0.99f), $"{view.RecoilPeak} is along {flown}");
            Assert.That(container.Resolve<HitEffects>().ActiveCount, Is.EqualTo(isShooterFallen ? 6 : 3), "star, blood and dust on each one hurt, no trail");
        }

        /// <summary>
        /// The shipped Meteor over its whole cast: its circle and, at the end, its rock are drawn in every frame until the one that
        /// shows its burst, which shows neither.
        /// </summary>
        [Test]
        public void Loop_Meteor_CircleAndRock_ThenTheBurst()
        {
            using var sim = new SimTestWorld(new ShippedContent().CreateOnTestMaps(100_000), decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var mage = sim.HireAfterStarter("mage", MageContent.Mage);
            var group = sim.CreateGroup(mage);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.Equip(mage, MageContent.TallStaff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            var rat = sim.SpawnEnemy("rat", "field", sim.LocalPosition(mage) + new float2(4f, 0f));
            sim.Tick(2);
            sim.OrderSkill(mage, MageContent.Meteor, rat);
            sim.Tick();
            var spells = container.Resolve<FallingSpells>();
            var burst = rig.Assets.AreaClip(new ContentId(MageContent.Meteor))!;
            bool IsBurstDrawn() => rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().Any(renderer => renderer.enabled && burst.Ground.Contains(renderer.sprite));

            int frames = 0;
            for (; frames < 60 && sim.EntityManager.IsComponentEnabled<Swing>(mage); frames++)
            {
                loop.LateTick();
                Assert.That((spells.Count, IsBurstDrawn()), Is.EqualTo((1, false)), $"frame {frames}");
                sim.Tick();
            }

            Assert.That(frames, Is.EqualTo(50), "precondition: a cast of five seconds");
            loop.LateTick();
            Assert.That((spells.Count, IsBurstDrawn()), Is.EqualTo((0, true)));
        }

        /// <summary>
        /// The shipped Meteor over its whole cast with no staff in hand: the figure casts, or draws a bow, which has no cast, and
        /// the spell grows in front of it from the first frame to the last; at the impact the hit frame shows.
        /// </summary>
        [TestCase("", SwingMotion.Cast)]
        [TestCase("rusty_sword", SwingMotion.Cast)]
        [TestCase("short_bow", SwingMotion.Strike)]
        public void Loop_LongCastWithoutStaff_SpellGrowsToTheImpact(string held, SwingMotion motion)
        {
            using var sim = new SimTestWorld(new ShippedContent().CreateOnTestMaps(100_000), decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var mage = sim.HireAfterStarter("mage", MageContent.Mage);
            var group = sim.CreateGroup(mage);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            int mainHand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            sim.MoveItem(sim.EquipmentOf(mage), mainHand, sim.InventoryOf(mage), 0);
            if (held.Length > 0)
            {
                sim.Equip(mage, held, mainHand);
            }

            var rat = sim.SpawnEnemy("rat", "field", sim.LocalPosition(mage) + new float2(4f, 0f));
            sim.Tick(2);
            sim.OrderSkill(mage, MageContent.Meteor, rat);
            sim.Tick();
            var clip = rig.Assets.CastClip(new ContentId(MageContent.Meteor))!;

            int frames = 0;
            for (; frames < 60 && sim.EntityManager.IsComponentEnabled<Swing>(mage); frames++)
            {
                loop.LateTick();
                Assert.That(container.Resolve<UnitViews>().TryGetView(mage, out var caster), Is.True);
                Assert.That((caster!.Clip, caster.Motion), Is.EqualTo((UnitClip.Swing, motion)), $"frame {frames}");
                Assert.That(caster.Frame, Is.LessThan(caster.SwingClip!.HitFrames[0]), $"frame {frames}");
                Assert.That(caster.CastRenderer!.enabled, Is.True, $"frame {frames}");
                Assert.That(clip, Has.Member(caster.CastSprite), $"frame {frames}");
                sim.Tick();
            }

            Assert.That(frames, Is.EqualTo(50), "precondition: a cast of five seconds");
            loop.LateTick();
            container.Resolve<UnitViews>().TryGetView(mage, out var view);
            Assert.That(view!.CastRenderer!.enabled, Is.False, "the spell has left");
        }

        /// <summary>
        /// The Cleric's shipped blessing: its light grows in front of it through the cast, and the frame that first sees the impact
        /// shows none of it but one light under every member, the Cleric too.
        /// </summary>
        [Test]
        public void Loop_Blessing_CastLight_ThenOneUnderEveryMember()
        {
            using var sim = new SimTestWorld(new ShippedContent().CreateOnTestMaps(100_000), decisions: false);
            using var rig = new PresentationRig();
            using var container = BuildContainer(sim, rig);
            var loop = LoopOf(container);
            var cleric = sim.HireAfterStarter("cleric", HealerContent.Healer);
            var members = new[] { cleric, sim.HireAfterStarter("one", "warrior"), sim.HireAfterStarter("other", "warrior") };
            var group = sim.CreateGroup(members);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.SetKnownLevel(cleric, HealerContent.WarBlessing, 1);
            sim.Tick(2);
            sim.OrderSkill(cleric, HealerContent.WarBlessing, cleric);
            sim.Tick();
            var cast = rig.Assets.CastClip(new ContentId(HealerContent.WarBlessing))!;
            var light = rig.Assets.LandingClip(new ContentId(HealerContent.WarBlessingEffect))!;
            var units = container.Resolve<UnitViews>();
            Vector3[] Lights() => rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().Where(renderer => renderer.enabled && renderer.sortingLayerName == rig.Config.GroundLayer && light.Ground.Contains(renderer.sprite)).Select(renderer => renderer.transform.localPosition).ToArray();

            int frames = 0;
            for (; frames < 60 && sim.EntityManager.IsComponentEnabled<Swing>(cleric); frames++)
            {
                loop.LateTick();
                Assert.That(units.TryGetView(cleric, out var caster) && caster!.CastRenderer!.enabled && cast.Contains(caster.CastSprite), Is.True, $"frame {frames}");
                Assert.That(Lights(), Is.Empty, $"frame {frames}");
                sim.Tick();
            }

            Assert.That(frames, Is.GreaterThan(1), "precondition: a cast that takes time");
            loop.LateTick();
            Assert.That(units.TryGetView(cleric, out var view) && view!.CastRenderer!.enabled, Is.False, "the cast's light has left");
            Assert.That(Lights(), Is.EquivalentTo(members.Select(member => units.TryGetView(member, out var drawn) ? drawn!.Position : default)));
        }

        /// <summary>The shake comes after the tick's events: the frame that first sees a crit already shakes, killing blow or not.</summary>
        [Test]
        public void Loop_Crit_ViewShakesInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            var settings = TestSettings.Make();
            settings.ShakeOnCrit = true;
            using var container = BuildContainer(sim, rig, settings);
            var loop = LoopOf(container);
            var (hero, rat) = SendHeroToRat(sim);
            loop.LateTick();
            Assert.That(rig.Scene.CameraOffset.Offset, Is.EqualTo(Vector3.zero), "precondition: at rest");

            sim.RequestDamage(rat, 100000, isCritical: true, source: hero);
            sim.Tick();
            loop.LateTick();

            Assert.That(rig.Scene.CameraOffset.Offset, Is.Not.EqualTo(Vector3.zero));
        }

        /// <summary>
        /// The parts together: a crit that kills leaves its numbers, effects, flash and shake, the hero's own flash and
        /// another enemy's recoil playing; the watch moving on in the middle of them ends all in that one frame, and the
        /// views go back to the pool whole.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Loop_WatchChangesAmidAKillingCrit_NothingOfItLeft(bool toHub)
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            var settings = TestSettings.Make();
            settings.ShakeOnCrit = true;
            using var container = BuildContainer(sim, rig, settings);
            var loop = LoopOf(container);
            var units = container.Resolve<UnitViews>();
            var (hero, rat) = SendHeroToRat(sim);
            var other = sim.SpawnEnemy("rat", "field", new float2(14.5f, 12.5f));
            var otherGroup = sim.CreateGroup(sim.Hire("other", "warrior"));
            sim.SendGroup(otherGroup, "cellar");
            sim.Tick();
            loop.LateTick();
            Assert.That(units.TryGetView(rat, out var killed), Is.True, "precondition: drawn alive");
            Assert.That(units.TryGetView(hero, out var hurt), Is.True, "precondition: the hero is drawn");
            Assert.That(units.TryGetView(other, out var struck), Is.True, "precondition: the other rat is drawn");

            sim.RequestDamage(rat, 100000, isCritical: true, source: hero);
            sim.RequestDamage(other, 1, source: hero);
            sim.RequestDamage(hero, 1, source: rat);
            sim.Tick();
            loop.LateTick();
            // Between two ticks, in the middle of all of it.
            loop.LateTick();
            var reactions = container.Resolve<HitReactions>();
            var effects = container.Resolve<HitEffects>();
            var numbers = container.Resolve<HitNumbers>();
            Assert.That((units.CorpseCount, numbers.ActiveCount, reactions.ActiveCount), Is.EqualTo((1, 3, 3)), "precondition: it fell, all three are numbered and flash");
            Assert.That(effects.ActiveCount, Is.GreaterThan(0), "precondition: effects");
            Assert.That(killed!.Flash, Is.EqualTo(FlashKind.Enemy), "precondition: the corpse flashes");
            Assert.That(struck!.IsRecoiling, Is.True, "precondition: the other rat recoils");
            Assert.That(rig.Scene.CameraOffset.Offset, Is.Not.EqualTo(Vector3.zero), "precondition: it shakes");

            sim.Observe(toHub ? Entity.Null : otherGroup);
            sim.Tick();
            loop.LateTick();

            Assert.That(
                (Numbers: numbers.ActiveCount, Effects: effects.ActiveCount, Reactions: reactions.ActiveCount, Corpses: units.CorpseCount, Shake: rig.Scene.CameraOffset.Offset),
                Is.EqualTo((0, 0, 0, 0, Vector3.zero)));
            foreach (var view in new[] { killed, struck, hurt! })
            {
                Assert.That(view.Flash, Is.Null);
                Assert.That(view.IsRecoiling, Is.False);
                Assert.That(view.Body.sharedMaterial, Is.SameAs(view.OwnMaterial));
            }
        }

        /// <summary>The game's presentation over a test world and rig, as the root scope builds it.</summary>
        /// <param name="settings">A new player's when null.</param>
        private IObjectResolver BuildContainer(SimTestWorld sim, PresentationRig rig, GameSettings? settings = null)
        {
            var builder = new ContainerBuilder();
            new SimInstaller(sim.World).Install(builder);
            new PresentationInstaller(rig.Scene, rig.Config, rig.Catalog, settings ?? TestSettings.Make()).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            builder.RegisterInstance(rig.NameColors);
            return builder.Build();
        }

        private PresentationLoop LoopOf(IObjectResolver container)
        {
            return container.Resolve<IReadOnlyList<ILateTickable>>().OfType<PresentationLoop>().Single();
        }

        /// <summary>The hero knows sweep, a cone, and has it in its first slot.</summary>
        private SkillBarSlot PutSweep(SimTestWorld sim, Entity hero)
        {
            sim.SetKnownLevel(hero, AreaContent.Sweep, 1);
            sim.PutOnBar(hero, 0, AreaContent.Sweep);
            return new SkillBarSlot { SkillId = new ContentId(AreaContent.Sweep) };
        }

        /// <summary>The camera goes to the hero; a screen point on the ground some tiles beside it.</summary>
        private Vector2 GroundBeside(Entity hero, SimTestWorld sim, PresentationRig rig, IObjectResolver container)
        {
            var projection = container.Resolve<IsoProjection>();
            var place = sim.LocalPosition(hero);
            rig.Scene.Camera.transform.position = rig.Scene.ViewRoot.TransformPoint(projection.ToView(place)) + new Vector3(0f, 0f, -10f);
            var point = rig.ToScreen(projection.ToView(place + new float2(3f, 0f)));
            Assert.That(container.Resolve<WorldPointer>().Pick(point).Kind, Is.EqualTo(PointerHitKind.Ground), "precondition");
            return point;
        }

        /// <summary>A hero alone in the watched field and a rat, a tick after they came.</summary>
        private (Entity Hero, Entity Rat) SendHeroToRat(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            var rat = sim.SpawnEnemy("rat", "field", new float2(12.5f, 12.5f));
            sim.Tick();
            return (hero, rat);
        }

        /// <summary>The middle of the shipped field's ford: under the far shore nobody has a ring.</summary>
        private float2 MiddleOfFord(PresentationRig rig)
        {
            var ground = rig.Catalog.Assets.OfType<LocationAsset>().Single(location => location.name == "field").Map!.Ground;
            var ford = new List<Vector3Int>();
            foreach (var cell in ground.cellBounds.allPositionsWithin)
            {
                if (ground.GetTile(cell) is MapTile { Water: WaterDepth.Shallow })
                {
                    ford.Add(cell);
                }
            }

            Assert.That(ford, Is.Not.Empty, "precondition: the field has a ford");
            var middle = ford.OrderByDescending(cell => ford.Count(other => (other - cell).sqrMagnitude <= 9)).First();
            return new float2(middle.x + 0.5f, middle.y + 0.5f);
        }

        /// <summary>The highest cell on the screen, of those the shipped field's tall grass has all around them, so nothing of its edge is missing there.</summary>
        private Vector3Int FarthestMeadowCell(PresentationRig rig)
        {
            var decor = rig.Catalog.Assets.OfType<LocationAsset>().Single(location => location.name == "field").Map!.Decor;
            var farthest = Vector3Int.zero;
            foreach (var cell in decor.cellBounds.allPositionsWithin)
            {
                if (cell.x + cell.y > farthest.x + farthest.y && IsInside(cell))
                {
                    farthest = cell;
                }
            }

            Assert.That(farthest, Is.Not.EqualTo(Vector3Int.zero), "precondition: the field has a meadow");
            return farthest;

            bool IsInside(Vector3Int middle)
            {
                foreach (var step in new BoundsInt(-1, -1, 0, 3, 3, 1).allPositionsWithin)
                {
                    if (decor.GetTile(middle + step) is not MapTile { Clumps: { Length: > 0 } })
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        private (ThresholdKind Kind, int Percent)[] ThresholdsAsked(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SetThresholdRequest>());
            using var requests = query.ToComponentDataArray<SetThresholdRequest>(Allocator.Temp);
            return requests.ToArray().Select(request => (request.Kind, request.Percent)).ToArray();
        }
    }
}
