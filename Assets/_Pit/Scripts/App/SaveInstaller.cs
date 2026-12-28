using System.IO;
using Pit.Save;
using VContainer;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>Registers saving to one file, and the session that loads it at start (finishing SimInstaller's LoadStatus, posting to its SaveNotices), autosaves it and saves it at quit.</summary>
    public sealed class SaveInstaller : IInstaller
    {
        private readonly string _savePath;
        private readonly AtomicFile _file;
        private readonly bool _isNewGame;

        /// <param name="isNewGame">The save at <paramref name="savePath"/>, if any, is not loaded but replaced.</param>
        public SaveInstaller(string savePath, AtomicFile file, bool isNewGame)
        {
            _savePath = savePath;
            _file = file;
            _isNewGame = isNewGame;
        }

        public void Install(IContainerBuilder builder)
        {
            builder.RegisterInstance<ISaveStore>(new FileSaveStore(_savePath, _file));
            builder.Register<SaveSerializer>(Lifetime.Singleton);
            builder.Register<SaveWriter>(Lifetime.Singleton);
            builder.Register<SaveLoader>(Lifetime.Singleton);
            builder.Register<ISaveService, SaveService>(Lifetime.Singleton);
            // The autosave's real time.
            builder.Register<ISaveClock, UnityTime>(Lifetime.Singleton);
            // As itself too: the game's exit saves through it. The folder is what the save message's Open folder opens.
            builder.RegisterEntryPoint<SaveSession>().AsSelf().WithParameter("folder", Path.GetDirectoryName(_savePath) ?? "").WithParameter("isNewGame", _isNewGame);
        }
    }
}
