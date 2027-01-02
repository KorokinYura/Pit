using System;
using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Collections;

namespace Pit.Presentation.Items
{
    /// <summary>One character's items and what is drawn with them. <see cref="ItemsReader"/> fills it in place.</summary>
    public sealed class ItemsSnapshot
    {
        private readonly List<SlotItem> _bag = new List<SlotItem>();
        private readonly List<SlotItem> _equipment = new List<SlotItem>();
        private EquipmentSlot[] _worn = Array.Empty<EquipmentSlot>();

        public FixedString64Bytes Name { get; private set; }

        public ContentId ClassId { get; private set; }

        public bool IsDead { get; private set; }

        /// <summary>Not out in a location.</summary>
        public bool IsInHub { get; private set; }

        public Appearance? Appearance { get; private set; }

        /// <summary>What its known skills allow its hands (EquipmentFit.RightsOf).</summary>
        public HandRights HandRights { get; private set; }

        /// <summary>The off hand is empty and the main hand's weapon leaves no room there, not even for a shield (EquipmentFit.AreHandsValid).</summary>
        public bool IsOffHandBlocked { get; private set; }

        /// <summary>The inventory's slots, in order.</summary>
        public IReadOnlyList<SlotItem> Bag => _bag;

        /// <summary>The equipment's slots, by the layout's index.</summary>
        public IReadOnlyList<SlotItem> Equipment => _equipment;

        /// <summary>The set pieces it wears, which its items' cards and tooltips count.</summary>
        public WornSets Sets { get; private set; }

        /// <summary>The same slots as the simulation has them.</summary>
        public ReadOnlySpan<EquipmentSlot> Worn => _worn;

        /// <summary>Returns whether anything differs from before, as the other setters do.</summary>
        internal bool SetOwner(in RosterCharacter character, bool isInHub, Appearance? appearance)
        {
            if (Name == character.Name && ClassId == character.ClassId && IsDead == character.IsDead && IsInHub == isInHub && IsSame(appearance))
            {
                return false;
            }

            Name = character.Name;
            ClassId = character.ClassId;
            IsDead = character.IsDead;
            IsInHub = isInHub;
            Appearance = appearance;
            return true;
        }

        internal bool SetHands(in HandRights rights, bool isOffHandBlocked)
        {
            if (HandRights.Equals(rights) && IsOffHandBlocked == isOffHandBlocked)
            {
                return false;
            }

            HandRights = rights;
            IsOffHandBlocked = isOffHandBlocked;
            return true;
        }

        internal bool SetSets(in WornSets sets)
        {
            if (Sets.Equals(sets))
            {
                return false;
            }

            Sets = sets;
            return true;
        }

        internal bool SetBagSlot(int index, in SlotItem item)
        {
            return Set(_bag, index, item);
        }

        /// <summary>How many slots the inventory has.</summary>
        internal bool EndBagAt(int count)
        {
            if (_bag.Count <= count)
            {
                return false;
            }

            _bag.RemoveRange(count, _bag.Count - count);
            return true;
        }

        internal bool SetEquipmentSlot(int index, in EquipmentSlot slot, in SlotItem item)
        {
            if (index >= _worn.Length)
            {
                Array.Resize(ref _worn, index + 1);
            }

            _worn[index] = slot;
            return Set(_equipment, index, item);
        }

        private bool Set(List<SlotItem> slots, int index, in SlotItem item)
        {
            if (index == slots.Count)
            {
                slots.Add(item);
                return true;
            }

            if (slots[index].Equals(item))
            {
                return false;
            }

            slots[index] = item;
            return true;
        }

        private bool IsSame(Appearance? other)
        {
            return Appearance.HasValue == other.HasValue && Appearance.GetValueOrDefault().Equals(other.GetValueOrDefault());
        }
    }
}
