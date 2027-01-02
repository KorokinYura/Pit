using System;
using Pit.Sim.Content;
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
        public readonly ContentId ClassId;
        /// <summary>The class's display name.</summary>
        public readonly string ClassName;
        public readonly int Level;
        /// <summary>Gained on this level.</summary>
        public readonly long Xp;
        /// <summary>What this level takes.</summary>
        public readonly long XpToNext;
        /// <summary>Full for a living character in the hub; 0 for a dead one.</summary>
        public readonly int Health;
        public readonly int MaxHealth;
        /// <summary>Not a hundredth is missing (<see cref="CharacterHealth.IsFull"/>), which <see cref="Health"/>, rounded up, can't tell; false for a dead one.</summary>
        public readonly bool IsHealthFull;
        /// <summary>Full for a living character in the hub; 0 for a dead one.</summary>
        public readonly int Mana;
        public readonly int MaxMana;
        /// <summary>Fallen: it lies in its group's location, or, right after a load, waits in the hub with its group.</summary>
        public readonly bool IsDead;
        /// <summary>It leads its group: as the simulation picks the leader in a location, the first member that is not fallen in the hub.</summary>
        public readonly bool IsLeader;
        /// <summary>Under manual control, in the hub too: its autobattle is off.</summary>
        public readonly bool IsByHand;
        /// <summary>Alive in a location, and a blow or a shot hit it, a parried one too, within <see cref="PresentationConfig.AttackedSeconds"/>; damage over time doesn't count.</summary>
        public readonly bool IsAttacked;
        public readonly int EffectCount;
        /// <summary>Index of its first effect in <see cref="RosterSnapshot.Effects"/>.</summary>
        public readonly int FirstEffect;

        public RosterCharacter(Entity character, ulong id, in FixedString64Bytes name, ContentId classId, string className, int level, long xp, long xpToNext, int health, int maxHealth, bool isHealthFull, int mana, int maxMana, bool isDead, bool isLeader, bool isByHand, bool isAttacked, int firstEffect, int effectCount)
        {
            Character = character;
            Id = id;
            Name = name;
            ClassId = classId;
            ClassName = className;
            Level = level;
            Xp = xp;
            XpToNext = xpToNext;
            Health = health;
            MaxHealth = maxHealth;
            IsHealthFull = isHealthFull;
            Mana = mana;
            MaxMana = maxMana;
            IsDead = isDead;
            IsLeader = isLeader;
            IsByHand = isByHand;
            IsAttacked = isAttacked;
            FirstEffect = firstEffect;
            EffectCount = effectCount;
        }

        /// <summary>From 0 to 1; 0 for a dead one.</summary>
        public float HealthShare => MaxHealth > 0 && !IsDead ? (float)Health / MaxHealth : 0f;

        /// <summary>From 0 to 1; 0 for a dead one.</summary>
        public float ManaShare => MaxMana > 0 && !IsDead ? (float)Mana / MaxMana : 0f;

        public string DescribeClass()
        {
            return $"{ClassName}, level {Level}";
        }

        /// <summary>For a narrow row: cut, it loses the class's end and not the level.</summary>
        public string DescribeLevelFirst()
        {
            return $"Level {Level}, {ClassName}";
        }

        public bool Equals(RosterCharacter other)
        {
            return Character == other.Character
                && Id == other.Id
                && Name == other.Name
                && ClassId == other.ClassId
                && ClassName == other.ClassName
                && Level == other.Level
                && Xp == other.Xp
                && XpToNext == other.XpToNext
                && Health == other.Health
                && MaxHealth == other.MaxHealth
                && IsHealthFull == other.IsHealthFull
                && Mana == other.Mana
                && MaxMana == other.MaxMana
                && IsDead == other.IsDead
                && IsLeader == other.IsLeader
                && IsByHand == other.IsByHand
                && IsAttacked == other.IsAttacked
                && FirstEffect == other.FirstEffect
                && EffectCount == other.EffectCount;
        }

        public override bool Equals(object? obj)
        {
            return obj is RosterCharacter other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Character, Id, Level, Xp, HashCode.Combine(Health, Mana), IsDead, IsLeader, EffectCount);
        }
    }
}
