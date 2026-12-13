using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>Gold and crystal balance: starting gold, hiring cost, sell price and crystal value (singleton).</summary>
    public struct EconomyRules : IComponentData
    {
        public long StartingGold;
        public int HireCost;
        /// <summary>How many first characters are hired for free.</summary>
        public int FreeHires;
        /// <summary>Share of an item's price paid back when it is sold.</summary>
        public int SellPricePercent;
        public ContentId CrystalItemId;
        /// <summary>The gold worth of one crystal; an item yields its price divided by it.</summary>
        public int CrystalValue;
        /// <summary>
        /// How many recent sales can be bought back; 0 turns buyback off. A lowered value trims the list at the next sale.
        /// </summary>
        public int BuybackCapacity;

        /// <summary>The cost of the next character when <paramref name="hiredCount"/> characters are already hired.</summary>
        public int CalculateHireCost(int hiredCount)
        {
            return hiredCount < FreeHires ? 0 : HireCost;
        }

        /// <summary>
        /// What buying <paramref name="count"/> items of the given price costs. The shop window's Buy tab draws again only when
        /// the content or <see cref="SellPricePercent"/> changed (its reader's check): a field read here joins that check.
        /// </summary>
        public long CalculateBuyPrice(int price, int count)
        {
            return (long)price * count;
        }

        /// <summary>What selling <paramref name="count"/> items of the given price pays, rounded down.</summary>
        public long CalculateSellPrice(int price, int count)
        {
            return (long)price * count * SellPricePercent / 100;
        }

        /// <summary>Crystals from dismantling or breaking an item of the given price, rounded down.</summary>
        public int CalculateCrystalYield(int price)
        {
            return CrystalValue > 0 ? price / CrystalValue : 0;
        }

        /// <summary>
        /// Crystals from dismantling one item of the given price: only an item that can be enhanced
        /// (<paramref name="maxEnhancementLevel"/> above 0) can be dismantled; any other yields 0.
        /// </summary>
        public int CalculateDismantleYield(int price, int maxEnhancementLevel)
        {
            return maxEnhancementLevel > 0 ? CalculateCrystalYield(price) : 0;
        }
    }
}
