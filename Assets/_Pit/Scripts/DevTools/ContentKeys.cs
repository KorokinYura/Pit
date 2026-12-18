using System.Collections.Generic;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// The definition keys of classes, items (and their content order), enemies, locations and look options, read from the content blob on first
    /// use, once it exists, and again whenever the content entity is replaced (in the editor a SubScene is streamed in
    /// again during play when its baked content changed); "?" for an id the asked kind doesn't know, and for every id
    /// while there is no content. Each kind has its own dictionary, so two kinds with an equal id never overwrite each other. The look options' keys are also kept as the debug panel's pickers list them (<see cref="Appearance"/>).
    /// </summary>
    public sealed class ContentKeys
    {
        private const string Unknown = "?";
        private readonly List<ContentId> _noItems = new List<ContentId>();

        private readonly EntityQuery _content;
        private Keys? _keys;
        private AppearanceKeys _appearance;
        private int _contentVersion;

        public ContentKeys(World world)
        {
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _appearance = Pickers(new List<string>(), new List<string>(), new List<string>(), new List<string>());
        }

        /// <summary>The look options' keys in content order (the hairstyles by body), the beards after <see cref="CharacterView.NoBeard"/>; empty lists (but that) without content.</summary>
        public AppearanceKeys Appearance
        {
            get
            {
                Refresh();
                return _appearance;
            }
        }

        /// <summary>
        /// The items in content order; a new list whenever the content is read again, the same one until then. Empty
        /// without content.
        /// </summary>
        public IReadOnlyList<ContentId> Items
        {
            get
            {
                Refresh();
                return (IReadOnlyList<ContentId>?)_keys?.ItemOrder ?? _noItems;
            }
        }

        public string OfClass(ContentId id)
        {
            Refresh();
            return Find(_keys?.Classes, id);
        }

        public string OfItem(ContentId id)
        {
            Refresh();
            return Find(_keys?.Items, id);
        }

        public string OfEnemy(ContentId id)
        {
            Refresh();
            return Find(_keys?.Enemies, id);
        }

        public string OfLocation(ContentId id)
        {
            Refresh();
            return Find(_keys?.Locations, id);
        }

        /// <summary>The key of a hairstyle, beard or skin tone.</summary>
        public string OfAppearance(ContentId id)
        {
            Refresh();
            return Find(_keys?.Appearance, id);
        }

        private string Find(Dictionary<ContentId, string>? kind, ContentId id)
        {
            return kind != null && kind.TryGetValue(id, out var key) ? key : Unknown;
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

        private Keys? Load()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var database))
            {
                _appearance = Pickers(new List<string>(), new List<string>(), new List<string>(), new List<string>());
                return null;
            }

            ref var blob = ref database.Blob.Value;
            var keys = new Keys();
            for (int i = 0; i < blob.Classes.Length; i++)
            {
                keys.Classes[blob.Classes[i].Id] = blob.Classes[i].Key.ToString();
            }

            for (int i = 0; i < blob.Items.Length; i++)
            {
                keys.Items[blob.Items[i].Id] = blob.Items[i].Key.ToString();
                keys.ItemOrder.Add(blob.Items[i].Id);
            }

            for (int i = 0; i < blob.Enemies.Length; i++)
            {
                keys.Enemies[blob.Enemies[i].Id] = blob.Enemies[i].Key.ToString();
            }

            for (int i = 0; i < blob.Locations.Length; i++)
            {
                keys.Locations[blob.Locations[i].Id] = blob.Locations[i].Key.ToString();
            }

            var maleHairstyles = new List<string>();
            var femaleHairstyles = new List<string>();
            var beards = new List<string>();
            var skinTones = new List<string>();
            AddKeys(ref blob.Appearance.MaleHairstyles, keys.Appearance, maleHairstyles);
            AddKeys(ref blob.Appearance.FemaleHairstyles, keys.Appearance, femaleHairstyles);
            AddKeys(ref blob.Appearance.Beards, keys.Appearance, beards);
            AddKeys(ref blob.Appearance.SkinTones, keys.Appearance, skinTones);
            _appearance = Pickers(maleHairstyles, femaleHairstyles, beards, skinTones);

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

        private AppearanceKeys Pickers(List<string> maleHairstyles, List<string> femaleHairstyles, List<string> beards, List<string> skinTones)
        {
            beards.Insert(0, CharacterView.NoBeard);
            return new AppearanceKeys(maleHairstyles, femaleHairstyles, beards, skinTones);
        }

        private sealed class Keys
        {
            public readonly Dictionary<ContentId, string> Classes = new Dictionary<ContentId, string>();
            public readonly Dictionary<ContentId, string> Items = new Dictionary<ContentId, string>();
            public readonly List<ContentId> ItemOrder = new List<ContentId>();
            public readonly Dictionary<ContentId, string> Enemies = new Dictionary<ContentId, string>();
            public readonly Dictionary<ContentId, string> Locations = new Dictionary<ContentId, string>();
            public readonly Dictionary<ContentId, string> Appearance = new Dictionary<ContentId, string>();
        }
    }
}
