using Pit.Presentation.Follow;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using VContainer;
using VContainer.Unity;

namespace Pit.Presentation
{
    /// <summary>
    /// Registers the presentation: the scene objects, the config and the per-frame classes, driven by
    /// <see cref="PresentationLoop"/>. Needs the simulation World registered (SimInstaller).
    /// </summary>
    public sealed class PresentationInstaller : IInstaller
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;

        public PresentationInstaller(PresentationScene scene, PresentationConfig config)
        {
            _scene = scene;
            _config = config;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance(_scene);
            builder.RegisterInstance(_config);
            builder.Register<IsoProjection>(Lifetime.Singleton);
            builder.Register<WatchedLocation>(Lifetime.Singleton);
            builder.Register<MapView>(Lifetime.Singleton);
            builder.Register<TickClock>(Lifetime.Singleton);
            builder.Register<UnitViewFactory>(Lifetime.Singleton);
            builder.Register<UnitViews>(Lifetime.Singleton);
            builder.Register<LootViewFactory>(Lifetime.Singleton);
            builder.Register<LootViews>(Lifetime.Singleton);
            builder.Register<Selection>(Lifetime.Singleton);
            builder.Register<CameraRig>(Lifetime.Singleton);
            builder.RegisterEntryPoint<PresentationLoop>();
        }
    }
}
