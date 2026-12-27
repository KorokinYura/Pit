using VContainer;
using VContainer.Unity;

namespace Pit.DevTools
{
    /// <summary>
    /// Registers the Debug window and what it uses, and the version in the corner; shared by
    /// <see cref="DevToolsLifetimeScope"/> and tests. Needs the simulation World, the command senders (SimInstaller, the dev sender included), the presentation
    /// (PresentationInstaller) and the UI (UiInstaller) from the parent scope.
    /// </summary>
    public sealed class DevToolsInstaller : IInstaller
    {
        private readonly DevToolsConfig _config;

        public DevToolsInstaller(DevToolsConfig config)
        {
            _config = config;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance(_config);
            builder.Register<UnityTimeScale>(Lifetime.Singleton).As<ITimeScale>();
            builder.Register<GameSpeed>(Lifetime.Singleton);
            builder.Register<RejectionLog>(Lifetime.Singleton);
            builder.Register<Recruiter>(Lifetime.Singleton);
            builder.Register<QuickStart>(Lifetime.Singleton);
            builder.Register<DevItems>(Lifetime.Singleton);
            builder.Register<DebugWindowFactory>(Lifetime.Singleton);
            builder.Register<VersionLabel>(Lifetime.Singleton);
            builder.RegisterEntryPoint<DebugTools>();
        }
    }
}
