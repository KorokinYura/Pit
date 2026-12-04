using Unity.Entities;

namespace Pit.Save
{
    public sealed class SaveService : ISaveService
    {
        /// <summary>The copy of a save as it was before a load repaired it.</summary>
        private const string UnrepairedLabel = "before-repair";
        private const string UnreadableLabel = "broken";

        private readonly World _world;
        private readonly ISaveStore _store;
        private readonly SaveSerializer _serializer;
        private readonly SaveWriter _writer;
        private readonly SaveLoader _loader;

        public SaveService(World world, ISaveStore store, SaveSerializer serializer, SaveWriter writer, SaveLoader loader)
        {
            _world = world;
            _store = store;
            _serializer = serializer;
            _writer = writer;
            _loader = loader;
        }

        public void Save()
        {
            _store.Write(_serializer.Serialize(_writer.Write(_world)));
        }

        public SaveLoadReport? Load()
        {
            return _store.TryRead(out string json) ? _loader.Load(_world, _serializer.Deserialize(json)) : null;
        }

        public string KeepUnrepairedCopy()
        {
            return _store.KeepCopy(UnrepairedLabel);
        }

        public string SetAsideUnreadable()
        {
            return _store.SetAside(UnreadableLabel);
        }
    }
}
