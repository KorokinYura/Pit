using System;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>One character as the interface lists it.</summary>
    public readonly struct RosterCharacter : IEquatable<RosterCharacter>
    {
        public readonly Entity Character;
        /// <summary>The character's PersistentId.</summary>
        public readonly ulong Id;
        public readonly FixedString64Bytes Name;
        /// <summary>The class's display name.</summary>
        public readonly string ClassName;
        public readonly int Level;
        /// <summary>Full for a living character in the hub; 0 for a dead one.</summary>
        public readonly int Health;
        public readonly int MaxHealth;
        /// <summary>Fallen: it lies in its group's location, or, right after a load, waits in the hub with its group.</summary>
        public readonly bool IsDead;

        public RosterCharacter(Entity character, ulong id, in FixedString64Bytes name, string className, int level, int health, int maxHealth, bool isDead)
        {
            Character = character;
            Id = id;
            Name = name;
            ClassName = className;
            Level = level;
            Health = health;
            MaxHealth = maxHealth;
            IsDead = isDead;
        }

        /// <summary>From 0 to 1; 0 for a dead one.</summary>
        public float HealthShare => MaxHealth > 0 && !IsDead ? (float)Health / MaxHealth : 0f;

        public string DescribeClass()
        {
            return $"{ClassName}, level {Level}";
        }

        public bool Equals(RosterCharacter other)
        {
            return Character == other.Character
                && Id == other.Id
                && Name == other.Name
                && ClassName == other.ClassName
                && Level == other.Level
                && Health == other.Health
                && MaxHealth == other.MaxHealth
                && IsDead == other.IsDead;
        }

        public override bool Equals(object? obj)
        {
            return obj is RosterCharacter other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Character, Id, Level, Health, MaxHealth, IsDead);
        }
    }
}
