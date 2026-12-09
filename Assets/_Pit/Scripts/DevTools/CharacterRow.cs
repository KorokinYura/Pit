using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>One character as the debug panel shows it.</summary>
    public sealed class CharacterRow : IEntityRow
    {
        public CharacterRow(Entity entity, string name, string classKey, int level, long xp, long xpToNext, int health, int maxHealth, Entity group, string place, bool isDead, ControlMode mode, float searchRadius, Appearance appearance, string hairKey, string beardKey, string skinKey, IReadOnlyList<string> inventory)
        {
            Entity = entity;
            Name = name;
            ClassKey = classKey;
            Level = level;
            Xp = xp;
            XpToNext = xpToNext;
            Health = health;
            MaxHealth = maxHealth;
            Group = group;
            Place = place;
            IsDead = isDead;
            Mode = mode;
            SearchRadius = searchRadius;
            Appearance = appearance;
            HairKey = hairKey;
            BeardKey = beardKey;
            SkinKey = skinKey;
            Inventory = inventory;
        }

        public Entity Entity { get; }

        public string Name { get; }

        public string ClassKey { get; }

        public int Level { get; }

        public long Xp { get; }

        /// <summary>Experience needed from this level to the next.</summary>
        public long XpToNext { get; }

        /// <summary>0 for a character that is not a unit (pool, hub, dead).</summary>
        public int Health { get; }

        /// <summary>0 for a character that is not a unit (pool, hub, dead).</summary>
        public int MaxHealth { get; }

        /// <summary>Entity.Null in the pool.</summary>
        public Entity Group { get; }

        public bool IsInPool => Group == Entity.Null;

        /// <summary>"pool", "hub" or the location's key; a dead character's is its group's location.</summary>
        public string Place { get; }

        /// <summary>Fallen: dead in its group's location, its body lying there, still in the group, until it rejoins.</summary>
        public bool IsDead { get; }

        public ControlMode Mode { get; }

        /// <summary>How far autobattle looks for enemies and loot (edge distance).</summary>
        public float SearchRadius { get; }

        public Appearance Appearance { get; }

        public string HairKey { get; }

        /// <summary><see cref="CharacterView.NoBeard"/> for none.</summary>
        public string BeardKey { get; }

        public string SkinKey { get; }

        /// <summary>Non-empty slots in slot order: "rat_tail ×12", with " (locked)" after a locked one.</summary>
        public IReadOnlyList<string> Inventory { get; }
    }
}
