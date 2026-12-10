using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// What the bottom bar shows: the selected character and its whole skill bar, every page. <see cref="BottomBarReader"/>
    /// fills a spare one and swaps it in, then reuses the old one: don't keep a reference past the frame.
    /// </summary>
    public sealed class BottomBarSnapshot
    {
        /// <summary>The selected character; <see cref="Entity.Null"/> when none is.</summary>
        public Entity Character { get; set; }

        /// <summary>The character's PersistentId.</summary>
        public ulong Id { get; set; }

        public FixedString64Bytes Name { get; set; }

        public int Health { get; set; }

        public int MaxHealth { get; set; }

        public ControlMode Mode { get; set; }

        /// <summary>As many as the character's skill bar has.</summary>
        public List<BottomBarSlot> Slots { get; } = new List<BottomBarSlot>();

        public bool IsEmpty => Character == Entity.Null;

        public bool IsAuto => !IsEmpty && Mode == ControlMode.Auto;

        public void Clear()
        {
            Character = Entity.Null;
            Id = 0;
            Name = default;
            Health = 0;
            MaxHealth = 0;
            Mode = default;
            Slots.Clear();
        }

        public bool IsSameAs(BottomBarSnapshot other)
        {
            if (Character != other.Character
                || Id != other.Id
                || Name != other.Name
                || Health != other.Health
                || MaxHealth != other.MaxHealth
                || Mode != other.Mode
                || Slots.Count != other.Slots.Count)
            {
                return false;
            }

            for (int i = 0; i < Slots.Count; i++)
            {
                if (!Slots[i].Equals(other.Slots[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
