using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Items;
using UnityEngine;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// What the tavern shows of a class, made by <see cref="TavernReader"/> when the content changed (decision 46): its
    /// name and icon, whether it can be the first character, its level 1 numbers without gear, what it starts wearing and
    /// the equipment its drawing wears (the starting gear in the slots CharacterFactory puts it in, the helmet slot empty).
    /// </summary>
    public sealed class ClassFacts
    {
        public ClassFacts(ContentId id, string name, Sprite? icon, bool isStarter, string statsTitle, int health, int attack, int defense, IReadOnlyList<string> wearing, EquipmentSlot[] equipment)
        {
            Id = id;
            Name = name;
            Icon = icon;
            IsStarter = isStarter;
            StatsTitle = statsTitle;
            Health = health;
            Attack = attack;
            Defense = defense;
            Wearing = wearing;
            Equipment = equipment;
        }

        public ContentId Id { get; }

        public string Name { get; }

        public Sprite? Icon { get; }

        /// <summary>A starter class can be the first character of a game.</summary>
        public bool IsStarter { get; }

        /// <summary>"&lt;class&gt;, level 1".</summary>
        public string StatsTitle { get; }

        public int Health { get; }

        public int Attack { get; }

        public int Defense { get; }

        /// <summary>The starting items' names, in the class's order.</summary>
        public IReadOnlyList<string> Wearing { get; }

        /// <summary>EquipmentLayout.Count slots, for the drawing only.</summary>
        public EquipmentSlot[] Equipment { get; }
    }
}
