using System.Collections.Generic;
using Pit.Presentation.Items;
using Unity.Collections;

namespace Pit.UI.Enhancing
{
    /// <summary>What an enhancement window shows. <see cref="EnhancementReader"/> fills it in place.</summary>
    public sealed class EnhancementSnapshot
    {
        private const int SureChance = 1000;

        private readonly List<EnhancementBonus> _bonuses = new List<EnhancementBonus>();
        private readonly List<OfferedScroll> _scrolls = new List<OfferedScroll>();

        /// <summary>The character's.</summary>
        public FixedString64Bytes Name { get; private set; }

        /// <summary>The item to enhance.</summary>
        public SlotItem Item { get; private set; }

        /// <summary>The item is the stash's, so its crystals go there when it breaks; a character's go to its bag.</summary>
        public bool IsStashItem { get; private set; }

        public int MaxLevel { get; private set; }

        /// <summary>The set pieces the window's character wears, which the item's text counts; the default value for the stash's window.</summary>
        public WornSets Sets { get; private set; }

        /// <summary>The next attempt's; 0 when there can be none.</summary>
        public int ChancePermille { get; private set; }

        /// <summary>The chosen scroll's stack.</summary>
        public OfferedScroll Scroll { get; private set; }

        /// <summary>The chosen scroll keeps an item it fails on.</summary>
        public bool IsScrollStable { get; private set; }

        /// <summary>Why the item can't be enhanced with the scroll; null for nothing against it.</summary>
        public string? Refusal { get; private set; }

        /// <summary>The stats that the item's enhancement raises.</summary>
        public IReadOnlyList<EnhancementBonus> Bonuses => _bonuses;

        /// <summary>The bag's scrolls that the item takes; all of them without an item.</summary>
        public IReadOnlyList<OfferedScroll> Scrolls => _scrolls;

        public bool HasItem => !Item.Id.IsNone;

        public bool HasScroll => !Scroll.Item.Id.IsNone;

        /// <summary>The item can have one level more.</summary>
        public bool HasNext => ChancePermille > 0;

        public bool CanEnhance => HasItem && HasScroll && Refusal == null;

        public bool CanFail => ChancePermille < SureChance;

        /// <summary>A failure would break the item.</summary>
        public bool IsRisky => HasItem && HasScroll && CanFail && !IsScrollStable;

        /// <summary>Returns whether anything differs from before, as the other setters do.</summary>
        internal bool SetName(in FixedString64Bytes name)
        {
            bool isChanged = name != Name;
            Name = name;
            return isChanged;
        }

        internal bool SetItem(in SlotItem item, bool isStashItem, int maxLevel, int chancePermille)
        {
            bool isChanged = !item.Equals(Item) || isStashItem != IsStashItem || maxLevel != MaxLevel || chancePermille != ChancePermille;
            Item = item;
            IsStashItem = isStashItem;
            MaxLevel = maxLevel;
            ChancePermille = chancePermille;
            return isChanged;
        }

        internal bool SetChosen(in OfferedScroll scroll, bool isStable)
        {
            bool isChanged = !scroll.Equals(Scroll) || isStable != IsScrollStable;
            Scroll = scroll;
            IsScrollStable = isStable;
            return isChanged;
        }

        internal bool SetSets(in WornSets sets)
        {
            bool isChanged = !sets.Equals(Sets);
            Sets = sets;
            return isChanged;
        }

        internal bool SetRefusal(string? refusal)
        {
            bool isChanged = refusal != Refusal;
            Refusal = refusal;
            return isChanged;
        }

        internal bool SetBonus(int index, in EnhancementBonus bonus)
        {
            if (index == _bonuses.Count)
            {
                _bonuses.Add(bonus);
                return true;
            }

            bool isChanged = !_bonuses[index].Equals(bonus);
            _bonuses[index] = bonus;
            return isChanged;
        }

        /// <summary>How many bonuses there are.</summary>
        internal bool EndBonusesAt(int count)
        {
            bool isChanged = _bonuses.Count > count;
            _bonuses.RemoveRange(count, _bonuses.Count - count);
            return isChanged;
        }

        internal bool SetScroll(int index, in OfferedScroll scroll)
        {
            if (index == _scrolls.Count)
            {
                _scrolls.Add(scroll);
                return true;
            }

            bool isChanged = !_scrolls[index].Equals(scroll);
            _scrolls[index] = scroll;
            return isChanged;
        }

        /// <summary>How many scrolls there are.</summary>
        internal bool EndScrollsAt(int count)
        {
            bool isChanged = _scrolls.Count > count;
            _scrolls.RemoveRange(count, _scrolls.Count - count);
            return isChanged;
        }
    }
}
