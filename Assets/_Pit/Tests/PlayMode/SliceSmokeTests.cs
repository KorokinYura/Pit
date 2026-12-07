using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Pit.App;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The whole slice in play mode: the real scenes, Quick start and a minute of fighting. Run it through
    /// tools/run-editmode-tests.ps1 -Platform PlayMode, which points the save at a scratch directory: the game loads its
    /// save on the first frame and writes it when play mode ends.
    /// </summary>
    public sealed class SliceSmokeTests
    {
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string DevToolsScenePath = "Assets/_Pit/Scenes/DevTools.unity";
        private const string ScreenshotName = "slice-smoke.png";
        private const float LoadSeconds = 10f;
        private const float PlaySeconds = 60f;
        private const float PlayTimeScale = 4f;
        // Game seconds the run may go on after PlaySeconds until a damage or heal number is on screen for the screenshot.
        private const float NumberWaitSeconds = 20f;
        private const float CameraTolerance = 0.5f;
        // Unit views are built in code under this name (UnitViewFactory); loot views share the view root.
        private const string UnitViewName = "Unit";

        private float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
        }

        [UnityTest]
        public IEnumerator QuickStart_FieldDrawnHeroFightsNoErrors()
        {
            // Before anything is loaded: without -pitSaveDir the game would load and then overwrite the player's own save.
            string defaultDirectory = Application.persistentDataPath;
            if (new SaveLocation().ChooseDirectory(Environment.GetCommandLineArgs(), defaultDirectory) == defaultDirectory)
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return LoadScenes();
            var world = World.DefaultGameObjectInjectionWorld;
            // Owned by the world and disposed with it.
            var simConfig = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            float deadline = Time.realtimeSinceStartup + LoadSeconds;
            var devTools = FindScope();
            while ((simConfig.IsEmpty || devTools == null) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                devTools = FindScope();
            }

            Assert.That(simConfig.IsEmpty, Is.False, $"the simulation subscene was not loaded within {LoadSeconds} s");
            Assert.That(devTools, Is.Not.Null, $"the DevTools scope was not built within {LoadSeconds} s");
            var container = devTools!.Container;

            container.Resolve<QuickStart>().Start();
            Time.timeScale = PlayTimeScale;
            float end = Time.time + PlaySeconds;
            var numbers = container.Resolve<HitNumbers>();
            // Owned by the world and disposed with it.
            var characters = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>(), ComponentType.ReadOnly<GroupMember>());
            bool wasInField = false;
            bool wipedOut = false;
            while (Time.time < end || (numbers.ActiveCount == 0 && Time.time < end + NumberWaitSeconds))
            {
                yield return null;
                // The solo hero's death brings its group back to the hub, and nothing in this run sends it out again.
                bool isInField = IsOnlyCharactersGroupInLocation(world.EntityManager, characters);
                wipedOut |= wasInField && !isInField;
                wasInField |= isInField;
            }

            // No ticks while paused; two frames let presentation draw the final tick.
            Time.timeScale = 0f;
            yield return null;
            yield return null;

            Assert.That(wasInField, Is.True, "Quick start never got the hero into the field");
            Assert.That(wipedOut, Is.False, "the hero died during the smoke run: balance changed?");

            var scene = container.Resolve<PresentationScene>();
            var watched = container.Resolve<WatchedLocation>();
            var units = container.Resolve<UnitViews>();
            var selection = container.Resolve<Selection>();

            Assert.That(watched.IsLocation, Is.True, "the hero's group is in the field");
            var map = container.Resolve<MapView>().Instance;
            Assert.That(map != null && map.Ground.GetUsedTilesCount() > 0, Is.True, "the field's painted map is drawn");
            AssertOneViewPerLivingUnit(world.EntityManager, watched.Index, scene, units);

            var hero = FindOnlyCharacter(world.EntityManager);
            var character = world.EntityManager.GetComponentData<Character>(hero);
            // A level-up spends the XP it needed, so experience gained is a level above the first or XP left over.
            Assert.That(character.Level > 1 || character.Xp > 0, Is.True, "the hero gained experience");

            Assert.That(selection.Selected, Is.EqualTo(hero), "the hero is selected");
            Assert.That(units.TryGetViewPosition(hero, out var viewPosition), Is.True, "the hero is drawn");
            var heroOnScreen = scene.ViewRoot.TransformPoint(viewPosition);
            Assert.That(Vector3.Distance(scene.CameraTarget.position, heroOnScreen), Is.LessThan(CameraTolerance), "the camera follows the hero");

            SaveScreenshot(scene.Camera);
            LogAssert.NoUnexpectedReceived();
        }

        private IEnumerator LoadScenes()
        {
            // Additive, so the test runner's own scene stays; the DevTools bootstrap only runs when the game starts in Main.
            yield return SceneManager.LoadSceneAsync(MainScenePath, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(MainScenePath));
            if (!SceneManager.GetSceneByPath(DevToolsScenePath).isLoaded)
            {
                yield return SceneManager.LoadSceneAsync(DevToolsScenePath, LoadSceneMode.Additive);
            }
        }

        private DevToolsLifetimeScope? FindScope()
        {
            var scope = Object.FindAnyObjectByType<DevToolsLifetimeScope>();
            return scope != null && scope.Container != null ? scope : null;
        }

        private void AssertOneViewPerLivingUnit(EntityManager entityManager, int locationIndex, PresentationScene scene, UnitViews units)
        {
            // The query UnitViews draws: living units of the watched location.
            using var query = entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<LocalTransform>(),
                    ComponentType.ReadOnly<Team>(),
                    ComponentType.ReadOnly<BodyRadius>(),
                    ComponentType.ReadOnly<Health>(),
                    ComponentType.ReadOnly<FinalStats>(),
                    ComponentType.ReadOnly<LocationId>(),
                },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            query.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            using var living = query.ToEntityArray(Allocator.Temp);
            Assert.That(living.Length, Is.GreaterThan(1), "the hero and enemies are in the field");
            foreach (var unit in living)
            {
                Assert.That(units.TryGetViewPosition(unit, out _), Is.True, $"unit {unit} has a view");
            }

            int drawn = 0;
            foreach (Transform child in scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.name == UnitViewName)
                {
                    drawn++;
                }
            }

            // Fallen units lie as corpses for a while (CorpseSeconds): drawn, but no unit's view.
            Assert.That(drawn, Is.EqualTo(living.Length + units.CorpseCount), "one drawn view per living unit and corpse, none left over");
        }

        /// <summary>Whether there is exactly one character and its group is in a location.</summary>
        private bool IsOnlyCharactersGroupInLocation(EntityManager entityManager, EntityQuery characters)
        {
            using var members = characters.ToComponentDataArray<GroupMember>(Allocator.Temp);
            if (members.Length != 1)
            {
                return false;
            }

            var group = members[0].Group;
            return entityManager.Exists(group) && entityManager.HasComponent<Group>(group) && entityManager.GetComponentData<Group>(group).Location != Entity.Null;
        }

        private Entity FindOnlyCharacter(EntityManager entityManager)
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
            using var characters = query.ToEntityArray(Allocator.Temp);
            Assert.That(characters.Length, Is.EqualTo(1), "Quick start on a new save hires one hero");
            return characters[0];
        }

        /// <summary>
        /// Renders the main camera into a texture and writes it to TestResults: a batchmode editor has no Game view for
        /// ScreenCapture to read.
        /// </summary>
        private void SaveScreenshot(Camera camera)
        {
            int width = camera.pixelWidth > 0 ? camera.pixelWidth : 1280;
            int height = camera.pixelHeight > 0 ? camera.pixelHeight : 720;
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                Assert.That(RenderPipeline.SupportsRenderRequest(camera, request), Is.True, "the render pipeline renders a camera on request");
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                string directory = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "TestResults");
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, ScreenshotName), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(image);
                target.Release();
                Object.Destroy(target);
            }
        }
    }
}
