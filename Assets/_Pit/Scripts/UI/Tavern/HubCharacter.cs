using System;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// A living character in the hub as the tavern's Looks list shows it (decision 53), kept by <see cref="TavernReader"/>
    /// while it is listed and changed in place: its name and "Level N, &lt;class&gt;" as the groups window writes them, its
    /// look and what it wears. <see cref="Version"/> grows with every change, so a row draws it again only then.
    /// </summary>
    public sealed class HubCharacter
    {
        internal readonly EquipmentSlot[] WornSlots;

        internal HubCharacter(Entity character, int slots)
        {
            Character = character;
            WornSlots = new EquipmentSlot[slots];
        }

        public Entity Character { get; }

        public string Name { get; internal set; } = "";

        public int Level => ReadLevel;

        public string ClassName => ReadClassName;

        /// <summary>"Level N, &lt;class&gt;".</summary>
        public string ClassLine { get; internal set; } = "";

        public ContentId ClassId { get; internal set; }

        public Appearance Look { get; internal set; }

        /// <summary>Its equipment slots as worn, the helmet's too; EquipmentLayout.Count of them.</summary>
        public ReadOnlySpan<EquipmentSlot> Worn => WornSlots;

        /// <summary>Grows with every change of what is in it.</summary>
        public uint Version { get; internal set; }

        // What its name and class line were made from, so they are made again only when it changed.
        internal Unity.Collections.FixedString64Bytes ReadName;
        internal string ReadClassName = "";
        internal int ReadLevel;
        // The roster read that listed it last.
        internal uint SeenAt;
    }
}
