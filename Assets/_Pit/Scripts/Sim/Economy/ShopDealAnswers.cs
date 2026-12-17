using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// The answer to the last deal its system handled, per kind: the shop's deals and the forge's (singleton, never saved): each deal system writes its
    /// kind's answer in place for every deal it handles, in content order (the deal id breaking ties), so it holds that
    /// deal's answer until the next one: kept state, not a one-tick event, so a frame that runs several ticks still finds
    /// it (guidelines 4.5). One deal per kind per tick is expected (a waiting page can't send another); of two in one
    /// tick only the answer to the one handled last stays, and the page of the other waits until its window closes.
    /// </summary>
    public struct ShopDealAnswers : IComponentData
    {
        public ShopDealAnswer Buy;
        public ShopDealAnswer Sell;
        public ShopDealAnswer Buyback;
        /// <summary>The forge's dismantle deal (DismantleItemSystem).</summary>
        public ShopDealAnswer Dismantle;
    }

    /// <summary>A deal's outcome: done, or refused with its reason.</summary>
    public struct ShopDealAnswer
    {
        public ulong DealId;
        public bool IsDone;
        public FixedString128Bytes Reason;

        public void Done(ulong dealId)
        {
            DealId = dealId;
            IsDone = true;
            Reason = default;
        }

        public void Refuse(ulong dealId, in FixedString128Bytes reason)
        {
            DealId = dealId;
            IsDone = false;
            Reason = reason;
        }
    }
}
