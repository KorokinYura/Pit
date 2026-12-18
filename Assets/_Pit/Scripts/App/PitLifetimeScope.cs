using System;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.Save;
using Pit.UI;
using Pit.UI.Settings;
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
        [SerializeField]
        private UiConfig _uiConfig = null!;
        [SerializeField]
        private Canvas _uiCanvas = null!;
        [SerializeField]
        private SaveSettings _saveSettings = null!;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_presentationScene == null || _presentationConfig == null || _contentCatalog == null || _uiConfig == null || _uiCanvas == null || _saveSettings == null)
            {
                throw new InvalidOperationException("PitLifetimeScope needs its presentation scene, presentation config, content catalog, UI config, UI canvas and save settings set in Main.unity.");
            }

            // The one place that reaches for the default world; everything else gets it injected.
            var world = World.DefaultGameObjectInjectionWorld
                ?? throw new InvalidOperationException("The default ECS world does not exist; Entities bootstrap must run before the scene loads.");
            var location = new SaveLocation();
            var defaultDirectory = location.DefaultDirectory(Application.isEditor, Application.dataPath, Application.persistentDataPath);
            // AtomicFile creates the directory on the first write, so a fresh EditorSave/ needs nothing here.
            var saveDirectory = location.ChooseDirectory(Environment.GetCommandLineArgs(), defaultDirectory);
            // One writer of whole files for the save and the settings.
            var file = new AtomicFile();
            // Loaded here, before the container exists, so the first presentation frame already sees the player's choice.
            var settingsStore = new SettingsStore(location.SettingsFile(saveDirectory), file);
            // The defaults are built before the file is read: what Reset to defaults returns to.
            var defaults = new SettingsDefaults(_saveSettings.Build());
            var settings = _saveSettings.Build();
            settingsStore.Load(settings);

            new GameInstaller(world, _presentationScene, _presentationConfig, _contentCatalog, settings, _uiConfig, _uiCanvas).Install(builder);
            builder.RegisterInstance<ISettingsStore>(settingsStore);
            builder.RegisterInstance(defaults);
            // Here, never in GameInstaller: a test's container never quits.
            builder.Register<IAppQuit, UnityAppQuit>(Lifetime.Singleton);
            builder.Register<IGameExit, GameExit>(Lifetime.Singleton);
            new SaveInstaller(location.SaveFile(saveDirectory), file).Install(builder);
        }
    }
}
