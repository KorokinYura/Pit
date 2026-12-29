using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// What the tavern and a new game show of a class, made by <see cref="TavernReader"/> when the content changed (decision 46): its
    /// name and icon, whether it can be the first character, the numbers of its hire, how it plays, the skills it starts with, what it starts wearing and
    /// the equipment its drawing wears (the starting gear in the slots CharacterFactory puts it in, the helmet slot empty).
    /// </summary>
    public sealed class ClassFacts
    {
        public ClassFacts(ContentId id, string name, Sprite? icon, bool isStarter, string statsTitle, in ShownStats stats, IReadOnlyList<string> wearing, EquipmentSlot[] equipment, IReadOnlyList<string> lines, IReadOnlyList<ContentId> skills, in SkillUser user)
        {
            Id = id;
            Name = name;
            Icon = icon;
            IsStarter = isStarter;
            StatsTitle = statsTitle;
            Stats = stats;
            Wearing = wearing;
            Equipment = equipment;
            Lines = lines;
            Skills = skills;
            User = user;
        }

        public ContentId Id { get; }

        public string Name { get; }

        public Sprite? Icon { get; }

        /// <summary>A starter class can be the first character of a game.</summary>
        public bool IsStarter { get; }

        /// <summary>"&lt;class&gt;, level 1".</summary>
        public string StatsTitle { get; }

        /// <summary>A new hire's, its starting gear counted (<see cref="HireStats"/>).</summary>
        public ShownStats Stats { get; }

        /// <summary>The starting items' names, in the class's order.</summary>
        public IReadOnlyList<string> Wearing { get; }

        /// <summary>EquipmentLayout.Count slots, for the drawing only.</summary>
        public EquipmentSlot[] Equipment { get; }

        /// <summary>How the class plays, line by line; none for a class that can't be the first character.</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>What a new character knows, in the class's order, without the basic attack.</summary>
        public IReadOnlyList<ContentId> Skills { get; }

        /// <summary>What a new character brings to its skills, for their tooltips.</summary>
        public SkillUser User { get; }
    }
}
