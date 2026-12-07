using System;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.Save;
using Unity.Entities;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>Composition root. Later plans add their installers here.</summary>
    public sealed class PitLifetimeScope : LifetimeScope
    {
        [SerializeField]
        private PresentationScene _presentationScene = null!;
        [SerializeField]
        private PresentationConfig _presentationConfig = null!;
        [SerializeField]
        private ContentCatalog _contentCatalog = null!;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_presentationScene == null || _presentationConfig == null || _contentCatalog == null)
            {
                throw new InvalidOperationException("PitLifetimeScope needs its presentation scene, presentation config and content catalog set in Main.unity.");
            }

            // The one place that reaches for the default world; everything else gets it injected.
            var world = World.DefaultGameObjectInjectionWorld
                ?? throw new InvalidOperationException("The default ECS world does not exist; Entities bootstrap must run before the scene loads.");
            var location = new SaveLocation();
            var saveDirectory = location.ChooseDirectory(Environment.GetCommandLineArgs(), Application.persistentDataPath);
            // One writer of whole files for the save and the settings.
            var file = new AtomicFile();
            // Loaded here, before the container exists, so the first presentation frame already sees the player's choice.
            var settingsStore = new SettingsStore(location.SettingsFile(saveDirectory), file);
            var settings = new DisplaySettings();
            settingsStore.Load(settings);

            new SimInstaller(world).Install(builder);
            new PresentationInstaller(_presentationScene, _presentationConfig, _contentCatalog, settings).Install(builder);
            builder.RegisterInstance<ISettingsStore>(settingsStore);
            new SaveInstaller(location.SaveFile(saveDirectory), file).Install(builder);
        }
    }
}
