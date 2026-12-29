using System;
using System.Collections.Generic;
using Pit.Save.Records;
using Unity.Entities;
using UnityEngine;

namespace Pit.Save
{
    public sealed class SaveService : ISaveService
    {
        /// <summary>The copy of a save as it was before a load repaired it.</summary>
        private const string UnrepairedLabel = "before-repair";
        private const string UnreadableLabel = "broken";
        /// <summary>A save without a character, which an older version could write over a good one.</summary>
        private const string EmptyLabel = "no-character";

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
            if (!_store.TryRead(out string json))
            {
                return null;
            }

            var save = _serializer.Deserialize(json);
            if (IsEmptyOverGoodBackup(save))
            {
                string asidePath = _store.SetAside(EmptyLabel);
                Debug.LogWarning($"Save: the save has no character and its backup has one; it was moved to {asidePath}, and the backup is loaded instead.");
                // The backup is the save now.
                _store.TryRead(out json);
                save = _serializer.Deserialize(json);
            }

            return _loader.Load(_world, save);
        }

        public string KeepUnrepairedCopy()
        {
            return _store.KeepCopy(UnrepairedLabel);
        }

        public string SetAsideUnreadable()
        {
            return _store.SetAside(UnreadableLabel);
        }

        public IReadOnlyList<string> SetAsideBeforeNewGame()
        {
            var paths = new List<string>();
            // Once a save is set aside, its backup, if any, is the save.
            while (_store.TryRead(out string json))
            {
                bool isReadable = TryDeserialize(json, out var save);
                if (isReadable && !IsEmptyOverGoodBackup(save!))
                {
                    break;
                }

                paths.Add(_store.SetAside(isReadable ? EmptyLabel : UnreadableLabel));
            }

            // The save left becomes the backup, over one that nobody has read.
            if (_store.TryReadBackup(out string backup) && !TryDeserialize(backup, out _))
            {
                paths.Add(_store.SetBackupAside(UnreadableLabel));
            }

            return paths;
        }

        private bool IsEmptyOverGoodBackup(SaveGame save)
        {
            return save.Characters.Count == 0
                && _store.TryReadBackup(out string json)
                && TryDeserialize(json, out var backup)
                && backup!.Characters.Count > 0;
        }

        private bool TryDeserialize(string json, out SaveGame? save)
        {
            try
            {
                save = _serializer.Deserialize(json);
                return true;
            }
            catch (Exception exception) when (exception is FormatException || exception is NotSupportedException)
            {
                save = null;
                return false;
            }
        }
    }
}
