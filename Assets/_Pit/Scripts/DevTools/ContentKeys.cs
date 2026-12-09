using System.Collections.Generic;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// The definition keys of classes, items, enemies, locations and look options, read from the content blob on first
    /// use, once it exists, and again whenever the content entity is replaced (in the editor a SubScene is streamed in
    /// again during play when its baked content changed); "?" for an id it doesn't know, and for every id while there is
    /// no content.
    /// </summary>
    public sealed class ContentKeys
    {
        private const string Unknown = "?";

        private readonly EntityQuery _content;
        private Dictionary<ContentId, string>? _keys;
        private int _contentVersion;

        public ContentKeys(World world)
        {
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public string Of(ContentId id)
        {
            // Changes whenever a content entity is created or destroyed.
            int contentVersion = _content.GetCombinedComponentOrderVersion(false);
            if (_keys == null || contentVersion != _contentVersion)
            {
                _contentVersion = contentVersion;
                _keys = Load();
            }

            return _keys != null && _keys.TryGetValue(id, out var key) ? key : Unknown;
        }

        private Dictionary<ContentId, string>? Load()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                return null;
            }

            ref var blob = ref database.Blob.Value;
            var keys = new Dictionary<ContentId, string>();
            for (int i = 0; i < blob.Classes.Length; i++)
            {
                keys[blob.Classes[i].Id] = blob.Classes[i].Key.ToString();
            }

            for (int i = 0; i < blob.Items.Length; i++)
            {
                keys[blob.Items[i].Id] = blob.Items[i].Key.ToString();
            }

            for (int i = 0; i < blob.Enemies.Length; i++)
            {
                keys[blob.Enemies[i].Id] = blob.Enemies[i].Key.ToString();
            }

            for (int i = 0; i < blob.Locations.Length; i++)
            {
                keys[blob.Locations[i].Id] = blob.Locations[i].Key.ToString();
            }

            AddKeys(ref blob.Appearance.Hairstyles, keys);
            AddKeys(ref blob.Appearance.Beards, keys);
            AddKeys(ref blob.Appearance.SkinTones, keys);

            return keys;
        }

        private void AddKeys(ref BlobArray<AppearanceOptionBlob> options, Dictionary<ContentId, string> keys)
        {
            for (int i = 0; i < options.Length; i++)
            {
                keys[options[i].Id] = options[i].Key.ToString();
            }
        }
    }
}
