using System;
using Pit.Authoring;
using Pit.ContentAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped Simulation subscene, opened additively for a test, or the one already open in the editor.
    /// Dispose closes it only if this opened it: a scene someone already had open stays open.
    /// </summary>
    public sealed class SimulationSubscene : IDisposable
    {
        public const string Path = "Assets/_Pit/Scenes/SubScenes/Simulation.unity";

        private readonly bool _wasLoaded;

        public SimulationSubscene()
        {
            _wasLoaded = SceneManager.GetSceneByPath(Path).isLoaded;
            Scene = _wasLoaded ? SceneManager.GetSceneByPath(Path) : EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
        }

        public Scene Scene { get; }

        /// <summary>The catalog the subscene's ContentCatalogAuthoring bakes; an asset, so it outlives the scene.</summary>
        public ContentCatalog Catalog
        {
            get
            {
                var catalog = Find<ContentCatalogAuthoring>().Catalog;
                return catalog != null ? catalog : throw new InvalidOperationException($"The ContentCatalogAuthoring in {Path} has no catalog.");
            }
        }

        /// <summary>The first component of a type anywhere in the subscene, inactive objects included.</summary>
        public T Find<T>() where T : Component
        {
            foreach (var root in Scene.GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            throw new InvalidOperationException($"{typeof(T).Name} is missing from {Path}.");
        }

        public void Dispose()
        {
            if (!_wasLoaded)
            {
                EditorSceneManager.CloseScene(Scene, true);
            }
        }
    }
}
