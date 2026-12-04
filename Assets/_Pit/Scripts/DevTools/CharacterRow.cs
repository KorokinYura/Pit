using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>One character as the debug panel shows it.</summary>
    public sealed class CharacterRow : IEntityRow
    {
        public CharacterRow(Entity entity, string name, string classKey, int level, long xp, long xpToNext, int health, int maxHealth, Entity group, string place, ControlMode mode, IReadOnlyList<string> inventory)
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
            Mode = mode;
            Inventory = inventory;
        }

        public Entity Entity { get; }

        public string Name { get; }

        public string ClassKey { get; }

        public int Level { get; }

        public long Xp { get; }

        /// <summary>Experience needed from this level to the next.</summary>
        public long XpToNext { get; }

        /// <summary>0 outside a location.</summary>
        public int Health { get; }

        /// <summary>0 outside a location (in the pool or the hub).</summary>
        public int MaxHealth { get; }

        /// <summary>Entity.Null in the pool.</summary>
        public Entity Group { get; }

        public bool IsInPool => Group == Entity.Null;

        /// <summary>"pool", "hub" or the location's key.</summary>
        public string Place { get; }

        public ControlMode Mode { get; }

        /// <summary>Non-empty slots in slot order: "rat_tail ×12", with " (locked)" after a locked one.</summary>
        public IReadOnlyList<string> Inventory { get; }
    }
}
