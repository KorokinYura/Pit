using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>What a drag carries, as the player saw it when it began: the fields of its <see cref="Kind"/> are set. The default value is no drag.</summary>
    public readonly struct DragPayload
    {
        public readonly DragKind Kind;
        /// <summary>The character it comes from; a character's own drag: the character.</summary>
        public readonly Entity Character;
        /// <summary>A bar slot's index on the skill bar, or an item's slot in its container.</summary>
        public readonly int Slot;
        /// <summary>What the bar slot held.</summary>
        public readonly SkillBarSlot BarSlot;
        /// <summary>Where the item is.</summary>
        public readonly ItemContainerRef Container;
        public readonly ContentId ItemId;
        /// <summary>The upgraded item's instance; <see cref="Entity.Null"/> for a stack or a fresh item.</summary>
        public readonly Entity Instance;
        public readonly ContentId SkillId;
        public readonly CharacterDrag Dragged;

        /// <summary>A slot of the bottom bar.</summary>
        public DragPayload(Entity character, int slot, in SkillBarSlot barSlot) : this()
        {
            Kind = DragKind.BarSlot;
            Character = character;
            Slot = slot;
            BarSlot = barSlot;
        }

        /// <summary>An item of a container.</summary>
        public DragPayload(Entity character, in ItemContainerRef container, int slot, ContentId itemId, Entity instance) : this()
        {
            Kind = DragKind.Item;
            Character = character;
            Container = container;
            Slot = slot;
            ItemId = itemId;
            Instance = instance;
        }

        /// <summary>A skill the character knows.</summary>
        public DragPayload(Entity character, ContentId skillId) : this()
        {
            Kind = DragKind.Skill;
            Character = character;
            SkillId = skillId;
        }

        /// <summary>A character in a list.</summary>
        public DragPayload(in CharacterDrag dragged) : this()
        {
            Kind = DragKind.Character;
            Character = dragged.Character;
            Dragged = dragged;
        }

        /// <summary>Whether it carries the same item of the same slot.</summary>
        public bool IsSameItemAs(in DragPayload other)
        {
            return Slot == other.Slot && Container.Equals(other.Container) && ItemId == other.ItemId && Instance == other.Instance;
        }
    }
}
