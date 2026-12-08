using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>One character as the debug panel shows it.</summary>
    public sealed class CharacterRow : IEntityRow
    {
        public CharacterRow(Entity entity, string name, string classKey, int level, long xp, long xpToNext, int health, int maxHealth, Entity group, string place, bool isFallen, ControlMode mode, float searchRadius, IReadOnlyList<string> inventory)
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
            IsFallen = isFallen;
            Mode = mode;
            SearchRadius = searchRadius;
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

        /// <summary>"pool", "hub" or the location's key; "hub" for a fallen character.</summary>
        public string Place { get; }

        /// <summary>Died in its group's location and waits in the hub, still in the group, until it rejoins.</summary>
        public bool IsFallen { get; }

        public ControlMode Mode { get; }

        /// <summary>How far autobattle looks for enemies and loot (edge distance).</summary>
        public float SearchRadius { get; }

        /// <summary>Non-empty slots in slot order: "rat_tail ×12", with " (locked)" after a locked one.</summary>
        public IReadOnlyList<string> Inventory { get; }
    }
}
