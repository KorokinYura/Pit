using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Village
{
    /// <summary>
    /// One walker of the hub's village: the character or the villager it draws, its view, where it stands or walks (local
    /// to the hub, in cells), the walk spot it is at, the spot it walks to and how long it still stands. Plain data:
    /// <see cref="HubWalkers"/> moves and draws it.
    /// </summary>
    public sealed class Walker
    {
        public Walker(Entity character, VillagerAsset? villager, int index, UnitView view)
        {
            Character = character;
            Villager = villager;
            Index = index;
            View = view;
        }

        /// <summary>The player's character it draws; Entity.Null for a villager.</summary>
        public Entity Character { get; }

        /// <summary>The villager it draws; null for a character.</summary>
        public VillagerAsset? Villager { get; }

        /// <summary>A villager's place in the hub's list (its loop phase, as a unit's entity index); a character's entity index.</summary>
        public int Index { get; }

        public bool IsVillager => Villager != null;

        public UnitView View { get; }

        /// <summary>Where it stands or walks now, local to the hub, in cells.</summary>
        public float2 Position { get; set; }

        /// <summary>The walk spot it stands at or walked from; -1 when the map has none (it stands at the entry).</summary>
        public int Spot { get; set; } = -1;

        /// <summary>The walk spot it walks to; -1 while it stands.</summary>
        public int Target { get; set; } = -1;

        /// <summary>Seconds (scaled) it still stands before it walks on.</summary>
        public float IdleLeft { get; set; }

        /// <summary>Seen in the roster's last read of the hub's characters (a villager always is).</summary>
        public bool IsPresent { get; set; }

        /// <summary>A character's equipment items (by slot) as last styled; empty for a villager.</summary>
        internal ContentId[] Worn { get; set; } = System.Array.Empty<ContentId>();

        /// <summary>A character's appearance as last styled; meaningful only with <see cref="HasLook"/>.</summary>
        internal Appearance Look { get; set; }

        /// <summary>Whether the character was last styled with an appearance.</summary>
        internal bool HasLook { get; set; }
    }
}
