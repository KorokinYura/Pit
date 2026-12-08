using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Pit.App;
using Pit.DevTools;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The real game in play mode: loads Main.unity and DevTools.unity additively (the test runner's own scene stays, and
    /// the DevTools bootstrap only runs when the game starts in Main), waits (real time, bounded) for the simulation and
    /// the DevTools scope, and gives their world and container. Also reads the world as the tests need it, switches the AI,
    /// and renders the main camera into a picture.
    /// </summary>
    public sealed class GameScenes
    {
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string DevToolsScenePath = "Assets/_Pit/Scenes/DevTools.unity";
        private const float LoadSeconds = 10f;

        private DevToolsLifetimeScope? _scope;

        public World World => World.DefaultGameObjectInjectionWorld;

        /// <summary>The DevTools scope's container, which resolves the game's presentation and tools; after <see cref="Load"/>.</summary>
        public IObjectResolver Container => _scope != null ? _scope.Container : throw new InvalidOperationException("Load the scenes first.");

        /// <summary>
        /// Whether the game was started with a scratch save directory (tools/run-editmode-tests.ps1 passes -pitSaveDir).
        /// Without it the game would load and then overwrite the player's own save: check before anything is loaded.
        /// </summary>
        public bool UsesScratchSave()
        {
            string defaultDirectory = Application.persistentDataPath;
            return new SaveLocation().ChooseDirectory(Environment.GetCommandLineArgs(), defaultDirectory) != defaultDirectory;
        }

        /// <summary>
        /// Loads the scenes, or keeps them when an earlier test of the run loaded them: play mode, and so the world, lasts
        /// the whole run.
        /// </summary>
        public IEnumerator Load()
        {
            if (!SceneManager.GetSceneByPath(MainScenePath).isLoaded)
            {
                yield return SceneManager.LoadSceneAsync(MainScenePath, LoadSceneMode.Additive);
            }

            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(MainScenePath));
            if (!SceneManager.GetSceneByPath(DevToolsScenePath).isLoaded)
            {
                yield return SceneManager.LoadSceneAsync(DevToolsScenePath, LoadSceneMode.Additive);
            }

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
        }

        /// <summary>The living units of a location: the query the unit views draw (a copy of UnitViews' query; keep the two alike).</summary>
        public Entity[] Living(int locationIndex)
        {
            using var query = World.EntityManager.CreateEntityQuery(new EntityQueryDesc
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
            using var units = query.ToEntityArray(Allocator.Temp);
            return units.ToArray();
        }

        /// <summary>Turns the characters' and enemies' decisions on or off; play mode keeps the world for the whole run, so turn them back on.</summary>
        public void SetDecisions(bool isOn)
        {
            World.Unmanaged.ResolveSystemStateRef(World.GetExistingSystem<CharacterDecisionSystem>()).Enabled = isOn;
            World.Unmanaged.ResolveSystemStateRef(World.GetExistingSystem<EnemyDecisionSystem>()).Enabled = isOn;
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
        /// Renders the camera into a texture of its pixel size and returns the picture (the caller destroys it): a
        /// batchmode editor has no Game view for ScreenCapture to read.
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
                image.Apply();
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

        /// <summary>Writes a picture as a PNG into the project's TestResults folder.</summary>
        public void Save(Texture2D image, string name)
        {
            string directory = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "TestResults");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, name), image.EncodeToPNG());
        }

        private DevToolsLifetimeScope? FindScope()
        {
            var scope = Object.FindAnyObjectByType<DevToolsLifetimeScope>();
            return scope != null && scope.Container != null ? scope : null;
        }
    }
}
