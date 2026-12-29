using System;
using Pit.Presentation.Settings;
using Pit.Save;
using Pit.UI.Menu;
using Pit.UI.Settings;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>
    /// What outlives the scenes: the settings, the save slots and the way between the menu and the game. VContainer's root
    /// scope (VContainerSettings.asset, a preloaded asset), so the parent of <see cref="PitLifetimeScope"/> and
    /// <see cref="MenuLifetimeScope"/>, whichever scene is opened first.
    /// </summary>
    public sealed class AppLifetimeScope : LifetimeScope
    {
        [SerializeField]
        private SaveSettings _saveSettings = null!;
        [SerializeField]
        private SceneSwap _scenes = null!;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_saveSettings == null || _scenes == null)
            {
                throw new InvalidOperationException("AppLifetimeScope needs its save settings and its scene swap set in AppLifetimeScope.prefab.");
            }

            var location = new SaveLocation();
            var defaultDirectory = location.DefaultDirectory(Application.isEditor, Application.dataPath, Application.persistentDataPath);
            // AtomicFile creates the directory on the first write, so a fresh EditorSave/ needs nothing here.
            var directory = location.ChooseDirectory(Environment.GetCommandLineArgs(), defaultDirectory);
            // One writer of whole files for the saves and the settings.
            var file = new AtomicFile();
            // Loaded here, before the container exists, so the first frame of the menu or the game already sees the player's choice.
            var settingsStore = new SettingsStore(location.SettingsFile(directory), file);
            // The defaults are built before the file is read: what Reset to defaults returns to.
            var defaults = new SettingsDefaults(_saveSettings.Build());
            var settings = _saveSettings.Build();
            settingsStore.Load(settings);

            builder.RegisterInstance(file);
            builder.RegisterInstance(settings);
            builder.RegisterInstance(defaults);
            builder.RegisterInstance<ISettingsStore>(settingsStore);
            // The category last shown holds between the menu and the game.
            builder.Register<SettingsPage>(Lifetime.Singleton);
            builder.RegisterInstance(new SaveSlots(location, directory, new SaveSerializer())).AsSelf().As<ISaveSlots>();
            builder.RegisterInstance<ISceneSwap>(_scenes);
            builder.Register<GameFlow>(Lifetime.Singleton).AsSelf().As<IGameFlow>();
            builder.Register<IAppQuit, UnityAppQuit>(Lifetime.Singleton);
        }
    }
}
