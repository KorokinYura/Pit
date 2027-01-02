using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Collections;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Armor set bonuses (Yura, 2026-12-20/21; Plan 06 M2): every worn piece counts for exactly one set, and every step whose
    /// piece count is at most the set's count is reached and adds its modifiers. An item can be in several sets (a step's
    /// gloves and boots), so that two pieces of one set and two of another give both their bonuses (Yura). The one place of that rule:
    /// PermanentStats adds the reached steps through it, and the item card and the tooltip ask it too (WornSets).
    /// <c>default(SetPieces)</c> is enough to call it.
    /// </summary>
    public struct SetPieces
    {
        /// <summary>Adds the modifiers of every reached step of every set, once (tagged with the set by the bake).</summary>
        public void AddReachedSteps(NativeList<StatModifier> modifiers, NativeArray<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var dealt = Deal(equipment, ref content);
            for (int i = 0; i < content.Sets.Length; i++)
            {
                ref var set = ref content.Sets[i];
                int count = dealt.CountOf(set.Id);
                for (int s = 0; s < set.Steps.Length; s++)
                {
                    ref var step = ref set.Steps[s];
                    for (int m = 0; IsReached(ref step, count) && m < step.Modifiers.Length; m++)
                    {
                        modifiers.Add(step.Modifiers[m]);
                    }
                }
            }
        }

        /// <summary>
        /// Deals every worn piece to a set: a piece of one set to it, then the shared ones in slot order. An item missing from
        /// content or of no set is left out.
        /// </summary>
        public DealtPieces Deal(NativeArray<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var own = new DealtPieces(default(SkillRequirements).GearOf(equipment, ref content).Worn);
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                int item = equipment[slot].IsEmpty ? -1 : content.FindItem(equipment[slot].ItemId);
                if (item >= 0 && content.Items[item].SetIds.Length == 1)
                {
                    own.Add(content.Items[item].Id, content.Items[item].SetIds[0]);
                }
            }

            var dealt = own;
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                int item = equipment[slot].IsEmpty ? -1 : content.FindItem(equipment[slot].ItemId);
                if (item >= 0 && content.Items[item].SetIds.Length > 1)
                {
                    dealt.Add(content.Items[item].Id, PickShared(ref content.Items[item], own, dealt, ref content));
                }
            }

            return dealt;
        }

        /// <summary>
        /// The one set an item shows: a worn one's is the one it counts for, any other's the one of its sets with the most
        /// counted pieces, a tie broken as in the dealing; none for an item of no set.
        /// </summary>
        public ContentId ShownSetOf(ref ItemBlob item, in DealtPieces dealt, ref ContentBlob content)
        {
            var pick = new SetPick { Set = dealt.SetOf(item.Id), Rank = int.MaxValue };
            for (int i = 0; i < item.SetIds.Length; i++)
            {
                ref var set = ref content.Sets[content.FindSet(item.SetIds[i])];
                pick.Offer(set.Id, dealt.CountOf(set.Id), isOfWornType: set.Armor == dealt.Armor);
            }

            return pick.Set;
        }

        /// <summary>Whether the step counts at this many worn pieces of its set.</summary>
        public bool IsReached(ref SetStepBlob step, int worn)
        {
            return step.Pieces <= worn;
        }

        /// <summary>
        /// The set a shared piece counts for: of those with a worn piece of their own the one with the fewest pieces so far, so
        /// that they even out; without such a set no count tells, and every shared piece goes to the same one.
        /// </summary>
        private ContentId PickShared(ref ItemBlob item, in DealtPieces own, in DealtPieces dealt, ref ContentBlob content)
        {
            var pick = default(SetPick);
            for (int i = 0; i < item.SetIds.Length; i++)
            {
                ref var set = ref content.Sets[content.FindSet(item.SetIds[i])];
                int rank = own.CountOf(set.Id) > 0 ? -dealt.CountOf(set.Id) : int.MinValue;
                pick.Offer(set.Id, rank, isOfWornType: set.Armor == dealt.Armor);
            }

            return pick.Set;
        }

        /// <summary>The best of an item's sets, offered by armor type (ItemBlob.SetIds): at a tie the one of the worn body armor's type, then the first.</summary>
        private struct SetPick
        {
            public ContentId Set;
            public int Rank;

            public void Offer(ContentId set, int rank, bool isOfWornType)
            {
                if (Set.IsNone || rank > Rank || (rank == Rank && isOfWornType))
                {
                    Set = set;
                    Rank = rank;
                }
            }
        }
    }
}
