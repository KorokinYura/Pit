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
    /// <summary>
    /// The game's composition root, in Main.unity: a child of <see cref="AppLifetimeScope"/>, which says the slot to play.
    /// Later plans add their installers here.
    /// </summary>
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

        protected override void Configure(IContainerBuilder builder)
        {
            if (_presentationScene == null || _presentationConfig == null || _contentCatalog == null || _uiConfig == null || _uiCanvas == null)
            {
                throw new InvalidOperationException("PitLifetimeScope needs its presentation scene, presentation config, content catalog, UI config and UI canvas set in Main.unity.");
            }

            // Only here and in SceneSwap, which replaces it: everything else gets the world injected.
            var world = World.DefaultGameObjectInjectionWorld
                ?? throw new InvalidOperationException("The default ECS world does not exist; Entities bootstrap must run before the scene loads.");
            var app = Parent != null ? Parent.Container : throw new InvalidOperationException("PitLifetimeScope needs the app's scope over it: VContainerSettings.asset must be a preloaded asset (Player settings) with AppLifetimeScope.prefab as its root scope.");
            var flow = app.Resolve<GameFlow>();

            new GameInstaller(world, _presentationScene, _presentationConfig, _contentCatalog, app.Resolve<GameSettings>(), _uiConfig, _uiCanvas).Install(builder);
            builder.Register<IGameExit, GameExit>(Lifetime.Singleton);
            new SaveInstaller(app.Resolve<SaveSlots>().PathOf(flow.Slot), app.Resolve<AtomicFile>(), flow.IsNewGame).Install(builder);
        }
    }
}
