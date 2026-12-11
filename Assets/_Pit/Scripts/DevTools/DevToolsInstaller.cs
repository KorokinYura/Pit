using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Pit.DevTools
{
    /// <summary>
    /// Registers the debug panel and what it uses; shared by <see cref="DevToolsLifetimeScope"/> and tests. Needs the
    /// simulation World, the command senders (SimInstaller, the dev sender included) and the presentation
    /// (PresentationInstaller) from the parent scope.
    /// </summary>
    public sealed class DevToolsInstaller : IInstaller
    {
        private readonly UIDocument _document;
        private readonly DevToolsConfig _config;

        public DevToolsInstaller(UIDocument document, DevToolsConfig config)
        {
            _document = document;
            _config = config;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance(_document);
            builder.RegisterInstance(_config);
            builder.Register<ContentKeys>(Lifetime.Singleton);
            builder.Register<DebugSnapshotReader>(Lifetime.Singleton);
            builder.Register<ItemChoices>(Lifetime.Singleton);
            builder.Register<Recruiter>(Lifetime.Singleton);
            builder.Register<QuickStart>(Lifetime.Singleton);
            builder.Register<PanelPointer>(Lifetime.Singleton);
            builder.Register<PanelKeyboard>(Lifetime.Singleton);
            builder.RegisterEntryPoint<DebugPanel>();
        }
    }
}
