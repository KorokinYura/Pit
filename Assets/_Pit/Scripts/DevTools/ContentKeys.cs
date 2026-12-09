using System.Collections.Generic;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// The definition keys of classes, items, enemies, locations and look options, read from the content blob on first
    /// use, once it exists, and again whenever the content entity is replaced (in the editor a SubScene is streamed in
    /// again during play when its baked content changed); "?" for an id it doesn't know, and for every id while there is
    /// no content. The look options' keys are also kept as the debug panel's pickers list them (<see cref="Appearance"/>).
    /// </summary>
    public sealed class ContentKeys
    {
        private const string Unknown = "?";

        private readonly EntityQuery _content;
        private Dictionary<ContentId, string>? _keys;
        private AppearanceKeys _appearance;
        private int _contentVersion;

        public ContentKeys(World world)
        {
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _appearance = Pickers(new List<string>(), new List<string>(), new List<string>());
        }

        /// <summary>The look options' keys in content order, the beards after <see cref="CharacterView.NoBeard"/>; empty lists (but that) without content.</summary>
        public AppearanceKeys Appearance
        {
            get
            {
                Refresh();
                return _appearance;
            }
        }

        public string Of(ContentId id)
        {
            Refresh();
            return _keys != null && _keys.TryGetValue(id, out var key) ? key : Unknown;
        }

        private void Refresh()
        {
            // Changes whenever a content entity is created or destroyed.
            int contentVersion = _content.GetCombinedComponentOrderVersion(false);
            if (_keys == null || contentVersion != _contentVersion)
            {
                _contentVersion = contentVersion;
                _keys = Load();
            }
        }

        private Dictionary<ContentId, string>? Load()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                _appearance = Pickers(new List<string>(), new List<string>(), new List<string>());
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

            var hairstyles = new List<string>();
            var beards = new List<string>();
            var skinTones = new List<string>();
            AddKeys(ref blob.Appearance.Hairstyles, keys, hairstyles);
            AddKeys(ref blob.Appearance.Beards, keys, beards);
            AddKeys(ref blob.Appearance.SkinTones, keys, skinTones);
            _appearance = Pickers(hairstyles, beards, skinTones);

            return keys;
        }

        private void AddKeys(ref BlobArray<AppearanceOptionBlob> options, Dictionary<ContentId, string> keys, List<string> ordered)
        {
            for (int i = 0; i < options.Length; i++)
            {
                string key = options[i].Key.ToString();
                keys[options[i].Id] = key;
                ordered.Add(key);
            }
        }

        private AppearanceKeys Pickers(List<string> hairstyles, List<string> beards, List<string> skinTones)
        {
            beards.Insert(0, CharacterView.NoBeard);
            return new AppearanceKeys(hairstyles, beards, skinTones);
        }
    }
}
