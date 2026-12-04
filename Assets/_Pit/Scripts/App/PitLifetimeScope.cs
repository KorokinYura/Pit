using System;
using System.IO;
using Unity.Entities;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>Composition root. Later plans add their installers here.</summary>
    public sealed class PitLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // The one place that reaches for the default world; everything else gets it injected.
            var world = World.DefaultGameObjectInjectionWorld
                ?? throw new InvalidOperationException("The default ECS world does not exist; Entities bootstrap must run before the scene loads.");
            new SimInstaller(world).Install(builder);
            var saveDirectory = new SaveLocation().ChooseDirectory(Environment.GetCommandLineArgs(), Application.persistentDataPath);
            new SaveInstaller(Path.Combine(saveDirectory, "save.json")).Install(builder);
        }
    }
}
