using System;
using System.Collections.Generic;

namespace Pit.Core.Content
{
    public sealed class ContentDb
    {
        private readonly Dictionary<string, ClassDef> _classes = new Dictionary<string, ClassDef>();
        private readonly Dictionary<string, SkillDef> _skills = new Dictionary<string, SkillDef>();
        private readonly Dictionary<string, EffectDef> _effects = new Dictionary<string, EffectDef>();
        private readonly Dictionary<string, EnemyDef> _enemies = new Dictionary<string, EnemyDef>();
        private readonly Dictionary<string, ItemDef> _items = new Dictionary<string, ItemDef>();
        private readonly Dictionary<string, LootTable> _loot = new Dictionary<string, LootTable>();
        private readonly Dictionary<string, LocationDef> _locations = new Dictionary<string, LocationDef>();

        public void Add(ClassDef def) => Put(_classes, def.Id, def);
        public void Add(SkillDef def) => Put(_skills, def.Id, def);
        public void Add(EffectDef def) => Put(_effects, def.Id, def);
        public void Add(EnemyDef def) => Put(_enemies, def.Id, def);
        public void Add(ItemDef def) => Put(_items, def.Id, def);
        public void Add(LootTable def) => Put(_loot, def.Id, def);
        public void Add(LocationDef def) => Put(_locations, def.Id, def);

        public ClassDef Class(string id) => Get(_classes, id, "class");
        public SkillDef Skill(string id) => Get(_skills, id, "skill");
        public EffectDef Effect(string id) => Get(_effects, id, "effect");
        public EnemyDef Enemy(string id) => Get(_enemies, id, "enemy");
        public ItemDef Item(string id) => Get(_items, id, "item");
        public LootTable Loot(string id) => Get(_loot, id, "loot table");
        public LocationDef Location(string id) => Get(_locations, id, "location");

        private static void Put<T>(Dictionary<string, T> map, string id, T def)
        {
            if (map.ContainsKey(id))
                throw new ArgumentException($"Duplicate {typeof(T).Name} id '{id}'", nameof(def));
            map.Add(id, def);
        }

        private static T Get<T>(Dictionary<string, T> map, string id, string kind)
        {
            if (!map.TryGetValue(id, out var def))
                throw new KeyNotFoundException($"Unknown {kind} id '{id}'");
            return def;
        }
    }
}
