using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// The newest shop deal's answer per kind (singleton, never saved). Each deal system writes its kind's answer in place
    /// for every deal it handles, so it holds the kind's last deal until the next one: kept state, not a one-tick event,
    /// so a frame that runs several ticks still finds it (guidelines 4.5).
    /// </summary>
    public struct ShopDealAnswers : IComponentData
    {
        public ShopDealAnswer Buy;
        public ShopDealAnswer Sell;
        public ShopDealAnswer Buyback;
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
