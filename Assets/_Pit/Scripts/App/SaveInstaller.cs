using Pit.Save;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>Registers saving to one file and the session that loads it at start and saves it at quit.</summary>
    public sealed class SaveInstaller : IInstaller
    {
        private readonly string _savePath;

        public SaveInstaller(string savePath)
        {
            _savePath = savePath;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance<ISaveStore>(new FileSaveStore(_savePath));
            builder.Register<SaveSerializer>(Lifetime.Singleton);
            builder.Register<SaveWriter>(Lifetime.Singleton);
            builder.Register<SaveLoader>(Lifetime.Singleton);
            builder.Register<ISaveService, SaveService>(Lifetime.Singleton);
            builder.RegisterEntryPoint<SaveSession>();
        }
    }
}
