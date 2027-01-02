using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Collections;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Armor set bonuses (Yura, 2026-12-20/21; Plan 06 M2): every step whose piece count is at most the number of the set's worn
    /// pieces is reached and adds its modifiers. An item can be in several sets (a step's gloves and boots) and counts in each, but
    /// of the sets that share a worn piece only one gives its bonuses: two pieces of different sets give none (Yura). The one place of
    /// that rule: PermanentStats adds the reached steps through it, and the item card and the tooltip ask it too (WornSets).
    /// <c>default(SetPieces)</c> is enough to call it.
    /// </summary>
    public struct SetPieces
    {
        /// <summary>A rank counts the pieces in steps of this, above every ArmorType, which ranks the sets of a count.</summary>
        private const int RankOfAPiece = 2 * (int)ArmorType.Heavy;
        /// <summary>Above the rank of any count.</summary>
        private const int RankOfGiving = 1 << 16;

        /// <summary>Adds the modifiers of every reached step, once (tagged with the set by the bake).</summary>
        public void AddReachedSteps(NativeList<StatModifier> modifiers, NativeArray<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var worn = Read(equipment, ref content);
            for (int i = 0; i < content.Sets.Length; i++)
            {
                ref var set = ref content.Sets[i];
                int count = worn.GivesBonuses(set.Id) ? worn.CountOf(set.Id) : 0;
                for (int s = 0; s < set.Steps.Length; s++)
                {
                    ref var step = ref set.Steps[s];
                    bool isReached = IsReached(step.Pieces, count);
                    for (int m = 0; isReached && m < step.Modifiers.Length; m++)
                    {
                        modifiers.Add(step.Modifiers[m]);
                    }
                }
            }
        }

        /// <summary>
        /// The worn set pieces and their sets. The sets are taken best first (<see cref="RankOf"/>), and one gives its bonuses unless
        /// it shares a worn piece with one that already does. An item missing from content or of no set is left out.
        /// </summary>
        public WornSetPieces Read(NativeArray<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var worn = new WornSetPieces(default(SkillRequirements).GearOf(equipment, ref content).Worn);
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                int item = equipment[slot].IsEmpty ? -1 : content.FindItem(equipment[slot].ItemId);
                if (item >= 0)
                {
                    worn.Add(ref content.Items[item]);
                }
            }

            var left = worn.Sets;
            while (left.Length > 0)
            {
                int best = FindBest(ref left, worn.Armor, ref content);
                ref var set = ref content.Sets[content.FindSet(left[best].Set)];
                left.RemoveAt(best);
                if (!SharesWithGiving(ref set, worn, ref content))
                {
                    worn.GiveBonuses(set.Id);
                }
            }

            return worn;
        }

        /// <summary>
        /// The one set an item shows: the one of its sets that gives its bonuses, else the best (<see cref="RankOf"/>); none for an
        /// item of no set.
        /// </summary>
        public ContentId ShownSetOf(ref ItemBlob item, in WornSetPieces worn, ref ContentBlob content)
        {
            var shown = default(ContentId);
            int shownRank = -1;
            for (int i = 0; i < item.SetIds.Length; i++)
            {
                ref var set = ref content.Sets[content.FindSet(item.SetIds[i])];
                int rank = RankOf(ref set, worn.CountOf(set.Id), worn.Armor) + (worn.GivesBonuses(set.Id) ? RankOfGiving : 0);
                if (rank > shownRank)
                {
                    shown = set.Id;
                    shownRank = rank;
                }
            }

            return shown;
        }

        /// <summary>Whether a step of this many pieces is reached at the set's count. Of sets with a worn piece in common only one adds its steps.</summary>
        public bool IsReached(int pieces, int count)
        {
            return pieces <= count;
        }

        /// <summary>The index of the best of the sets; there is one at least.</summary>
        private int FindBest(ref FixedList128Bytes<WornSetPieces.SetCount> sets, ArmorType worn, ref ContentBlob content)
        {
            int best = 0;
            int bestRank = -1;
            for (int i = 0; i < sets.Length; i++)
            {
                int rank = RankOf(ref content.Sets[content.FindSet(sets[i].Set)], sets[i].Count, worn);
                if (rank > bestRank)
                {
                    best = i;
                    bestRank = rank;
                }
            }

            return best;
        }

        /// <summary>More worn pieces rank higher; at a tie the set of the worn body armor's type, then robe, light, heavy.</summary>
        private int RankOf(ref SetBlob set, int count, ArmorType worn)
        {
            return (count * RankOfAPiece) + (set.Armor == worn ? RankOfAPiece - 1 : (int)ArmorType.Heavy - (int)set.Armor);
        }

        private bool SharesWithGiving(ref SetBlob set, in WornSetPieces worn, ref ContentBlob content)
        {
            for (int i = 0; i < set.ItemIds.Length; i++)
            {
                if (!worn.IsWorn(set.ItemIds[i]))
                {
                    continue;
                }

                ref var item = ref content.Items[content.FindItem(set.ItemIds[i])];
                for (int s = 0; s < item.SetIds.Length; s++)
                {
                    if (worn.GivesBonuses(item.SetIds[s]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
